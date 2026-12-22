import { DurableObject } from "cloudflare:workers";
import type { Env } from "./env.ts";

const STOP_AT = 0.9;

/**
 * Counts the month's voice data for the whole site, in one place. It is an estimate from call lengths:
 * Cloudflare has no spending limit to set, so voice stops taking new people before the free amount runs out.
 */
export class VoiceBudget extends DurableObject<Env> {
  /** Adds sent bytes. Returns whether new people may still join voice. */
  async add(bytes: number): Promise<boolean> {
    const month = new Date().toISOString().slice(0, 7);
    const used = ((await this.ctx.storage.get<number>(month)) ?? 0) + Math.max(0, bytes);
    if (bytes > 0) await this.ctx.storage.put(month, used);
    return used < Number(this.env.VOICE_GB_PER_MONTH) * 1e9 * STOP_AT;
  }
}
