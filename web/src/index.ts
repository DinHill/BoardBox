import type { Env } from "./env.ts";
import { serveBuild } from "./build.ts";

export { RoomServer } from "./room.ts";
export { VoiceBudget } from "./budget.ts";
export { RoomList } from "./list.ts";

const ROOM_PATH = /^\/api\/room\/([A-Za-z0-9]{6})$/;
const GAME_PATH = "/play/";
// What a friend gets: /r/KTM482 or /r/KTM-482.
const INVITE_PATH = /^\/r\/([A-Za-z0-9]{3}-?[A-Za-z0-9]{3})\/?$/;

export default {
  async fetch(request: Request, env: Env): Promise<Response> {
    const url = new URL(request.url);
    if (url.pathname.startsWith("/play/Build/")) return serveBuild(request, env.ASSETS);
    if (url.pathname === "/voice-test.html" && url.hostname === "127.0.0.1" && env.LOCAL_VOICE_TEST) {
      return new Response(env.LOCAL_VOICE_TEST, { headers: { "Content-Type": "text/html; charset=utf-8", "Cache-Control": "no-store" } });
    }
    // The game always runs under one address, so the browser keeps one set of saved names and settings.
    if (url.pathname === "/") return env.ASSETS.fetch(request);
    if (url.pathname.startsWith("/r/")) {
      const code = INVITE_PATH.exec(url.pathname)?.[1].replace("-", "").toUpperCase();
      return goTo(code ? `${GAME_PATH}?room=${code}` : GAME_PATH);
    }
    if (url.pathname === "/api/rooms") {
      if (request.method !== "GET") return new Response("Only GET", { status: 405 });
      return Response.json({ rooms: await env.LIST.getByName("all").all() }, { headers: { "Cache-Control": "no-store" } });
    }
    const room = ROOM_PATH.exec(url.pathname);
    if (!room) return new Response("Not found", { status: 404 });
    if (request.headers.get("Upgrade")?.toLowerCase() !== "websocket") return new Response("Expected a WebSocket", { status: 426 });
    if (!isAllowedOrigin(request, url, env)) return new Response("Wrong site", { status: 403 });
    return env.ROOMS.getByName(room[1].toUpperCase()).fetch(request);
  },
} satisfies ExportedHandler<Env>;

const goTo = (place: string) => new Response(null, { status: 302, headers: { Location: place, "Cache-Control": "no-store" } });

/** Other websites must not open rooms with a visitor's browser. Unity's Editor sends no Origin: allowed for guests only. */
function isAllowedOrigin(request: Request, url: URL, env: Env): boolean {
  const origin = request.headers.get("Origin");
  if (!origin) return env.GUESTS === "on";
  if (!URL.canParse(origin)) return false;
  const from = new URL(origin);
  if (from.host === url.host) return true;
  return env.GUESTS === "on" && (from.hostname === "localhost" || from.hostname === "127.0.0.1");
}
