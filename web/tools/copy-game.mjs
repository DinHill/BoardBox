// Puts the newest web build of the game (Tools > BaseGame > Build Web) on the website, under /play/.
import { cpSync, existsSync, rmSync } from "node:fs";
import { fileURLToPath } from "node:url";

const build = fileURLToPath(new URL("../../Builds/Web", import.meta.url));
const place = fileURLToPath(new URL("../public/play", import.meta.url));

/** Returns false when the game was never built. */
export function copyGame(from = build) {
  if (!existsSync(from + "/index.html")) return false;
  rmSync(place, { recursive: true, force: true });
  cpSync(from, place, { recursive: true });
  return true;
}

if (process.argv[1] === fileURLToPath(import.meta.url) && !copyGame()) {
  console.error("No web build yet. In Unity: Tools > BaseGame > Build Web.");
  process.exit(1);
}
