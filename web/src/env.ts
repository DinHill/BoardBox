import type { RoomServer } from "./room.ts";
import type { VoiceBudget } from "./budget.ts";
import type { RoomList } from "./list.ts";

/** Settings and secrets. See wrangler.jsonc. */
export interface Env {
  ASSETS: Fetcher;
  /** Only the loopback development server binds this HTML. */
  LOCAL_VOICE_TEST?: string;
  ROOMS: DurableObjectNamespace<RoomServer>;
  BUDGET: DurableObjectNamespace<VoiceBudget>;
  LIST: DurableObjectNamespace<RoomList>;
  GUESTS: string;
  UNITY_PROJECT_ID: string;
  REALTIME_URL: string;
  VOICE_GB_PER_MONTH: string;
  /** Only for tests: how many times faster the timers of Full Moon run. */
  MOON_SPEED?: string;
  /** Only for tests: how many milliseconds an empty room stays open. */
  KEEP_ROOM_MS?: string;
  /** Only for tests: how many milliseconds a host has to answer "Are you still there?". */
  ASK_HOST_MS?: string;
  /** Only for tests: after how many milliseconds of silence the room list asks a room. */
  LIST_CHECK_MS?: string;
  REALTIME_APP_ID?: string;
  REALTIME_APP_SECRET?: string;
  TURN_KEY_ID?: string;
  TURN_KEY_SECRET?: string;
}
