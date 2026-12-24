import { DurableObject } from "cloudflare:workers";
import type { Env } from "./env.ts";

/** One open room as strangers may see it. */
export interface ListedRoom {
  code: string;
  /** The game's own number. */
  game: number;
  host: string;
  avatar: string;
  /** Seats with a person or a bot. */
  taken: number;
  seats: number;
  playing: boolean;
}

interface Kept {
  room: ListedRoom;
  /** When the room was last heard of. */
  at: number;
}

/** More than one screen can show, and a limit to what somebody who opens rooms all day can fill. */
const MOST_ROOMS = 100;
const MOST_CHECKS = 20;
const CHECK_AFTER_MS = 5 * 60_000;
const nameOf = (code: string) => "room:" + code;

/**
 * The rooms whose hosts want to be found, in one place for the whole site. A room reports its own changes. A room that
 * was silent for a while is asked, but only when somebody looks, so nothing runs while nobody does.
 */
export class RoomList extends DurableObject<Env> {
  private readonly rooms = new Map<string, Kept>();

  constructor(ctx: DurableObjectState, env: Env) {
    super(ctx, env);
    ctx.blockConcurrencyWhile(async () => {
      for (const kept of (await ctx.storage.list<Kept>({ prefix: "room:" })).values()) this.rooms.set(kept.room.code, kept);
    });
  }

  async show(room: ListedRoom): Promise<void> {
    if (!this.rooms.has(room.code) && this.rooms.size >= MOST_ROOMS) return;
    const kept = { room, at: Date.now() };
    this.rooms.set(room.code, kept);
    await this.ctx.storage.put(nameOf(room.code), kept);
  }

  async hide(code: string): Promise<void> {
    if (this.rooms.delete(code)) await this.ctx.storage.delete(nameOf(code));
  }

  /** Rooms that wait for players come first, then the ones that changed last. */
  async all(): Promise<ListedRoom[]> {
    const checkAfter = Number(this.env.LIST_CHECK_MS) || CHECK_AFTER_MS;
    const silent = [...this.rooms.values()].filter((kept) => Date.now() - kept.at >= checkAfter).slice(0, MOST_CHECKS);
    await Promise.all(silent.map((kept) => this.check(kept)));
    return [...this.rooms.values()].sort((a, b) => Number(a.room.playing) - Number(b.room.playing) || b.at - a.at).map((kept) => kept.room);
  }

  /** A room can end without a word, for example when the server starts again. */
  private async check(kept: Kept): Promise<void> {
    const { code } = kept.room;
    try {
      const room = await this.env.ROOMS.getByName(code).listing();
      // It reported by itself meanwhile.
      if (this.rooms.get(code) !== kept) return;
      await (room ? this.show(room) : this.hide(code));
    } catch (error) {
      console.warn("Room list: a room did not answer", String(error));
    }
  }
}
