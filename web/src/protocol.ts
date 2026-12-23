// The messages between a player and the room server, as JSON over one WebSocket.
// The Unity side (RoomLink.cs) and public/room-client.js speak the same ones: change them together.

import type { MoonLine, MoonView } from "./moon.ts";

export const LIMITS = {
  /** 8 seats and 10 spectators. */
  people: 18,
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
  /** How long a browser may take to answer a voice offer. */
  voiceAnswerMs: 15_000,
  kickMs: 10 * 60_000,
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
} as const;

/** What everyone in a room may know about a person. */
export interface Person {
  id: string;
  name: string;
  avatar: string;
  host: boolean;
  voice: boolean;
  muted: boolean;
}

/** Who a chat line was for: everyone, or in Full Moon only the wolves or the players who are out. */
export type ChatGroup = "" | "wolves" | "ghosts";

export type ClientMessage =
  | { t: "hello"; name: string; avatar: string; grownUp?: boolean; token?: string; id?: string; secret?: string }
  | { t: "age"; grownUp: boolean }
  // `group`: who the sender thinks can read it. A line for the wolves that arrives after the night is not sent.
  | { t: "chat"; text: string; group?: ChatGroup }
  | { t: "quick"; phrase: number; group?: ChatGroup }
  | { t: "kick"; id: string }
  | { t: "lock"; on: boolean }
  | { t: "speaking"; on: boolean }
  | { t: "mute"; on: boolean }
  // Voice setup. `attempt` marks one try at joining, so late answers to an old try are ignored.
  | { t: "voice-start"; attempt: number }
  | { t: "voice-publish"; attempt: number; sdp: string; mid: string; muted: boolean }
  | { t: "voice-ready"; attempt: number }
  | { t: "voice-answer"; attempt: number; sdp: string }
  | { t: "voice-leave" }
  // Full Moon, the one game this server runs itself. Only the host starts it.
  | { t: "moon-start"; bots: number; talk: number }
  | { t: "moon-pick"; target: number }
  | { t: "moon-ready" }
  | { t: "moon-say"; line: MoonLine; about: number };

export type ServerMessage =
  | { t: "welcome"; id: string; secret: string; people: Person[]; locked: boolean; voice: boolean }
  | { t: "person"; person: Person; joined: boolean }
  | { t: "left"; id: string; kicked: boolean }
  | { t: "chat"; from: string; text: string; phrase: number; hidden: boolean; group: ChatGroup }
  | { t: "locked"; on: boolean }
  | { t: "speaking"; id: string; on: boolean }
  /** A line was not sent as typed: "slow" (held back), "cut" (shortened), "age" (needs the age answer), "night" (the village sleeps),
   *  "late" (meant for fewer people than would read it now). */
  | { t: "notice"; code: "slow" | "cut" | "age" | "night" | "late" | "moon-people" }
  /** Full Moon as you may see it. `left`: milliseconds until this part ends. */
  | { t: "moon"; moon: MoonView & { left: number; game: string } }
  /** No game is running here. Someone who still shows one missed its end. */
  | { t: "moon-off" }
  /** A living player used a talk button. Seats are places in `moon.players`. */
  | { t: "moon-said"; seat: number; line: MoonLine; about: number }
  | { t: "voice-go"; attempt: number; iceServers: unknown[] }
  | { t: "voice-published"; attempt: number; sdp: string }
  | { t: "voice-offer"; attempt: number; sdp: string; tracks: { mid: string; id: string }[] }
  | { t: "voice-gone"; attempt: number; id: string }
  /** Voice ended for you. "retry" means trying again may work. */
  | { t: "voice-failed"; attempt: number; code: "age" | "full" | "off" | "budget" | "retry" };
