import { copyGame } from "./copy-game.mjs";
import { startServer } from "./server.mjs";

const hasGame = copyGame();
const server = await startServer({ port: 8787, voiceTest: true });
console.log(`Board Box is running at ${server.url}`);
console.log(hasGame ? `The game: ${server.url}/play/` : "The game: not built yet (Unity: Tools > BaseGame > Build Web).");
console.log(`Voice test: ${server.url}/voice-test.html`);
console.log(server.usesCloudflare ? "Voice goes through Cloudflare (.dev.vars)." : "Voice stays on this PC (no .dev.vars).");
console.log("Press Ctrl+C to stop.");

process.on("SIGINT", async () => {
  await server.close();
  process.exit(0);
});
