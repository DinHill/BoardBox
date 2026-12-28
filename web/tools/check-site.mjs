// Checks a site after a deploy: node tools/check-site.mjs https://address
// Every game file arrives as it was built, room links work, and two people can meet and chat in a room.
import { createHash } from "node:crypto";
import { readdirSync, readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";
import { brotliDecompressSync } from "node:zlib";
import { checkBuild } from "./build-budget.mjs";

const WAIT_MS = 10_000;
// Compare the exact staged files sent to Wrangler, including the final loader name.
const build = fileURLToPath(new URL("../public/play/", import.meta.url));
const site = process.argv[2]?.replace(/\/+$/, "");
if (!site || !URL.canParse(site)) {
  console.error("Which site? node tools/check-site.mjs https://address");
  process.exit(2);
}

let failed = 0;
async function check(what, run) {
  try {
    console.log(`ok      ${what}${(await run()) ?? ""}`);
  } catch (error) {
    failed++;
    console.log(`FAILED  ${what}: ${error.message}`);
  }
}

function need(isTrue, problem) {
  if (!isTrue) throw new Error(problem);
}

// Use the browser's ordering so a proxy silently recompressing Brotli as gzip fails this check.
const open = (path) => fetch(site + path, { headers: { "Accept-Encoding": "gzip, deflate, br" }, redirect: "manual", signal: AbortSignal.timeout(6 * WAIT_MS) });
const hash = (bytes) => createHash("sha256").update(bytes).digest("hex");

/** One person in a room. Resolves once the room has let them in. */
function join(room, name) {
  return new Promise((resolve, reject) => {
    const person = { inbox: [], socket: new WebSocket(`${site.replace(/^http/, "ws")}/api/room/${room}`, { headers: { Origin: new URL(site).origin } }) };
    const timer = setTimeout(() => reject(new Error("the room did not answer")), WAIT_MS);
    person.socket.onerror = () => reject(new Error("no connection to the room"));
    person.socket.onclose = (event) => reject(new Error(`the room closed the door (${event.code}${event.reason && ", " + event.reason})`));
    person.socket.onopen = () => person.socket.send(JSON.stringify({ t: "hello", name, avatar: "fox", grownUp: true }));
    person.socket.onmessage = (event) => {
      const message = JSON.parse(event.data);
      person.inbox.push(message);
      if (message.t !== "welcome") return;
      clearTimeout(timer);
      person.hasVoice = message.voice;
      resolve(person);
    };
  });
}

await check("Unity opens directly at the root", async () => {
  const page = await open("/");
  const html = await page.text();
  need(page.status === 200 && html.includes("createUnityInstance") && html.includes('id="canvas"'), "missing Unity player");
  need(html.includes('src="/profile.js"') && (await open("/profile.js")).ok, "missing profile migration");
  const paths = await (await open("/api/profile-paths")).json();
  need(paths.length === 2 && paths[0] !== paths[1] && paths.every(path => /^\/idbfs\/[a-f0-9]{32}$/.test(path)), "invalid profile directories");
  need((await open("/play/?quick")).headers.get("location") === "/?quick", "legacy link lost its action");
});
await check("a room link opens its room", async () => {
  need((await open("/r/KTM-482")).headers.get("location") === "/?room=KTM482", "it goes somewhere else");
});
await check("the room list answers", async () => {
  need(Array.isArray((await (await open("/api/rooms")).json()).rooms), "no list of rooms");
});
await check("pages carry the security headers", async () => {
  const { headers } = await open("/");
  need(headers.get("content-security-policy")?.includes("default-src 'self'"), "no content security policy");
  need(headers.get("permissions-policy")?.includes("microphone=(self)"), "no microphone rule");
});

await check("download below 20 MB", async () => " (" + checkBuild(build) + " bytes)");
await check("legal pages and local-only test harness", async () => {
  for (const path of ["/privacy", "/terms"]) need((await open(path)).status === 200, path);
  for (const path of ["/voice-test", "/voice-test.html", "/voice-test/"]) {
    if (path === "/voice-test.html" && new URL(site).hostname === "127.0.0.1") continue;
    need((await open(path)).status === 404, path + " must be unavailable");
  }
});
const files = readdirSync(build, { recursive: true, withFileTypes: true }).filter((entry) => entry.isFile());
for (const file of files) {
  const path = (file.parentPath + "/" + file.name).replaceAll("\\", "/").slice(build.replaceAll("\\", "/").length).replace(/^\//, "");
  await check(path, async () => {
    const started = Date.now();
    const answer = await open("/" + (path === "index.html" ? "" : path));
    need(answer.status === 200, "status " + answer.status);
    const bytes = Buffer.from(await answer.arrayBuffer());
    const original = readFileSync(build + path);
    const compressed = path.endsWith(".br");
    if (compressed) need(answer.headers.get("content-encoding")?.toLowerCase() === "br", "missing Brotli encoding");
    if (path.endsWith(".wasm.br")) need(answer.headers.get("content-type")?.startsWith("application/wasm"), "wrong Wasm type");
    if (/^Build\/[a-f0-9]{32,64}\./i.test(path)) need(answer.headers.get("cache-control")?.includes("immutable"), "missing immutable cache");
    // fetch has already decoded Content-Encoding.
    need(hash(bytes) === hash(compressed ? brotliDecompressSync(original) : original), "not the file that was built");
    return ` (${(original.length / 1e6).toFixed(2)} MB on disk in ${((Date.now() - started) / 1000).toFixed(1)} s)`;
  });
}

await check("two people meet and chat in a room", async () => {
  const room = crypto.randomUUID().slice(0, 6).toUpperCase();
  const people = [];
  try {
    for (const name of ["Check One", "Check Two"]) people.push(await join(room, name));
    people[0].socket.send(JSON.stringify({ t: "chat", text: "hello there" }));
    const end = Date.now() + WAIT_MS;
    const hasLine = () => people[1].inbox.some((message) => message.t === "chat" && message.text === "hello there");
    while (!hasLine() && Date.now() < end) await new Promise((resolve) => setTimeout(resolve, 50));
    need(hasLine(), "the chat line did not arrive");
    return people[0].hasVoice ? ", voice is on" : ", voice is OFF (no Realtime key)";
  } finally {
    for (const person of people) person.socket.close(1000);
  }
});

console.log(failed ? `${failed} checks failed` : "All good");
process.exitCode = failed ? 1 : 0;
