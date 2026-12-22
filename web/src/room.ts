import { DurableObject } from "cloudflare:workers";
import { playerFromToken } from "./auth.ts";
import type { Env } from "./env.ts";
import { clean } from "./filter.ts";
import { CLOSE, LIMITS, QUICK_LINES, type ClientMessage, type Person, type ServerMessage } from "./protocol.ts";
import { Realtime } from "./realtime.ts";

/** About what one voice costs per listener: 32 kbps Opus plus packet overhead. */
const VOICE_BYTES_PER_MS = 50_000 / 8 / 1000;
const SUBSCRIBE_TRIES = 3;

interface Voice {
  attempt: number;
  session: string;
  muted: boolean;
  /** The browser is connected to the call, so others can receive this voice. */
  ready: boolean;
  /** Whose voices are sent to this player: their session and the track's place in this player's connection. */
  hearing: Record<string, { session: string; mid: string }>;
  /** Voice data since the last report to the budget. */
  bytes: number;
  countedAt: number;
}

/** Everything known about one person. Kept with their connection, so it survives the room server sleeping. */
interface Member {
  id: string;
  secret: string;
  name: string;
  avatar: string;
  grownUp: boolean;
  joinedAt: number;
  chatTimes: number[];
  voice: Voice | null;
}

/**
 * One game room: who is here, chat, and setting up voice. It stores no messages and no names; only the lock and
 * the kick list are written down, and they are wiped when the room empties.
 */
export class RoomServer extends DurableObject<Env> {
  private readonly realtime: Realtime;
  private readonly members = new Map<WebSocket, Member>();
  /** People whose connection dropped a moment ago. Still shown as here until the timer ends. */
  private readonly dropped = new Map<string, { member: Member; timer: ReturnType<typeof setTimeout> }>();
  /** One line of work per player: a voice session allows one change at a time. */
  private readonly queues = new Map<string, Promise<void>>();
  private readonly answers = new Map<string, { attempt: number; resolve: (sdp: string | null) => void }>();
  private readonly rates = new WeakMap<WebSocket, { at: number; count: number }>();

  constructor(ctx: DurableObjectState, env: Env) {
    super(ctx, env);
    this.realtime = new Realtime(env);
    // Answered without waking the room, so quiet rooms cost nothing.
    ctx.setWebSocketAutoResponse(new WebSocketRequestResponsePair("ping", "pong"));
    for (const socket of ctx.getWebSockets()) {
      const member = socket.deserializeAttachment() as Member | null;
      if (member) this.members.set(socket, member);
    }
  }

  async fetch(): Promise<Response> {
    const { 0: client, 1: server } = new WebSocketPair();
    this.ctx.acceptWebSocket(server);
    return new Response(null, { status: 101, webSocket: client });
  }

  async webSocketMessage(socket: WebSocket, data: string | ArrayBuffer): Promise<void> {
    const message = this.read(socket, data);
    if (!message) return;
    const member = this.members.get(socket);
    if (message.t === "hello") {
      if (!member) await this.enter(socket, message);
      return;
    }
    if (member) await this.handle(socket, member, message);
  }

  async webSocketClose(socket: WebSocket, code: number): Promise<void> {
    const member = this.members.get(socket);
    this.drop(socket);
    // Without an answer the browser waits several seconds before it counts the connection as closed.
    if (socket.readyState !== WebSocket.CLOSED) socket.close(1000);
    if (member && code === CLOSE.bye) this.leave(member.id, false);
  }

  async webSocketError(socket: WebSocket): Promise<void> {
    this.drop(socket);
  }

  // ---- Coming and going ----

