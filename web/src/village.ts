import {
  MOON_LINES, MOON_PLAYERS, NONE, minimumPlayers, botPick, botSay, deal, next, pick, say, start, viewOf, wantVote,
  type Moon, type MoonDeck, type MoonLine, type MoonView, type Phase, type Said,
} from "./moon.ts";

/** How long each part of a day lasts, in seconds. The night never ends early: its length would give something away. */
const SECONDS: Record<Exclude<Phase, "over">, number> = {
  roles: 8,
  night: 30,
  match: 18,
  potions: 16,
  shot: 12,
  morning: 8,
  talk: 90,
  vote: 30,
  verdict: 8,
};
const TALK_CHOICES = [60, 90, 120];
const delays = {
  botSeconds: 5,
  allInSeconds: 1.5,
};
/** The same ones as in the room (DraftRoom.cs). With two people at the table, up to six play. */
const BOTS = [["Bot Pip", "frog"], ["Bot Moss", "turtle"], ["Bot Tilly", "duck"], ["Bot Oak", "bear"], ["Bot Fern", "koala"], ["Bot Dot", "penguin"]] as const;
/** For bots whose own animal a player already has, the room screen picks from the same ones (DraftRoom.cs). */
const SPARE_ANIMALS = ["frog", "turtle", "duck", "bear", "koala", "penguin", "tiger", "fox", "cat", "dog", "owl", "rabbit", "panda"];

export interface Seat {
  id: string;
  /** Lets a player who was gone for a while take the seat back. */
  secret: string;
  name: string;
  avatar: string;
  bot: boolean;
  /** The person left. A bot plays on until they come back. */
  away: boolean;
  /** Here, but did nothing for a whole day. A bot plays on until they touch the game. Players see it as `away`. */
  idle?: boolean;
  /** Did or said something since this day's talk began. */
  seen?: boolean;
}

/** One running game, in plain data, so it survives the room server sleeping. */
export interface VillageData {
  /** Different for every game, so a player who missed one end does not mix two games up. */
  game: string;
  moon: Moon;
  seats: Seat[];
  talk: number;
  endsAt: number;
  /** When the bots act in this phase. 0 when they have. */
  botsAt: number;
  /** By night: who was in voice, and muted, when it began. Only wolves talk then, so a change would show who they are. */
  voices: Record<string, { voice: boolean; muted: boolean }> | null;
}

/** A bot decides for this seat. */
const isPlayed = (seat: Seat) => seat.bot || seat.away || seat.idle === true;

const random = (count: number) => crypto.getRandomValues(new Uint32Array(1))[0]! % count;

/** One game of Full Moon in a room: seats, timers and bots around the rules, and who may hear whom. */
export class Village {
  readonly data: VillageData;
  private readonly speed: number;

  /** @param speed 1, or more to make every timer shorter in tests. */
  constructor(data: VillageData, speed: number) {
    this.data = data;
    this.speed = speed;
  }

  /** Seats everyone and deals. Null when there are too few players, with the bots, or too many people. */
  static begin(people: Omit<Seat, "bot" | "away">[], bots: number, talk: number, speed: number, now: number, deck?: MoonDeck): Village | null {
    if (people.length === 0 || people.length > MOON_PLAYERS.max) return null;
    const seats: Seat[] = people.map((person) => ({ ...person, bot: false, away: false }));
    const wanted = Math.min(Math.max(0, Math.trunc(bots) || 0), BOTS.length, MOON_PLAYERS.max - seats.length);
    if (seats.length + wanted < (deck ? minimumPlayers(deck) : MOON_PLAYERS.min)) return null;
    const taken = new Set(people.map((person) => person.avatar));
    for (const [name, own] of BOTS.slice(0, wanted)) {
      const isFree = (animal: string) => !taken.has(animal) && !BOTS.some((bot) => bot[1] === animal);
      const avatar = taken.has(own) ? (SPARE_ANIMALS.find(isFree) ?? own) : own;
      taken.add(avatar);
      seats.push({ id: "bot-" + avatar, secret: "", name, avatar, bot: true, away: false });
    }
    const village = new Village(
      { game: crypto.randomUUID(), voices: null, moon: start(deal(seats.length, random, deck)), seats, talk: TALK_CHOICES.includes(talk) ? talk : SECONDS.talk, endsAt: 0, botsAt: 0 },
      speed,
    );
    village.startPhase(now);
    return village;
  }

