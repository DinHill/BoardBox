// Puts the newest web build of the game (Tools > BaseGame > Build Web) in the internal asset folder served at /.
import { createHash } from "node:crypto";
import { cpSync, existsSync, readFileSync, renameSync, rmSync, writeFileSync } from "node:fs";
import { fileURLToPath } from "node:url";
import { checkBuild } from "./build-budget.mjs";

const build = fileURLToPath(new URL("../../Builds/Web", import.meta.url));
const place = fileURLToPath(new URL("../public/play", import.meta.url));

/** Returns false when the game was never built. */
export function copyGame(from = build) {
  if (!existsSync(from + "/index.html")) return false;
  rmSync(place, { recursive: true, force: true });
  cpSync(from, place, { recursive: true });
  // Some Unity builds keep a stable loader name even with hashed data files.
  const index = place + "/index.html";
  const html = readFileSync(index, "utf8");
  const loader = html.match(/"Build\/([\w-]+\.loader\.js)"/)?.[1];
  if (loader && !/^[a-f0-9]{32,64}\./i.test(loader)) {
    const path = place + "/Build/" + loader;
    const hashed = createHash("sha256").update(readFileSync(path)).digest("hex") + ".loader.js";
    renameSync(path, place + "/Build/" + hashed);
    writeFileSync(index, html.replaceAll("Build/" + loader, "Build/" + hashed));
  }
  console.log("First load before HTTP compression of loader and page:", checkBuild(place), "bytes");
  return true;
}

if (process.argv[1] === fileURLToPath(import.meta.url) && !copyGame()) {
  console.error("No web build yet. In Unity: Tools > BaseGame > Build Web.");
  process.exit(1);
}