  private async enter(socket: WebSocket, hello: Extract<ClientMessage, { t: "hello" }>): Promise<void> {
    let id: string | null = null;
    let back: Member | undefined;
    if (typeof hello.token === "string" && hello.token) {
      id = await playerFromToken(hello.token, this.env);
      if (id) back = this.find(id);
    } else if (this.env.GUESTS === "on") {
      // A guest proves who they were with the secret this room gave them.
      const known = typeof hello.id === "string" ? this.find(hello.id) : undefined;
      if (known && known.secret === hello.secret) back = known;
      id = back?.id ?? crypto.randomUUID();
      if (!back && typeof hello.id === "string" && (await this.isKicked(hello.id))) return socket.close(CLOSE.kicked, "Kicked");
    }
    if (!id) return socket.close(CLOSE.signIn, "Sign in first");

    // Left over from people who are all gone.
    if (this.everyone().length === 0) await this.ctx.storage.deleteAll();
    if (await this.isKicked(id)) return socket.close(CLOSE.kicked, "Kicked");
    const locked = (await this.ctx.storage.get<boolean>("locked")) ?? false;
    if (locked && !back) return socket.close(CLOSE.locked, "Locked");
    // The waits above let other messages in: look again before letting this one take a place.
    if (this.members.has(socket) || socket.readyState !== WebSocket.OPEN) return;
    back = this.find(id);
    if (!back && this.everyone().length >= LIMITS.people) return socket.close(CLOSE.full, "Full");

    const wasShown = !!back;
    this.forgetDrop(id);
    for (const [old, other] of this.members) {
      if (other.id !== id) continue;
      // The same player in a second tab: the newest wins.
      this.endVoice(other, old);
      this.members.delete(old);
      old.serializeAttachment(null);
      old.close(CLOSE.replaced, "Opened somewhere else");
    }

    const member: Member = {
      id,
      secret: back?.secret ?? crypto.randomUUID(),
      name: tidyName(hello.name),
      avatar: /^[a-z]{1,20}$/.test(hello.avatar) ? hello.avatar : "fox",
      grownUp: hello.grownUp === true,
      joinedAt: back?.joinedAt ?? Date.now(),
      chatTimes: back?.chatTimes ?? [],
      voice: null,
    };
    this.members.set(socket, member);
    this.save(socket, member);
    this.send(socket, {
      t: "welcome",
      id,
      secret: member.secret,
      people: this.everyone().map((m) => this.person(m)),
      locked,
      voice: this.realtime.isSetUp,
    });
    this.tellOthers(socket, { t: "person", person: this.person(member), joined: !wasShown });
  }

  private drop(socket: WebSocket): void {
    const member = this.members.get(socket);
    if (!member) return;
    this.endVoice(member, socket);
    this.members.delete(socket);
    this.forgetDrop(member.id);
    const timer = setTimeout(() => this.leave(member.id, false), LIMITS.dropGraceMs);
    this.dropped.set(member.id, { member, timer });
    this.tellOthers(socket, { t: "person", person: this.person(member), joined: false });
  }

  private leave(id: string, kicked: boolean): void {
    const hostBefore = this.hostId();
    this.forgetDrop(id);
    this.tellAll({ t: "left", id, kicked });
    const host = this.everyone().find((m) => m.id === this.hostId());
    if (host && host.id !== hostBefore) this.tellAll({ t: "person", person: this.person(host), joined: false });
    if (this.everyone().length === 0) this.ctx.waitUntil(this.ctx.storage.deleteAll());
  }

  private forgetDrop(id: string): void {
    const drop = this.dropped.get(id);
    if (!drop) return;
    clearTimeout(drop.timer);
    this.dropped.delete(id);
  }

  // ---- Messages ----

  private async handle(socket: WebSocket, member: Member, message: ClientMessage): Promise<void> {
    switch (message.t) {
      case "age":
        member.grownUp = message.grownUp === true;
        this.save(socket, member);
        if (!member.grownUp && member.voice) this.endVoice(member, socket);
        return;
      case "chat":
        return this.chat(socket, member, message.text);
      case "quick":
        if (!Number.isInteger(message.phrase) || message.phrase < 0 || message.phrase >= QUICK_LINES) return;
        if (this.isTooFast(socket, member)) return;
        return this.tellAll({ t: "chat", from: member.id, text: "", phrase: message.phrase, hidden: false });
      case "kick":
        return this.kick(member, message.id);
      case "lock":
        if (member.id !== this.hostId()) return;
        await this.ctx.storage.put("locked", message.on === true);
        return this.tellAll({ t: "locked", on: message.on === true });
      case "speaking":
        if (member.voice?.ready && !member.voice.muted) this.tellAll({ t: "speaking", id: member.id, on: message.on === true });
        return;
      case "mute":
        if (!member.voice) return;
        member.voice.muted = message.on === true;
        this.save(socket, member);
        return this.tellAll({ t: "person", person: this.person(member), joined: false });
      default:
        return this.handleVoice(socket, member, message);
    }
  }

