import { LIMITS, type Setup, type TableSeat, type TableView } from "./protocol.ts";

/** A seat with what lets a player who was gone for a while take it back. */
interface Seat extends TableSeat {
  secret: string;
  /** Here, but does nothing. A bot plays until they touch the game. Players see it as `away`. */
  idle?: boolean;
  /** Turns in a row in which their time ran out. */
  late?: number;
}

/** One running game, in plain data, so it survives the room server sleeping. The moves are stored apart from it. */
export interface TableData {
  id: string;
  /** Which version of the game started it. Another version could count differently. */
  build: string;
  /** Shuffles the cards and rolls the dice, the same for everyone. */
  seed: string;
  setup: Setup;
  seats: Seat[];
  startedAt: number;
}

/** "" for an empty seat, "bot:ANIMAL:NAME NUMBER" for a bot, or a person's ID. */
const BOT = /^bot:[a-z]{1,20}:\d$/;
const SEAT = /^[\w-]{0,64}$/;
/** The decision a move is for, who makes it, and up to 24 numbers that only the game understands. */
const MOVE = /^-?\d{1,18}( -?\d{1,9}){2,25}$/;

/** What the host picked in the room, or null when it makes no sense. */
export function readSetup(value: unknown): Setup | null {
  const { game, options, seats } = (value ?? {}) as Partial<Setup>;
  if (!Number.isInteger(game) || game! < 0 || game! > 20) return null;
  if (!Array.isArray(options) || options.length > 20 || !options.every((n) => Number.isInteger(n) && n >= 0 && n < 20)) return null;
  if (!Array.isArray(seats) || seats.length > LIMITS.seats || !seats.every((s) => typeof s === "string" && (BOT.test(s) || SEAT.test(s)))) return null;
  return { game: game!, options, seats };
}

/**
 * A game that every player's device plays by itself, in step with the others: the same cards and dice, and the same
 * moves in the same order. This server knows no rules. It gives the moves their order and checks who may send them,
 * and a move that the rules do not allow does nothing on every device.
 */
export class Table {
  readonly data: TableData;
  readonly moves: string[];
  private movedAt = Date.now();
  /** The seat that the last move was made for because its time was over, or -1. One late turn can take several moves. */
  private lateSeat = -1;

  constructor(data: TableData, moves: string[]) {
    this.data = data;
    this.moves = moves;
  }

  /** Seats the people who are still here, and the bots. Null with fewer than two players. */
  static begin(setup: Setup, build: unknown, people: { id: string; secret: string; name: string; avatar: string }[], now: number): Table | null {
    const seats = setup.seats.flatMap((taken): Seat[] => {
      if (BOT.test(taken)) return [{ id: taken, secret: "", name: "", avatar: taken.split(":")[1]!, bot: true, away: false }];
      const person = people.find((p) => p.id === taken);
      return person ? [{ id: person.id, secret: person.secret, name: person.name, avatar: person.avatar, bot: false, away: false }] : [];
    });
    if (seats.length < 2 || seats.every((seat) => seat.bot) || new Set(seats.map((seat) => seat.id)).size < seats.length) return null;
    const seed = crypto.getRandomValues(new BigUint64Array(1))[0]!.toString();
    const version = typeof build === "string" ? build.slice(0, 64) : "";
    return new Table({ id: crypto.randomUUID(), build: version, seed, setup, seats, startedAt: now }, []);
  }

  /** True when no person is left to play. */
  get isEmpty(): boolean {
    return this.data.seats.every((seat) => seat.bot || seat.away);
  }

  /** The people who should be playing. */
  get playing(): string[] {
    return this.data.seats.flatMap((seat) => (seat.bot || seat.away ? [] : [seat.id]));
  }

  // Last Card and Short Fuse use a shared deal. Only authenticated seats need the seed or replay.
  get privateDeal(): boolean {
    return this.data.setup.game === 0 || this.data.setup.game === 4;
  }

  canReplay(id: string): boolean {
    return !this.privateDeal || this.seatOf(id) >= 0;
  }

  seatOf(id: string): number {
    return this.data.seats.findIndex((seat) => !seat.bot && seat.id === id);
  }

  /** Somebody left, and a bot plays on, or they came back. False when nothing changed. */
  setAway(id: string, away: boolean): boolean {
    const seat = this.data.seats[this.seatOf(id)];
    if (!seat || (seat.away === away && !seat.idle)) return false;
    seat.away = away;
    seat.idle = false;
    seat.late = 0;
    return true;
  }

  /** Somebody who did nothing touched the game again. False when no bot was playing for them. */
  wake(id: string): boolean {
    const seat = this.data.seats[this.seatOf(id)];
    if (!seat) return false;
    seat.late = 0;
    if (!seat.idle) return false;
    seat.idle = false;
    return true;
  }

  /** The people who are here and let a bot play for them. */
  get idle(): string[] {
    return this.data.seats.flatMap((seat) => (seat.idle ? [seat.id] : []));
  }

  /**
   * The last move was made for a player whose time was over, after this many seconds. Returns their ID when that was
   * once too often, and a bot plays for them now.
   */
  countLate(seconds: unknown): string | null {
    const at = Number(this.moves[this.moves.length - 1]!.split(" ")[1]);
    const seat = this.data.seats[at];
    const waited = typeof seconds === "number" && seconds > 0 ? seconds : 0;
    const isSameTurn = this.lateSeat === at;
    this.lateSeat = waited > 0 ? at : -1;
    if (!seat || seat.bot || seat.away || seat.idle || waited === 0 || isSameTurn) return null;
    seat.late = (seat.late ?? 0) + (waited >= LIMITS.idleSeconds ? LIMITS.idleTurns : 1);
    if (seat.late < LIMITS.idleTurns) return null;
    seat.idle = true;
    return seat.id;
  }

  /**
   * Adds a move to the game. A player's own move always counts, and the game decides what it still does. A move for a
   * bot, for the clock, or for somebody whose time is up can come from anyone's device, so it only counts when no other
   * move came first.
   */
  play(by: string, at: unknown, own: unknown, move: unknown, now: number): boolean {
    if (typeof move !== "string" || !MOVE.test(move) || this.moves.length >= LIMITS.tableMoves) return false;
    const seat = this.data.seats[Number(move.split(" ")[1])];
    const isTheirs = !!seat && !seat.bot && seat.id === by;
    if (own === true) {
      if (!isTheirs) return false;
    } else {
      if (at !== this.moves.length) return false;
      // Nobody can hurry a player who is here.
      if (seat && !isTheirs && !seat.bot && !seat.away && !seat.idle && now - this.movedAt < LIMITS.absentMs) return false;
    }
    this.moves.push(move);
    this.movedAt = now;
    return true;
  }

  /** The whole game so far, for somebody who starts, comes back or only watches. */
  view(driver: string, now: number): TableView {
    const { id, build, seed, setup, seats, startedAt } = this.data;
    return { id, build, seed, setup, driver, age: now - startedAt, moves: this.moves, seats: seats.map(({ id, name, avatar, bot, away, idle }) => ({ id, name, avatar, bot, away: away || idle === true })) };
  }
}