  get isOver(): boolean {
    return this.data.moon.phase === "over";
  }

  /** True when no person is left to play. */
  get isEmpty(): boolean {
    return this.data.seats.every((seat) => seat.bot || seat.away);
  }

  /** When tick() has to be called next. */
  get wakeAt(): number {
    return this.data.botsAt > 0 ? Math.min(this.data.botsAt, this.data.endsAt) : this.data.endsAt;
  }

  seatOf(id: string): number {
    return this.data.seats.findIndex((seat) => seat.id === id);
  }

  /** Somebody left, or came back. A bot does what they had not done yet. Returns what it said. */
  setAway(id: string, away: boolean, now: number): Said[] {
    const { moon, seats } = this.data;
    const seat = seats[this.seatOf(id)];
    if (!seat || seat.bot || (seat.away === away && !seat.idle)) return [];
    seat.away = away;
    seat.idle = false;
    seat.seen = true;
    if (!away) return [];
    const before = moon.said.length;
    this.botsAct([this.seatOf(id)]);
    // They may have been the last one everybody waited for.
    this.hurry(now);
    return moon.said.slice(before);
  }

  /** Somebody did or said something. "back" when a bot was playing for them, null when it changes nothing. */
  touch(id: string): "seen" | "back" | null {
    const seat = this.data.seats[this.seatOf(id)];
    if (!seat || seat.bot || (seat.seen && !seat.idle)) return null;
    const wasIdle = seat.idle === true;
    seat.seen = true;
    seat.idle = false;
    return wasIdle ? "back" : "seen";
  }

  /** The people who should be playing: seats without a bot. */
  get playing(): string[] {
    return this.data.seats.flatMap((seat) => (seat.bot || seat.away ? [] : [seat.id]));
  }

  /** Which part of which game this is. */
  get part(): string {
    const { game, moon } = this.data;
    return `${game} ${moon.phase} ${moon.day}`;
  }

  get isNight(): boolean {
    return ["night", "match", "potions"].includes(this.data.moon.phase);
  }

  /** Someone picks a player at night, or votes. */
  pick(id: string, target: unknown, now: number): boolean {
    if (!Number.isInteger(target) || !pick(this.data.moon, this.seatOf(id), target as number)) return false;
    this.hurry(now);
    return true;
  }

  /** Someone wants to vote now. When every person does, the talk ends. */
  ready(id: string, now: number): boolean {
    if (!wantVote(this.data.moon, this.seatOf(id))) return false;
    this.hurry(now);
    return true;
  }

  say(id: string, line: unknown, about: unknown): Said | null {
    const { moon } = this.data;
    const seat = this.seatOf(id);
    if (!MOON_LINES.includes(line as MoonLine) || !Number.isInteger(about)) return null;
    return say(moon, seat, line as MoonLine, about as number) ? moon.said[moon.said.length - 1]! : null;
  }

  /** Does what is due. Returns what the bots said. */
  tick(now: number): Said[] {
    const { data } = this;
    if (this.isOver) return [];
    if (now >= data.endsAt) {
      // Nobody waits for a bot that had no time to act.
      if (data.botsAt > 0) this.botsAct(this.played());
      if (data.moon.phase === "vote") this.findIdle();
      next(data.moon, random);
      this.startPhase(now);
      return [];
    }
    if (data.botsAt === 0 || now < data.botsAt) return [];
    data.botsAt = 0;
    const before = data.moon.said.length;
    this.botsAct(this.played());
    this.hurry(now);
    return data.moon.said.slice(before);
  }

