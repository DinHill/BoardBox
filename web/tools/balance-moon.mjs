import { playGames } from "./moon-games.mjs";

const games = Number(process.argv[2] ?? 10000);
if (!Number.isSafeInteger(games) || games < 1) throw new Error("Expected a positive game count");
for (let n = 5; n <= 8; n++) {
  const wins = playGames(n, games);
  console.log(n, wins, (100 * wins.village / games).toFixed(2) + "% village");
}
