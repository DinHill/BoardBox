// The messages between a player and the room server, as JSON over one WebSocket.
// The Unity side (RoomLink.cs) and public/room-client.js speak the same ones: change them together.

import type { MoonLine, MoonView } from "./moon.ts";

export const LIMITS = {
  /** 8 seats and 10 spectators. */
  people: 18,
  spectators: 10,
  seats: 8,
  talkers: 8,
  nameLength: 16,
  chatLength: 200,
  /** Chat lines allowed in chatWindowMs. */
  chatLines: 5,
  chatWindowMs: 10_000,
  /** Any messages allowed in a second. More closes the connection. */
  messagesPerSecond: 30,
  messageBytes: 64 * 1024,
  /** A dropped player is shown as still here for this long, so a short drop makes no noise. */
  dropGraceMs: 8_000,
  /** An empty room keeps its code for this long, so a friend with the link still finds it. */
  keepRoomMs: 10 * 60_000,
  /** How long a browser may take to answer a voice offer. */
  voiceAnswerMs: 15_000,
  kickMs: 10 * 60_000,
  /** More than any game needs, so nobody can fill the storage. */
  tableMoves: 20_000,
  /** The least time a player who is here has before another device may move for them. */
  absentMs: 4_000,
  /** After this many turns in a row in which a player's time ran out, a bot plays for them until they touch the game again. */
  idleTurns: 2,
  /** One wait as long as this is enough for that. It happens when the timers are off. */
  idleSeconds: 150,
  /** How long a host has to answer "Are you still there?" before whoever asked becomes the host. */
  askHostMs: 15_000,
  /** A host who just answered is not asked again for this long. */
  askAgainMs: 60_000,
  /** A second start this soon is a double tap. */
  startAgainMs: 3_000,
} as const;

/** Quick chat is sent as a number, so it needs no filter: 12 phrases, 12 emotes, then "Last card!" (UiText.cs has them). */
export const QUICK_LINES = 25;

/** Why a connection was closed. The client does not reconnect after any of these. */
export const CLOSE = {
  /** Sent by the client: leaving on purpose, so no waiting for them to come back. */
  bye: 4000,
  replaced: 4001,
  kicked: 4003,
  full: 4004,
  locked: 4005,
  signIn: 4006,
  badMessage: 4007,
  /** Nobody opened a room with this code, or it closed. */
  noRoom: 4008,
  codeTaken: 4009,
  staleListing: 4010,
} as const;

/** What everyone in a room may know about a person. */
export interface Person {
  id: string;
  name: string;
  avatar: string;
  host: boolean;
  /** Wants the next game to start. The host does not have to say so. */
  ready: boolean;
  voice: boolean;
  muted: boolean;
}

/** Who a chat line was for: everyone, or in Full Moon only the wolves or the players who are out. */
export type ChatGroup = "" | "wolves" | "ghosts";

/** What the host picked in the room. The numbers are the game's own: the server only passes them on. */
export interface Setup {
  game: number;
  options: number[];
  /** "" for an empty seat, "bot:ANIMAL:NAME NUMBER" for a bot, or a person's ID. */
  seats: string[];
}

export interface TableSeat {
  id: string;
  /** Empty for a bot: the game knows its bots' names. */
  name: string;
  avatar: string;
  bot: boolean;
  /** The person left, or is here and does nothing. A bot plays on until they come back. */
  away: boolean;
}

/** A running game: with the seed and the moves, every device gets to the same place by itself. */
export interface TableView {
  id: string;
  build: string;
  seed: string;
  setup: Setup;
  seats: TableSeat[];
  /** Whose device moves the bots and the clock. */
  driver: string;
  /** Milliseconds since the start. */
  age: number;
  moves: string[];
}