  /** What one person may see, with the milliseconds left in this phase. */
  viewFor(id: string, now: number): MoonView & { left: number; game: string } {
    const people = this.data.seats.map((seat) => ({ id: seat.id, name: seat.name, avatar: seat.avatar, bot: isPlayed(seat), away: seat.away || seat.idle === true }));
    return { ...viewOf(this.data.moon, this.seatOf(id), people), game: this.data.game, left: this.isOver ? 0 : Math.max(0, this.data.endsAt - now) };
  }

  /**
   * By day everyone hears the living. By night only the wolves hear each other. Players who are out and people who
   * only watch hear each other all the time, and the living never hear them.
   */
  canHear(speaker: string, listener: string): boolean {
    if (this.isOver || speaker === listener) return true;
    const { moon } = this.data;
    const from = this.seatOf(speaker);
    const to = this.seatOf(listener);
    const isLiving = (seat: number) => seat >= 0 && moon.alive[seat] === true;
    if (!isLiving(from)) return !isLiving(to);
    if (!this.isNight) return true;
    return isLiving(to) && moon.roles[from] === "wolf" && moon.roles[to] === "wolf";
  }

  /** Who a person talks to now: "all", "wolves", "ghosts", or "none" for a villager at night. */
  groupOf(id: string): "all" | "wolves" | "ghosts" | "none" {
    const { moon } = this.data;
    const seat = this.seatOf(id);
    if (this.isOver) return "all";
    if (seat < 0 || !moon.alive[seat]) return "ghosts";
    return !this.isNight ? "all" : moon.roles[seat] === "wolf" ? "wolves" : "none";
  }

  private startPhase(now: number): void {
    const { data } = this;
    const phase = data.moon.phase;
    if (phase === "over") {
      data.endsAt = data.botsAt = 0;
      return;
    }
    if (phase === "talk") for (const seat of data.seats) seat.seen = false;
    data.endsAt = now + ((phase === "talk" ? data.talk : SECONDS[phase]) * 1000) / this.speed;
    const act = this.isNight || phase === "shot" || phase === "talk" || phase === "vote";
    data.botsAt = act && this.played().length > 0 ? now + (delays.botSeconds * 1000) / this.speed : 0;
  }

  // Whoever was silent all day and did not vote either.
  private findIdle(): void {
    this.data.seats.forEach((seat, index) => {
      if (this.data.moon.alive[index] && !isPlayed(seat) && !seat.seen) seat.idle = true;
    });
  }

  // The seats that a bot plays.
  private played(): number[] {
    return this.data.seats.flatMap((seat, index) => (isPlayed(seat) ? [index] : []));
  }

  private botsAct(seats: number[]): void {
    const { moon } = this.data;
    for (const seat of seats) {
      if (!moon.alive[seat] && moon.phase !== "shot") continue;
      if (moon.phase === "talk") {
        wantVote(moon, seat);
        const said = botSay(moon, seat, random);
        if (said) say(moon, said.seat, said.line, said.about);
      } else if (moon.phase === "shot" || moon.picks[seat] === NONE) {
        const target = botPick(moon, seat, random);
        if (target !== NONE) pick(moon, seat, target);
      }
    }
  }

  // Talk and vote end early when nobody has anything left to do. The night never does.
  private hurry(now: number): void {
    const { moon, seats } = this.data;
    const isDone = (seat: number) => !moon.alive[seat] || (moon.phase === "vote" ? moon.picks[seat] !== NONE : moon.phase === "talk" && moon.ready[seat] === true);
    const waits = seats.some((seat, index) => !isDone(index) && !(moon.phase === "talk" && isPlayed(seat)));
    if (!waits) this.data.endsAt = Math.min(this.data.endsAt, now + (delays.allInSeconds * 1000) / this.speed);
  }
}