  private chat(socket: WebSocket, member: Member, text: unknown): void {
    if (typeof text !== "string") return;
    // Line breaks and invisible characters could fake other people's lines.
    const line = text.replace(/[\p{Cc}\p{Cf}\p{Zl}\p{Zp}]+/gu, " ").trim();
    if (!line) return;
    if (!member.grownUp) return this.send(socket, { t: "notice", code: "age" });
    if (this.isTooFast(socket, member)) return;

    const letters = [...line];
    if (letters.length > LIMITS.chatLength) this.send(socket, { t: "notice", code: "cut" });
    const shown = clean(letters.slice(0, LIMITS.chatLength).join(""));
    for (const [other, reader] of this.members) {
      this.send(other, { t: "chat", from: member.id, text: reader.grownUp ? shown : "", phrase: -1, hidden: !reader.grownUp });
    }
  }

  private isTooFast(socket: WebSocket, member: Member): boolean {
    const now = Date.now();
    member.chatTimes = member.chatTimes.filter((at) => now - at < LIMITS.chatWindowMs);
    if (member.chatTimes.length >= LIMITS.chatLines) {
      this.send(socket, { t: "notice", code: "slow" });
      return true;
    }
    member.chatTimes.push(now);
    this.save(socket, member);
    return false;
  }

  private async kick(by: Member, id: unknown): Promise<void> {
    if (typeof id !== "string" || by.id !== this.hostId() || id === by.id || !this.find(id)) return;
    const now = Date.now();
    const kicked = (await this.ctx.storage.get<Record<string, number>>("kicked")) ?? {};
    const current = Object.fromEntries(Object.entries(kicked).filter(([, until]) => until > now));
    await this.ctx.storage.put("kicked", { ...current, [id]: now + LIMITS.kickMs });
    for (const [socket, member] of this.members) {
      if (member.id !== id) continue;
      this.endVoice(member, socket);
      this.members.delete(socket);
      socket.close(CLOSE.kicked, "Kicked");
    }
    this.leave(id, true);
  }

  private async isKicked(id: string): Promise<boolean> {
    const kicked = (await this.ctx.storage.get<Record<string, number>>("kicked")) ?? {};
    return (kicked[id] ?? 0) > Date.now();
  }

  // ---- Voice ----

  private async handleVoice(socket: WebSocket, member: Member, message: ClientMessage): Promise<void> {
    switch (message.t) {
      case "voice-start": {
        const attempt = Number(message.attempt) || 0;
        const problem = await this.whyNoVoice(member);
        if (problem) return this.send(socket, { t: "voice-failed", attempt, code: problem });
        return this.send(socket, { t: "voice-go", attempt, iceServers: await this.realtime.iceServers() });
      }
      case "voice-publish":
        return this.publish(socket, member, message);
      case "voice-ready":
        if (!member.voice || member.voice.attempt !== message.attempt || member.voice.ready) return;
        member.voice.ready = true;
        this.save(socket, member);
        this.tellAll({ t: "person", person: this.person(member), joined: false });
        return this.connectVoices();
      case "voice-answer": {
        const waiting = this.answers.get(member.id);
        if (waiting && waiting.attempt === message.attempt && typeof message.sdp === "string") waiting.resolve(message.sdp);
        return;
      }
      case "voice-leave":
        return this.endVoice(member, socket);
    }
  }

