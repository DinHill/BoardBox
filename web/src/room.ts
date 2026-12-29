import { DurableObject } from "cloudflare:workers";
import { playerFromToken } from "./auth.ts";
import type { Env } from "./env.ts";
import { clean } from "./filter.ts";
import type { ListedRoom } from "./list.ts";
import { MOON_PLAYERS, type Said } from "./moon.ts";
import { CLOSE, LIMITS, QUICK_LINES, type ClientMessage, type Person, type ServerMessage, type Setup } from "./protocol.ts";
import { Realtime } from "./realtime.ts";
import { readSetup, Table, type TableData } from "./table.ts";
import { Village, type VillageData } from "./village.ts";

/** About what one voice costs per listener: 32 kbps Opus plus packet overhead. */
const VOICE_BYTES_PER_MS = 50_000 / 8 / 1000;
const SUBSCRIBE_TRIES = 3;
/** A game's moves are stored in pieces, so that one more move does not write the whole game again. */
const MOVES_IN_PIECE = 50;
/** What only somebody who is there does in Full Moon. */
const PLAYING = new Set(["chat", "quick", "speaking", "moon-pick", "moon-ready", "moon-say"]);
const pieceName = (piece: number) => "play:" + String(piece).padStart(4, "0");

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
  /** Wants the next game to start. */
  ready: boolean;
  chatTimes: number[];
  /** Their page is in front. In the background the game stands still, so it cannot move the bots. */
  awake: boolean;
  voice: Voice | null;
}

