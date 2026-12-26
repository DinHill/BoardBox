import { existsSync, readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";
import { unstable_startWorker as startWorker } from "wrangler";
import { startLocalRealtime } from "./local-realtime.mjs";

const inWeb = (path) => fileURLToPath(new URL("../" + path, import.meta.url));

/**
 * Runs the site and room server on this PC, with guests allowed. Voice uses Cloudflare when .dev.vars exists,
 * and the local stand-in otherwise. port 0 picks a free one, and vars
 * replaces settings from wrangler.jsonc. Returns { url, usesCloudflare, close }.
 */
export async function startServer({ port = 0, forceLocal = false, persist = true, logLevel = "warn", vars = {}, voiceTest = false } = {}) {
  const usesCloudflare = !forceLocal && existsSync(inWeb(".dev.vars"));
  const realtime = usesCloudflare ? null : await startLocalRealtime();
  const text = (value) => ({ type: "plain_text", value });
  const worker = await startWorker({
    config: inWeb("wrangler.jsonc"),
    bindings: {
      GUESTS: text("on"),
      ...(voiceTest && { LOCAL_VOICE_TEST: text(readFileSync(inWeb("tools/voice-test.html"), "utf8")) }),
      ...Object.fromEntries(Object.entries(vars).map(([name, value]) => [name, text(value)])),
      ...(realtime && { REALTIME_URL: text(realtime.url), REALTIME_APP_ID: text("local"), REALTIME_APP_SECRET: text("local") }),
    },
    dev: { server: { hostname: "127.0.0.1", port }, persist: persist ? undefined : false, inspector: false, watch: false, logLevel },
  });
  await worker.ready;
  return {
    url: (await worker.url).origin,
    usesCloudflare,
    async close() {
      await worker.dispose();
      await realtime?.close();
    },
  };
}