  private async whyNoVoice(member: Member): Promise<Extract<ServerMessage, { t: "voice-failed" }>["code"] | null> {
    if (!member.grownUp) return "age";
    if (!this.realtime.isSetUp) return "off";
    if ([...this.members.values()].filter((m) => m.voice && m.id !== member.id).length >= LIMITS.talkers) return "full";
    return (await this.report(0)) ? null : "budget";
  }

  private async publish(socket: WebSocket, member: Member, message: Extract<ClientMessage, { t: "voice-publish" }>): Promise<void> {
    const { attempt, sdp, mid } = message;
    if (typeof sdp !== "string" || typeof mid !== "string" || !Number.isInteger(attempt)) return;
    const problem = await this.whyNoVoice(member);
    if (problem) return this.send(socket, { t: "voice-failed", attempt, code: problem });
    this.endVoice(member, socket);
    await this.queue(member.id, async () => {
      try {
        const made = await this.realtime.publish(sdp, mid);
        if (this.members.get(socket) !== member) return;
        member.voice = { attempt, session: made.session, muted: message.muted === true, ready: false, hearing: {}, bytes: 0, countedAt: Date.now() };
        this.save(socket, member);
        this.send(socket, { t: "voice-published", attempt, sdp: made.sdp });
      } catch (error) {
        console.warn("Voice publish failed", String(error));
        this.send(socket, { t: "voice-failed", attempt, code: "retry" });
      }
    });
  }

  /** Brings what everyone hears in line with who is in voice. */
  private connectVoices(): void {
    for (const [socket, member] of this.members) {
      if (member.voice?.ready) this.ctx.waitUntil(this.queue(member.id, () => this.updateHearing(socket, member)));
    }
  }

  private async updateHearing(socket: WebSocket, member: Member, tries = SUBSCRIBE_TRIES): Promise<void> {
    const voice = member.voice;
    if (!voice?.ready || this.members.get(socket) !== member) return;
    const talking = new Map<string, string>();
    for (const other of this.members.values()) {
      if (other.id !== member.id && other.voice?.ready) talking.set(other.id, other.voice.session);
    }

    try {
      const gone = Object.entries(voice.hearing).filter(([id, heard]) => talking.get(id) !== heard.session);
      if (gone.length > 0) {
        this.count(voice);
        for (const [id] of gone) {
          delete voice.hearing[id];
          this.send(socket, { t: "voice-gone", attempt: voice.attempt, id });
        }
        this.save(socket, member);
        // The track may already have ended by itself: nothing depends on this.
        await this.realtime.close(voice.session, gone.map(([, heard]) => heard.mid)).catch(() => undefined);
      }

      const wanted = [...talking].filter(([id]) => !voice.hearing[id]).map(([id, session]) => ({ id, session }));
      if (wanted.length === 0) return;
      const offer = await this.realtime.subscribe(voice.session, wanted);
      if (offer.sdp) {
        const answer = this.waitForAnswer(member.id, voice.attempt);
        this.send(socket, { t: "voice-offer", attempt: voice.attempt, sdp: offer.sdp, tracks: offer.tracks });
        const sdp = await answer;
        if (member.voice !== voice) return;
        if (sdp === null) throw new Error("No answer from the browser");
        await this.realtime.answer(voice.session, sdp);
      }
      this.count(voice);
      for (const track of offer.tracks) voice.hearing[track.id] = { session: talking.get(track.id)!, mid: track.mid };
      this.save(socket, member);

      if (offer.tracks.length < wanted.length && tries > 1) {
        await new Promise((resolve) => setTimeout(resolve, 1000));
        await this.updateHearing(socket, member, tries - 1);
      }
    } catch (error) {
      if (member.voice !== voice) return;
      // Half-finished: the browser starts again with a new connection.
      console.warn("Voice update failed", String(error));
      this.endVoice(member, socket);
      this.send(socket, { t: "voice-failed", attempt: voice.attempt, code: "retry" });
    }
  }

  private waitForAnswer(id: string, attempt: number): Promise<string | null> {
    return new Promise((resolve) => {
      const finish = (sdp: string | null) => {
        clearTimeout(timer);
        this.answers.delete(id);
        resolve(sdp);
      };
      const timer = setTimeout(() => finish(null), LIMITS.voiceAnswerMs);
      this.answers.set(id, { attempt, resolve: finish });
    });
  }