export type ClientMessage =
  // `join`: the player typed a code or followed a link, so the room must be there already.
  | { t: "hello"; name: string; avatar: string; grownUp?: boolean; token?: string; id?: string; secret?: string; join?: boolean; fromList?: boolean }
  | { t: "age"; grownUp: boolean }
  // `group`: who the sender thinks can read it. A line for the wolves that arrives after the night is not sent.
  | { t: "chat"; text: string; group?: ChatGroup }
  | { t: "quick"; phrase: number; group?: ChatGroup }
  | { t: "kick"; id: string }
  // Host only: makes somebody else the host.
  | { t: "make-host"; id: string }
  // Everybody but the host: the next game may start. A new game or setting takes it back.
  | { t: "ready"; on: boolean }
  // Everybody but the host: the host does nothing. Without an answer, the sender becomes the host.
  | { t: "ask-host" }
  // The player touched the game: ends the bot that plays for them, and answers "Are you still there?".
  | { t: "here" }
  | { t: "lock"; on: boolean }
  // Host only, 13 and over: strangers may find the room in the list on the first screen.
  | { t: "list"; on: boolean }
  | { t: "speaking"; on: boolean }
  | { t: "mute"; on: boolean }
  // Voice setup. `attempt` marks one try at joining, so late answers to an old try are ignored.
  | { t: "voice-start"; attempt: number }
  | { t: "voice-publish"; attempt: number; sdp: string; mid: string; muted: boolean }
  | { t: "voice-ready"; attempt: number }
  | { t: "voice-answer"; attempt: number; sdp: string }
  | { t: "voice-leave" }
  // The game's page went to the background, where it stands still, or came back.
  | { t: "awake"; on: boolean }
  | { t: "take-seat"; at: number }
  // Host only: the game, its settings and the seats, after every change in the room.
  | { t: "setup"; setup: Setup }
  // The games that the players' devices run themselves, in step. Only the host starts and stops one.
  | { t: "table-start"; setup: Setup; build: string }
  | { t: "table-stop" }
  // `at`: how many moves the sender has seen. `own`: a player's own move, which counts even when another came first.
  // `late`: the player's time was over, after this many seconds, and the game moves for them.
  | { t: "table-play"; id: string; at: number; own: boolean; move: string; late?: number }
  // The game is over on the sender's device.
  | { t: "table-over"; id: string; at: number }
  // Full Moon, the one game this server runs itself, because its roles are secret. Only the host starts it.
  | { t: "moon-start"; bots: number; talk: number }
  | { t: "moon-pick"; target: number }
  | { t: "moon-ready" }
  | { t: "moon-say"; line: MoonLine; about: number };

export type ServerMessage =
  | { t: "welcome"; id: string; secret: string; people: Person[]; locked: boolean; listed: boolean; voice: boolean }
  | { t: "person"; person: Person; joined: boolean }
  | { t: "left"; id: string; kicked: boolean }
  | { t: "chat"; from: string; text: string; phrase: number; hidden: boolean; group: ChatGroup }
  | { t: "locked"; on: boolean }
  | { t: "listed"; on: boolean }
  /** To the host: somebody asks whether you are still there. Answer with "here" within `ms`. */
  | { t: "still-there"; by: string; ms: number }
  | { t: "speaking"; id: string; on: boolean }
  /** A line was not sent as typed: "slow" (held back), "cut" (shortened), "age" (needs the age answer), "night" (the village sleeps),
   *  "late" (meant for fewer people than would read it now). Or: "asked" (the host was asked), "host-here" (the host answered). */
  | { t: "notice"; code: "slow" | "cut" | "age" | "night" | "late" | "moon-people" | "asked" | "host-here" | "seat-taken" | "spectators" | "private-deal" }
  /** Full Moon as you may see it. `left`: milliseconds until this part ends. */
  | { t: "moon"; moon: MoonView & { left: number; game: string } }
  /** No game is running here. Someone who still shows one missed its end. */
  | { t: "moon-off" }
  /** What the host picked in the room. */
  | { t: "setup"; setup: Setup }
  /** A game starts, or it was already running when you came. */
  | { t: "table"; table: TableView }
  /** Move number `at` of the game, counted from 0. */
  | { t: "table-play"; id: string; at: number; move: string }
  /** Somebody left the game or does nothing, and a bot plays for them, or they came back. */
  | { t: "table-seat"; id: string; seat: number; away: boolean }
  /** Somebody else's device moves the bots and the clock now. */
  | { t: "table-driver"; driver: string }
  /** No such game is running. `stopped`: the host ended it. */
  | { t: "table-off"; stopped: boolean }
  /** A living player used a talk button. Seats are places in `moon.players`. */
  | { t: "moon-said"; seat: number; line: MoonLine; about: number }
  | { t: "voice-go"; attempt: number; iceServers: unknown[] }
  | { t: "voice-published"; attempt: number; sdp: string }
  | { t: "voice-offer"; attempt: number; sdp: string; tracks: { mid: string; id: string }[] }
  | { t: "voice-gone"; attempt: number; id: string }
  /** Voice ended for you. "retry" means trying again may work. */
  | { t: "voice-failed"; attempt: number; code: "age" | "full" | "off" | "budget" | "retry" };
