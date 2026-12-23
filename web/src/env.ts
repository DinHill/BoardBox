import type { RoomServer } from "./room.ts";
import type { VoiceBudget } from "./budget.ts";

/** Settings and secrets. See wrangler.jsonc. */
export interface Env {
  ROOMS: DurableObjectNamespace<RoomServer>;
  BUDGET: DurableObjectNamespace<VoiceBudget>;
  GUESTS: string;
  UNITY_PROJECT_ID: string;
  REALTIME_URL: string;
  VOICE_GB_PER_MONTH: string;
  /** Only for tests: how many times faster the timers of Full Moon run. */
  MOON_SPEED?: string;
  REALTIME_APP_ID?: string;
  REALTIME_APP_SECRET?: string;
  TURN_KEY_ID?: string;
  TURN_KEY_SECRET?: string;
}