  private endVoice(member: Member, socket: WebSocket): void {
    const voice = member.voice;
    if (!voice) return;
    this.count(voice);
    member.voice = null;
    this.save(socket, member);
    this.answers.get(member.id)?.resolve(null);
    this.ctx.waitUntil(this.report(voice.bytes));
    if (!voice.ready) return;
    this.tellAll({ t: "person", person: this.person(member), joined: false });
    this.connectVoices();
  }

  private count(voice: Voice): void {
    const now = Date.now();
    voice.bytes += Object.keys(voice.hearing).length * (now - voice.countedAt) * VOICE_BYTES_PER_MS;
    voice.countedAt = now;
  }

  /** Adds this room's voice data to the site's total. Returns whether new people may join voice. */
  private async report(bytes: number): Promise<boolean> {
    for (const member of this.members.values()) {
      if (!member.voice) continue;
      this.count(member.voice);
      bytes += member.voice.bytes;
      member.voice.bytes = 0;
    }
    return this.env.BUDGET.getByName("all").add(bytes);
  }

  private queue(id: string, work: () => Promise<void>): Promise<void> {
    const next = (this.queues.get(id) ?? Promise.resolve()).then(work, work);
    this.queues.set(id, next);
    return next.finally(() => {
      if (this.queues.get(id) === next) this.queues.delete(id);
    });
  }

  // ---- Helpers ----

  private everyone(): Member[] {
    return [...this.members.values(), ...[...this.dropped.values()].map((drop) => drop.member)];
  }

  private find(id: string): Member | undefined {
    return this.everyone().find((member) => member.id === id);
  }

  /** Whoever has been here longest, also through a short drop. Netcode's host takes over this job when networking starts. */
  private hostId(): string | undefined {
    return this.everyone().reduce<Member | undefined>((first, m) => (!first || m.joinedAt < first.joinedAt ? m : first), undefined)?.id;
  }

  private person(member: Member): Person {
    return {
      id: member.id,
      name: member.name,
      avatar: member.avatar,
      host: member.id === this.hostId(),
      voice: member.voice?.ready ?? false,
      muted: member.voice?.muted ?? false,
    };
  }

  private read(socket: WebSocket, data: string | ArrayBuffer): ClientMessage | null {
    const now = Date.now();
    const rate = this.rates.get(socket) ?? { at: now, count: 0 };
    if (now - rate.at >= 1000) Object.assign(rate, { at: now, count: 0 });
    rate.count++;
    this.rates.set(socket, rate);
    if (typeof data === "string" && data.length <= LIMITS.messageBytes && rate.count <= LIMITS.messagesPerSecond) {
      try {
        const message = JSON.parse(data) as ClientMessage | null;
        if (message && typeof message === "object" && typeof message.t === "string") return message;
      } catch {
        // Falls through to closing the connection.
      }
    }
    socket.close(CLOSE.badMessage, "Bad message");
    this.drop(socket);
    return null;
  }

  private save(socket: WebSocket, member: Member): void {
    if (socket.readyState === WebSocket.OPEN) socket.serializeAttachment(member);
  }

  private send(socket: WebSocket, message: ServerMessage): void {
    if (socket.readyState === WebSocket.OPEN) socket.send(JSON.stringify(message));
  }

  private tellAll(message: ServerMessage): void {
    for (const socket of this.members.keys()) this.send(socket, message);
  }

  private tellOthers(self: WebSocket, message: ServerMessage): void {
    for (const socket of this.members.keys()) if (socket !== self) this.send(socket, message);
  }
}

function tidyName(name: unknown): string {
  const letters = typeof name === "string" ? [...name.normalize("NFC").replace(/[^\p{L}\p{M}\p{N} ]/gu, "").replace(/\s+/g, " ").trim()] : [];
  const short = letters.slice(0, LIMITS.nameLength).join("").trim();
  return short ? clean(short) : "Player";
}