/**
 * One game room: who is here, chat, setting up voice, what the host picked, running Full Moon, and keeping the other
 * games in step. It stores no messages; only the lock, the kick list, the host's picks and a running game (with its
 * players' names) are written down. The game goes when it ends, and everything but the code is wiped when the room empties.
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
  /** The game of Full Moon that is running. */
  private village: Village | null = null;
  /** The game that is running on the players' own devices. Never together with a village. */
  private table: Table | null = null;
  private setup: Setup | null = null;
  /** Whose device was last asked to move the bots and the clock. */
  private driver = "";
  /** What each player was shown last, so a message never goes out just because someone else did something. */
  private readonly shown = new WeakMap<WebSocket, string>();
  /** Who is speaking now. */
  private readonly speaking = new Set<string>();
  /** The part of the game that voices and rings were last brought in line with. */
  private part = "";
  private readonly wokeAt = Date.now();
  /** When the empty room closes. 0 while people are here, null when nobody opened a room with this code. */
  private closesAt: number | null = null;
  private locked = false;
  /** Who was made the host. "" for whoever has been here longest. */
  private chosenHost = "";
  /** Somebody asked the host whether they are still there, and waits for the answer. */
  private asked: { by: string; timer: ReturnType<typeof setTimeout> } | null = null;
  private answeredAt = 0;
  /** This room's code while its host wants it in the room list, or "". */
  private listedAs = "";
  /** What the room list was told last, as text. */
  private toldList = "";
  private telling: Promise<void> = Promise.resolve();

  constructor(ctx: DurableObjectState, env: Env) {
    super(ctx, env);
    this.realtime = new Realtime(env);
    // Answered without waking the room, so quiet rooms cost nothing.
    ctx.setWebSocketAutoResponse(new WebSocketRequestResponsePair("ping", "pong"));
    for (const socket of ctx.getWebSockets()) {
      const member = socket.deserializeAttachment() as Member | null;
      if (member) this.members.set(socket, member);
    }
    ctx.blockConcurrencyWhile(async () => {
      this.setup = (await ctx.storage.get<Setup>("setup")) ?? null;
      this.closesAt = (await ctx.storage.get<number>("closesAt")) ?? null;
      this.locked = (await ctx.storage.get<boolean>("locked")) ?? false;
      this.listedAs = (await ctx.storage.get<string>("listedAs")) ?? "";
      this.chosenHost = (await ctx.storage.get<string>("host")) ?? "";
      this.toldList = (await ctx.storage.get<string>("toldList")) ?? "";
      const table = await ctx.storage.get<TableData>("table");
      if (table) this.table = new Table(table, [...(await ctx.storage.list<string[]>({ prefix: "play:" })).values()].flat());
      const game = await ctx.storage.get<VillageData>("moon");
      if (game) {
        this.village = new Village(game, this.moonSpeed);
        this.part = this.village.part;
      }
      // After a new start of the server everybody connects again. Whoever does not has left.
      if (this.missing().length > 0) setTimeout(() => this.missing().forEach((id) => this.leaveSeat(id)), LIMITS.dropGraceMs);
    });
  }

  async fetch(request: Request): Promise<Response> {
    const { 0: client, 1: server } = new WebSocketPair();
    // The code stays with the connection while the room server sleeps.
    this.ctx.acceptWebSocket(server, [new URL(request.url).pathname.split("/").pop()!]);
    return new Response(null, { status: 101, webSocket: client });
  }

  async webSocketMessage(socket: WebSocket, data: string | ArrayBuffer): Promise<void> {
    const message = this.read(socket, data);
    if (!message) return;
    const member = this.members.get(socket);
    if (message.t === "hello") {
      if (!member) await this.enter(socket, message);
      return this.tellList();
    }
    if (!member) return;
    await this.handle(socket, member, message);
    // High-frequency updates never change which seats are available.
    if (message.t !== "speaking" && message.t !== "table-play" && message.t !== "chat") this.tellList();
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
      // Gone for longer than a short drop, but still with a seat in the running game.
      const seat = this.seats().find((s) => !s.bot && s.id === hello.id && s.secret === hello.secret);
      id = back?.id ?? seat?.id ?? crypto.randomUUID();
      if (!back && typeof hello.id === "string" && (await this.isKicked(hello.id))) return socket.close(CLOSE.kicked, "Kicked");
    }
    if (!id) return socket.close(CLOSE.signIn, "Sign in first");
    // A browser row may have expired. Never turn it into a private code join or reopen an empty room.
    if (hello.fromList && (hello.grownUp !== true || !this.asListed)) return socket.close(CLOSE.staleListing, "Room no longer listed");
    // Unity sends false for a fresh creation. Reserve the code before the first
    // storage await below. A reconnect sends join=true after its first welcome.
    if (hello.join === false && !hello.id && this.isOpen) return socket.close(CLOSE.codeTaken, "Code taken");
    // A mistyped code must not leave somebody waiting alone. Who was here before may open the room again.
    if (hello.join === true && !hello.id && !this.isOpen) return socket.close(CLOSE.noRoom, "No such room");

    // Left over from people who are all gone.
    if (this.everyone().length === 0 && !this.village && !this.table) {
      this.setup = null;
      this.closesAt = 0;
      this.locked = false;
      this.chosenHost = "";
      this.listedAs = "";
      await Promise.all([this.ctx.storage.deleteAll(), this.ctx.storage.put("closesAt", 0)]);
    }
    if (await this.isKicked(id)) return socket.close(CLOSE.kicked, "Kicked");
    if (hello.fromList && !this.asListed) return socket.close(CLOSE.staleListing, "Room no longer listed");
    if (this.locked && !back && !this.seats().some((s) => s.id === id)) return socket.close(CLOSE.locked, "Locked");
    // The waits above let other messages in: look again before letting this one take a place.
    if (this.members.has(socket)) return;
    if (socket.readyState !== WebSocket.OPEN) return this.everyone().length === 0 ? this.empty() : undefined;
    back = this.find(id);
    if (!back && (this.everyone().length >= LIMITS.people || !this.canEnter(id))) return socket.close(CLOSE.full, "Full");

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
      secret: back?.secret ?? this.seats().find((s) => s.id === id)?.secret ?? crypto.randomUUID(),
      name: uniqueName(hello.name, this.everyone().filter((other) => other.id !== id)),
      avatar: /^[a-z]{1,20}$/.test(hello.avatar) ? hello.avatar : "fox",
      grownUp: hello.grownUp === true,
      joinedAt: back?.joinedAt ?? Date.now(),
      // Whoever has a seat in the running game wanted to play.
      ready: back?.ready ?? this.seats().some((s) => s.id === id),
      chatTimes: back?.chatTimes ?? [],
      awake: true,
      voice: null,
    };
    this.members.set(socket, member);
    this.save(socket, member);
    this.send(socket, {
      t: "welcome",
      id,
      secret: member.secret,
      people: this.everyone().map((m) => this.person(m, member)),
      locked: this.locked,
      listed: this.listedAs !== "",
      voice: this.realtime.isSetUp,
    });
    this.tellPerson(member, !wasShown, socket);
    if (this.setup) this.send(socket, { t: "setup", setup: this.setup });
    this.showTable(socket, id);
    // They may have missed the end of a game.
    if (!this.village) return this.send(socket, { t: "moon-off" });
    this.village.setAway(id, false, Date.now());
    await this.showMoon();
  }

  private drop(socket: WebSocket): void {
    const member = this.members.get(socket);
    if (!member) return;
    this.endVoice(member, socket);
    this.members.delete(socket);
    this.forgetDrop(member.id);
    const timer = setTimeout(() => this.leave(member.id, false), LIMITS.dropGraceMs);
    this.dropped.set(member.id, { member, timer });
    this.tellPerson(member, false, socket);
    this.pickDriver();
  }

  private leave(id: string, kicked: boolean): void {
    const hostBefore = this.hostId();
    this.forgetDrop(id);
    // Whoever comes back later is no longer the host.
    if (this.chosenHost === id) this.chooseHost("");
    this.tellAll({ t: "left", id, kicked });
    const host = this.find(this.hostId() ?? "");
    if (host && host.id !== hostBefore) this.tellPerson(host, false);
    this.leaveSeat(id);
    if (this.everyone().length === 0) this.ctx.waitUntil(this.empty());
    else this.tellList();
  }

  /** Nobody is left: forgets everything but the code, because a friend may still be on the way. */
  private async empty(): Promise<void> {
    const { storage } = this.ctx;
    this.setup = null;
    this.locked = false;
    this.listedAs = "";
    this.chosenHost = "";
    this.stopAsking();
    this.tellList();
    this.closesAt = Date.now() + (Number(this.env.KEEP_ROOM_MS) || LIMITS.keepRoomMs);
    await Promise.all([storage.deleteAll(), storage.put("closesAt", this.closesAt), storage.setAlarm(this.closesAt)]);
  }

  /** Somebody opened this room, and it has not closed since. */
  private get isOpen(): boolean {
    if (this.everyone().length > 0 || this.village || this.table) return true;
    return this.closesAt !== null && (this.closesAt === 0 || Date.now() < this.closesAt);
  }

  /** Somebody is out of the running game, for now: a bot takes over. */
  private leaveSeat(id: string): void {
    if (this.table?.setAway(id, true)) {
      this.tellSeat(id, true);
      if (this.table.isEmpty) this.endTable(false);
    }
    if (!this.village) return;
    this.tellSaid(this.village.setAway(id, true, Date.now()));
    if (this.village.isEmpty) {
      // Whoever only watched goes back to the room.
      this.village = null;
      this.tellAll({ t: "moon-off" });
    }
    this.ctx.waitUntil(this.showMoon());
  }

  /** People with a seat in the running game who are not here, not even in a short drop. */
  private missing(): string[] {
    return [...(this.village?.playing ?? []), ...(this.table?.playing ?? [])].filter((id) => !this.find(id));
  }

  /** The seats of the running game, whichever it is. */
  private seats(): { id: string; secret: string; bot: boolean }[] {
    return this.village?.data.seats ?? this.table?.data.seats ?? [];
  }

  // During play a vacant human seat remains reserved, even after the drop grace period.
  private canEnter(id: string): boolean {
    if (!this.table && !this.village) return this.everyone().length < this.lobbyLimit(this.setup);
    const playing = new Set(this.seats().filter(s => !s.bot).map(s => s.id));
    return playing.has(id) || this.everyone().filter(p => !playing.has(p.id)).length < LIMITS.spectators;
  }

  private lobbyLimit(setup: Setup | null): number {
    if (!setup) return LIMITS.people;
    const capacity = [8, 4, 4, 8, 6, 8][setup.game] ?? 0;
    return LIMITS.spectators + setup.seats.slice(0, capacity).filter(s => !s.startsWith("bot:")).length;
  }

  private forgetDrop(id: string): void {
    const drop = this.dropped.get(id);
    if (!drop) return;
    clearTimeout(drop.timer);
    this.dropped.delete(id);
  }

  // ---- The room list ----

  /** This room as the room list may show it. Null while it is private, locked, full or still being set up. */
  private get asListed(): ListedRoom | null {
    if (!this.listedAs || this.locked || !this.setup || this.table?.privateDeal) return null;
    const host = this.find(this.hostId() ?? "");
    if (!host?.grownUp) return null;
    // Whoever comes when bots have every seat could only watch.
    const taken = this.everyone().length + this.setup.seats.filter((seat) => seat.startsWith("bot:")).length;
    const seats = this.setup.seats.length;
    if (taken >= seats) return null;
    return { code: this.listedAs, game: this.setup.game, host: host.name, avatar: host.avatar, taken, seats, playing: !!this.village || !!this.table };
  }

  /** Tells the room list what changed, if anything did. */
  private tellList(): void {
    const room = this.asListed;
    const text = room ? JSON.stringify(room) : "";
    if (text === this.toldList) return;
    const { code } = room ?? (JSON.parse(this.toldList) as ListedRoom);
    this.toldList = text;
    // One after the other, so an old state never arrives last.
    this.telling = this.telling
      .then(async () => {
        for (let attempt = 0; attempt < 3; attempt++) {
          try {
            const list = this.env.LIST.getByName("all");
            if (room) await list.show(room);
            else await list.hide(code);
            await this.ctx.storage.put("toldList", text);
            return;
          } catch (error) {
            if (attempt === 2) {
              if (this.toldList === text) this.toldList = room ? "" : JSON.stringify({ code });
              console.warn("The room list did not answer", String(error));
              return;
            }
            await new Promise(resolve => setTimeout(resolve, 200 * (attempt + 1)));
          }
        }
      });
    this.ctx.waitUntil(this.telling);
  }

  /** The room list asks whether this room is still there. */
  async listing(): Promise<ListedRoom | null> {
    const room = this.asListed;
    this.toldList = room ? JSON.stringify(room) : "";
    return room;
  }

  // ---- Messages ----

  private async handle(socket: WebSocket, member: Member, message: ClientMessage): Promise<void> {
    if (PLAYING.has(message.t)) await this.touchVillage(member.id);
    switch (message.t) {
      case "here":
        return this.wake(member.id);
      case "ready":
        return this.setReady(member, message.on === true);
      case "make-host":
        if (member.id !== this.hostId() || typeof message.id !== "string" || message.id === member.id || !this.find(message.id)) return;
        return this.passHost(message.id, true);
      case "ask-host":
        return this.askHost(socket, member);
      case "age":
        member.grownUp = message.grownUp === true;
        this.save(socket, member);
        if (!member.grownUp && member.voice) this.endVoice(member, socket);
        return;
      case "chat":
        return this.chat(socket, member, message.text, message.group);
      case "quick":
        if (!Number.isInteger(message.phrase) || message.phrase < 0 || message.phrase >= QUICK_LINES) return;
        if (this.isTooFast(socket, member)) return;
        return this.tellListeners(socket, member, message.group, () => ({ text: "", phrase: message.phrase, hidden: false }));
      case "kick":
        return this.kick(member, message.id);
      case "lock":
        if (member.id !== this.hostId()) return;
        this.locked = message.on === true;
        this.tellAll({ t: "locked", on: this.locked });
        return this.ctx.storage.put("locked", this.locked);
      case "list":
        if (member.id !== this.hostId() || !member.grownUp) return;
        this.listedAs = message.on === true ? this.ctx.getTags(socket)[0]!.toUpperCase() : "";
        this.tellAll({ t: "listed", on: this.listedAs !== "" });
        return this.ctx.storage.put("listedAs", this.listedAs);
      case "speaking":
        if (!member.voice?.ready || (member.voice.muted && message.on === true)) return;
        if (message.on === true) this.speaking.add(member.id);
        else this.speaking.delete(member.id);
        // Someone who may not hear a voice may not see that it speaks either.
        for (const [other, listener] of this.members) {
          if (this.canHear(member, listener)) this.send(other, { t: "speaking", id: member.id, on: message.on === true });
        }
        return;
      case "mute":
        if (!member.voice) return;
        member.voice.muted = message.on === true;
        this.save(socket, member);
        return this.tellVoice(member);
      case "awake":
        member.awake = message.on === true;
        this.save(socket, member);
        return this.pickDriver();
      case "take-seat": {
        const setup = this.setup;
        const at = message.at;
        if (this.village || this.table || !setup || !Number.isInteger(at) || setup.seats[at] !== "") {
          return this.send(socket, { t: "notice", code: "seat-taken" });
        }
        const from = setup.seats.indexOf(member.id);
        if (from < 0) {
          const first = this.everyone().find(p => !setup.seats.includes(p.id));
          if (first?.id !== member.id) return this.send(socket, { t: "notice", code: "seat-taken" });
        } else setup.seats[from] = "";
        setup.seats[at] = member.id;
        this.tellAll({ t: "setup", setup });
        return this.ctx.storage.put("setup", setup);
      }
      case "setup": {
        const setup = readSetup(message.setup);
        if (!setup || member.id !== this.hostId()) return;
        if (this.everyone().length > this.lobbyLimit(setup)) {
          if (this.setup) this.send(socket, { t: "setup", setup: this.setup });
          return this.send(socket, { t: "notice", code: "spectators" });
        }
        // Nobody said yes to this game or these settings yet. Seats and bots change nothing.
        const isOther = this.setup && JSON.stringify([this.setup.game, this.setup.options]) !== JSON.stringify([setup.game, setup.options]);
        if (isOther) for (const other of this.everyone()) this.setReady(other, false);
        this.setup = setup;
        for (const other of this.members.keys()) if (other !== socket) this.send(other, { t: "setup", setup });
        return this.ctx.storage.put("setup", setup);
      }
      case "table-start":
        return this.startTable(member, message);
      case "table-stop":
        if (this.table && member.id === this.hostId()) this.endTable(true);
        return;
      case "table-play":
        return this.playMove(member, message);
      case "table-over":
        // Everybody's device says it. The first one ends the game here.
        if (!this.table || this.table.data.id !== message.id || this.table.moves.length !== message.at) return;
        if (this.table.seatOf(member.id) >= 0 || member.id === this.driver) await this.forgetTable();
        return;
      case "moon-start":
        return this.startMoon(socket, member, message);
      case "moon-pick":
        if (this.village?.pick(member.id, message.target, Date.now())) await this.showMoon();
        return;
      case "moon-ready":
        if (this.village?.ready(member.id, Date.now())) await this.showMoon();
        return;
      case "moon-say": {
        if (!this.village || this.isTooFast(socket, member)) return;
        const said = this.village.say(member.id, message.line, message.about);
        if (!said) return;
        this.tellSaid([said]);
        return this.keepMoon();
      }
      default:
        return this.handleVoice(socket, member, message);
    }
  }

  // ---- Who is ready, who is host, and who is really there ----

  private setReady(member: Member, on: boolean): void {
    if (member.ready === on) return;
    member.ready = on;
    for (const [socket, other] of this.members) if (other === member) this.save(socket, member);
    this.tellPerson(member, false);
  }

  /** Who gets a seat when a game starts. The others can watch. */
  private isIn(member: Member): boolean {
    return member.ready || member.id === this.hostId();
  }

  private chooseHost(id: string): void {
    this.chosenHost = id;
    this.ctx.waitUntil(this.ctx.storage.put("host", id));
  }

  /** @param isPlaying The old host is there and plays on. */
  private passHost(id: string, isPlaying: boolean): void {
    const before = this.find(this.hostId() ?? "");
    this.stopAsking();
    this.chooseHost(id);
    if (before && before.id !== id) {
      // As the host they never had to say so.
      before.ready = isPlaying;
      for (const [socket, member] of this.members) if (member === before) this.save(socket, member);
      this.tellPerson(before, false);
    }
    this.tellPerson(this.find(id)!, false);
  }

  /** A host who does nothing would keep everybody waiting. Without an answer, whoever asked becomes the host. */
  private askHost(socket: WebSocket, member: Member): void {
    const host = this.hostId();
    if (!host || member.id === host || this.asked) return;
    if (Date.now() - this.answeredAt < LIMITS.askAgainMs) return this.send(socket, { t: "notice", code: "host-here" });
    const ms = Number(this.env.ASK_HOST_MS) || LIMITS.askHostMs;
    const timer = setTimeout(() => {
      this.asked = null;
      if (this.hostId() !== host || !this.find(member.id)) return;
      this.passHost(member.id, false);
      this.tellList();
    }, ms);
    this.asked = { by: member.id, timer };
    this.send(socket, { t: "notice", code: "asked" });
    for (const [other, person] of this.members) if (person.id === host) this.send(other, { t: "still-there", by: member.name, ms });
  }

  private stopAsking(): string {
    const by = this.asked?.by ?? "";
    if (this.asked) clearTimeout(this.asked.timer);
    this.asked = null;
    return by;
  }

  /** Somebody touched the game. */
  private async wake(id: string): Promise<void> {
    if (this.asked && id === this.hostId()) {
      this.answeredAt = Date.now();
      const by = this.stopAsking();
      for (const [socket, member] of this.members) if (member.id === by) this.send(socket, { t: "notice", code: "host-here" });
    }
    if (this.table?.wake(id)) this.tellSeat(id, false);
    await this.touchVillage(id);
  }

  private async touchVillage(id: string): Promise<void> {
    const touched = this.village?.touch(id);
    if (touched === "back") await this.showMoon();
    else if (touched) await this.keepMoon();
  }

  /** A bot plays for somebody at the table now, or no longer. */
  private tellSeat(id: string, away: boolean, except?: WebSocket): void {
    const table = this.table!;
    for (const socket of this.members.keys()) if (socket !== except) this.send(socket, { t: "table-seat", id: table.data.id, seat: table.seatOf(id), away });
    this.ctx.waitUntil(this.ctx.storage.put("table", table.data));
  }

  private chat(socket: WebSocket, member: Member, text: unknown, meant: unknown): void {
    if (typeof text !== "string") return;
    // Line breaks and invisible characters could fake other people's lines.
    const line = text.replace(/[\p{Cc}\p{Cf}\p{Zl}\p{Zp}]+/gu, " ").trim();
    if (!line) return;
    if (!member.grownUp) return this.send(socket, { t: "notice", code: "age" });
    if (this.isTooFast(socket, member)) return;

    const letters = [...line];
    if (letters.length > LIMITS.chatLength) this.send(socket, { t: "notice", code: "cut" });
    const shown = clean(letters.slice(0, LIMITS.chatLength).join(""));
    this.tellListeners(socket, member, meant, (reader) => ({ text: reader.grownUp ? shown : "", phrase: -1, hidden: !reader.grownUp }));
  }

  /** Sends a chat line to everyone who may read this person now, unless it was meant for a smaller group. */
  private tellListeners(socket: WebSocket, from: Member, meant: unknown, line: (reader: Member) => { text: string; phrase: number; hidden: boolean }): void {
    const group = this.village?.groupOf(from.id) ?? "all";
    if (group === "none") return this.send(socket, { t: "notice", code: "night" });
    if ((meant === "wolves" || meant === "ghosts") && meant !== group) return this.send(socket, { t: "notice", code: "late" });
    for (const [other, reader] of this.members) {
      if (this.canHear(from, reader)) this.send(other, { t: "chat", from: from.id, ...line(reader), group: group === "all" ? "" : group });
    }
  }

  private canHear(speaker: Member, listener: Member): boolean {
    return this.village?.canHear(speaker.id, listener.id) ?? true;
  }

  // ---- The games that the players' devices run in step ----

  private async startTable(member: Member, message: Extract<ClientMessage, { t: "table-start" }>): Promise<void> {
    const setup = readSetup(message.setup);
    if (!setup || member.id !== this.hostId() || this.village) return;
    // Start was tapped twice.
    if (this.table && this.table.moves.length === 0 && Date.now() - this.table.data.startedAt < LIMITS.startAgainMs) return;
    const table = Table.begin(setup, message.build, this.everyone().filter((person) => this.isIn(person)), Date.now());
    if (!table) return;
    if (this.everyone().filter(p => table.seatOf(p.id) < 0).length > LIMITS.spectators) {
      return this.tellAll({ t: "notice", code: "spectators" });
    }
    // Someone in a short drop starts too. When they do not come back, leave() gives their seat to a bot.
    await this.forgetTable();
    this.table = table;
    this.setup = setup;
    this.driver = this.findDriver();
    for (const socket of this.members.keys()) this.showTable(socket);
    await this.ctx.storage.put({ table: table.data, setup });
  }

  /** Sends the whole game to one player. `back`: the person who just came in, who may have a seat in it. */
  private showTable(socket: WebSocket, back = ""): void {
    if (!this.table) return this.send(socket, { t: "table-off", stopped: false });
    if (this.table.setAway(back, false)) this.tellSeat(back, false, socket);
    this.pickDriver();
    if (!this.table.canReplay(this.members.get(socket)!.id)) {
      this.send(socket, { t: "table-off", stopped: false });
      return this.send(socket, { t: "notice", code: "private-deal" });
    }
    this.send(socket, { t: "table", table: this.table.view(this.driver, Date.now()) });
  }

  private async playMove(member: Member, message: Extract<ClientMessage, { t: "table-play" }>): Promise<void> {
    const table = this.table;
    if (!table || !table.canReplay(member.id) || table.data.id !== message.id || !table.play(member.id, message.at, message.own, message.move, Date.now())) return;
    const at = table.moves.length - 1;
    const update = JSON.stringify({ t: "table-play", id: message.id, at, move: message.move });
    for (const [socket, reader] of this.members) {
      if (socket.readyState === WebSocket.OPEN && table.canReplay(reader.id)) socket.send(update);
    }
    if (message.own === true && table.wake(member.id)) this.tellSeat(member.id, false);
    const idle = table.countLate(message.late);
    if (idle) this.tellSeat(idle, true);
    else if (message.late) this.ctx.waitUntil(this.ctx.storage.put("table", table.data));
    const piece = Math.floor(at / MOVES_IN_PIECE);
    await this.ctx.storage.put(pieceName(piece), table.moves.slice(piece * MOVES_IN_PIECE));
  }

  private endTable(stopped: boolean): void {
    this.tellAll({ t: "table-off", stopped });
    this.ctx.waitUntil(this.forgetTable());
  }

  private async forgetTable(): Promise<void> {
    if (!this.table) return;
    const pieces = Math.ceil(this.table.moves.length / MOVES_IN_PIECE);
    // The next game waits until they say they are ready.
    for (const id of this.table.idle) {
      const member = this.find(id);
      if (member) this.setReady(member, false);
    }
    this.table = null;
    this.driver = "";
    await this.ctx.storage.delete("table");
    // At most 128 names at a time.
    for (let from = 0; from < pieces; from += 100) {
      await this.ctx.storage.delete(Array.from({ length: Math.min(100, pieces - from) }, (_, i) => pieceName(from + i)));
    }
  }

  /** The host's device moves the bots and the clock, or the next one while the host's page is in the background. */
  private findDriver(): string {
    const eligible = [...this.members.values()].filter(member => this.table?.canReplay(member.id))
      .sort((a, b) => a.joinedAt - b.joinedAt);
    return eligible.find(member => member.awake)?.id ?? eligible[0]?.id ?? "";
  }

  private pickDriver(): void {
    if (!this.table) return;
    const driver = this.findDriver();
    if (driver === this.driver) return;
    this.driver = driver;
    this.tellAll({ t: "table-driver", driver });
  }

  // ---- Full Moon ----

  private get moonSpeed(): number {
    return Math.max(1, Number(this.env.MOON_SPEED) || 1);
  }

  private async startMoon(socket: WebSocket, member: Member, message: Extract<ClientMessage, { t: "moon-start" }>): Promise<void> {
    if (member.id !== this.hostId() || this.village || this.table) return;
    const people = [...this.members.values()].filter((person) => this.isIn(person)).sort((a, b) => a.joinedAt - b.joinedAt).slice(0, MOON_PLAYERS.max);
    if (this.everyone().length - people.length > LIMITS.spectators) {
      return this.send(socket, { t: "notice", code: "spectators" });
    }
    // Full Moon setup is [talk time, seer, guard, witch, hunter, cupid]. Older hosts sent only talk time.
    const options = this.setup?.game === 5 ? this.setup.options : [];
    const deck = {
      seer: options[1] !== 0, guard: options[2] !== 0,
      witch: options[3] === 1, hunter: options[4] === 1, cupid: options[5] === 1,
    };
    this.village = Village.begin(people.map(({ id, secret, name, avatar }) => ({ id, secret, name, avatar })), message.bots, message.talk, this.moonSpeed, Date.now(), deck);
    if (!this.village) return this.send(socket, { t: "notice", code: "moon-people" });
    await this.showMoon();
  }

  /** The timer of Full Moon, and of an empty room. */
  async alarm(): Promise<void> {
    if (!this.village) {
      if (!this.closesAt || this.everyone().length > 0) return;
      if (Date.now() < this.closesAt) return this.ctx.storage.setAlarm(this.closesAt);
      this.closesAt = null;
      return this.ctx.storage.deleteAll();
    }
    // Nobody is left, not even in a short drop: the game would go round for ever.
    if (this.everyone().length === 0) {
      // Right after the server started again, everybody is still on the way back.
      const waitUntil = this.wokeAt + LIMITS.dropGraceMs;
      if (Date.now() < waitUntil) return this.ctx.storage.setAlarm(waitUntil);
      this.village = null;
      return this.empty();
    }
    this.tellSaid(this.village.tick(Date.now()));
    await this.showMoon();
    this.tellList();
  }

  /** After any change: shows everyone what they may see, brings voice in line, and sets the next timer. */
  private async showMoon(): Promise<void> {
    const village = this.village;
    if (village) {
      const now = Date.now();
      for (const [socket, member] of this.members) {
        const moon = village.viewFor(member.id, now);
        const key = JSON.stringify({ ...moon, left: Math.round((now + moon.left) / 1000) });
        if (this.shown.get(socket) === key) continue;
        this.shown.set(socket, key);
        this.send(socket, { t: "moon", moon });
      }
      if (village.isOver) this.village = null;
    }
    this.startPart();
    this.connectVoices();
    await this.keepMoon();
  }

  /**
   * In a new part of the day other people can be heard. The rings of everyone who speaks change with it. By night
   * nobody sees who joins, leaves or mutes voice, and in the morning they do again.
   */
  private startPart(): void {
    const part = this.village?.part ?? "";
    if (part === this.part) return;
    const isMorning = this.part.includes(" night ");
    this.part = part;
    const data = this.village?.data;
    const before = data?.voices;
    if (data) data.voices = this.village!.isNight ? Object.fromEntries(this.everyone().map((m) => [m.id, voiceOf(m)])) : null;
    for (const member of isMorning ? this.members.values() : []) {
      const old = before?.[member.id];
      const now = voiceOf(member);
      if (old?.voice !== now.voice || old.muted !== now.muted) this.tellPerson(member, false);
    }
    for (const member of this.members.values()) {
      if (!member.voice?.ready) continue;
      for (const [socket, listener] of this.members) {
        this.send(socket, { t: "speaking", id: member.id, on: this.speaking.has(member.id) && this.canHear(member, listener) });
      }
    }
  }

  private tellSaid(lines: Said[]): void {
    for (const said of lines) this.tellAll({ t: "moon-said", ...said });
  }

  private async keepMoon(): Promise<void> {
    if (!this.village) {
      await this.ctx.storage.delete("moon");
      // The last player may have left with the game: then the timer is the empty room's.
      return this.closesAt ? this.ctx.storage.setAlarm(this.closesAt) : this.ctx.storage.deleteAlarm();
    }
    await this.ctx.storage.put("moon", this.village.data);
    await this.ctx.storage.setAlarm(this.village.wakeAt);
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
        this.tellVoice(member);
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
      if (other.id !== member.id && other.voice?.ready && this.canHear(other, member)) talking.set(other.id, other.voice.session);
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
    this.speaking.delete(member.id);
    this.save(socket, member);
    this.answers.get(member.id)?.resolve(null);
    this.ctx.waitUntil(this.report(voice.bytes));
    if (!voice.ready) return;
    this.tellVoice(member);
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
    return [...this.members.values(), ...[...this.dropped.values()].map((drop) => drop.member)].sort((a, b) => a.joinedAt - b.joinedAt);
  }

  private find(id: string): Member | undefined {
    return this.everyone().find((member) => member.id === id);
  }

  /** Whoever was made the host, or else has been here longest, also through a short drop. */
  private hostId(): string | undefined {
    if (this.chosenHost && this.find(this.chosenHost)) return this.chosenHost;
    return this.everyone().reduce<Member | undefined>((first, m) => (!first || m.joinedAt < first.joinedAt ? m : first), undefined)?.id;
  }

  /** One person as another may see them. */
  private person(member: Member, reader: Member): Person {
    const voices = this.isVoiceHidden(member, reader) ? this.village?.data.voices : null;
    return {
      id: member.id,
      name: member.name,
      avatar: member.avatar,
      host: member.id === this.hostId(),
      ready: member.ready,
      ...(voices ? (voices[member.id] ?? { voice: false, muted: false }) : voiceOf(member)),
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
    const payload = JSON.stringify(message);
    for (const socket of this.members.keys()) if (socket.readyState === WebSocket.OPEN) socket.send(payload);
  }

  // By night: that anything changed at all would already give a wolf away.
  private isVoiceHidden(member: Member, reader: Member): boolean {
    return !!this.village?.data.voices && !this.canHear(member, reader);
  }

  /** Somebody joined, left or muted voice. */
  private tellVoice(member: Member): void {
    for (const [socket, reader] of this.members) {
      if (!this.isVoiceHidden(member, reader)) this.send(socket, { t: "person", person: this.person(member, reader), joined: false });
    }
  }

  private tellPerson(member: Member, joined: boolean, except?: WebSocket): void {
    for (const [socket, reader] of this.members) if (socket !== except) this.send(socket, { t: "person", person: this.person(member, reader), joined });
  }
}

const voiceOf = (member: Member) => ({ voice: member.voice?.ready ?? false, muted: member.voice?.muted ?? false });

function uniqueName(name: unknown, others: Member[]): string {
  const base = tidyName(name);
  const taken = new Set(others.map((other) => other.name.toLowerCase()));
  let candidate = base;
  for (let n = 2; taken.has(candidate.toLowerCase()); n++) {
    const suffix = " " + n;
    candidate = [...base].slice(0, LIMITS.nameLength - suffix.length).join("").trimEnd() + suffix;
  }
  return candidate;
}

function tidyName(name: unknown): string {
  const letters = typeof name === "string" ? [...name.normalize("NFC").replace(/[^\p{L}\p{M}\p{N} ]/gu, "").replace(/\s+/g, " ").trim()] : [];
  const short = letters.slice(0, LIMITS.nameLength).join("").trim();
  return short ? clean(short) : "Player";
}
