import type { Env } from "./env.ts";

export { RoomServer } from "./room.ts";
export { VoiceBudget } from "./budget.ts";

const ROOM_PATH = /^\/api\/room\/([A-Za-z0-9_-]{4,64})$/;

export default {
  async fetch(request: Request, env: Env): Promise<Response> {
    const url = new URL(request.url);
    const room = ROOM_PATH.exec(url.pathname);
    if (!room) return new Response("Not found", { status: 404 });
    if (request.headers.get("Upgrade")?.toLowerCase() !== "websocket") return new Response("Expected a WebSocket", { status: 426 });
    if (!isAllowedOrigin(request, url, env)) return new Response("Wrong site", { status: 403 });
    return env.ROOMS.getByName(room[1]).fetch(request);
  },
} satisfies ExportedHandler<Env>;

/** Other websites must not open rooms with a visitor's browser. Unity's Editor sends no Origin: allowed for guests only. */
function isAllowedOrigin(request: Request, url: URL, env: Env): boolean {
  const origin = request.headers.get("Origin");
  if (!origin) return env.GUESTS === "on";
  if (!URL.canParse(origin)) return false;
  const from = new URL(origin);
  if (from.host === url.host) return true;
  return env.GUESTS === "on" && (from.hostname === "localhost" || from.hostname === "127.0.0.1");
}
