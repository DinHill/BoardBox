import { minimumPlayers } from "../src/moon.ts";
import { playGames } from "./moon-games.mjs";

const games = Number(process.argv[2] ?? 10000);
const seed = Number(process.argv[3] ?? 0);
if (!Number.isSafeInteger(games) || games < 1 || !Number.isSafeInteger(seed)) throw new Error("Expected positive game count and integer seed");
const roles = ["seer", "guard", "witch", "hunter", "cupid"];
console.log("players,deck,games,village,wolves,lovers,draw,days");
for (let n = 5; n <= 8; n++) {
  for (let mask = 0; mask < 32; mask++) {
    const deck = Object.fromEntries(roles.map((role, i) => [role, Boolean(mask & (1 << i))]));
    if (n < minimumPlayers(deck)) continue;
    const name = roles.filter(role => deck[role]).join("+") || "plain";
    const wins = playGames(n, games, undefined, deck, seed + mask * 1000003);
    console.log([n, name, games, wins.village, wins.wolves, wins.lovers, wins.draw, wins.days].join(","));
  }
}
