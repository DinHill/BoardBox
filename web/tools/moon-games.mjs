import assert from "node:assert/strict";
import { NONE, botPick, botSay, deal, next, pick, say, start } from "../src/moon.ts";

/** The same numbers every run. */
export function numbers(seed) {
  let state = seed + 1;
  return (count) => {
    state = Math.imul(state ^ (state >>> 15), 0x2c1b3c6d) + 0x9e3779b9;
    return ((state ^ (state >>> 13)) >>> 0) % count;
  };
}

/** Plays bot games and calls `look` after every change. */
export function playGames(players, games, look = () => {}, deck, seed = 0) {
  const wins = { village: 0, wolves: 0, lovers: 0, draw: 0, days: 0 };
  for (let game = 0; game < games; game++) {
    const random = numbers(seed + game * 31 + players);
    const moon = start(deal(players, random, deck));
    for (let step = 0; moon.phase !== "over"; step++) {
      assert.ok(step < 400, "the game ends");
      if (["match", "night", "potions", "shot", "talk", "vote"].includes(moon.phase)) {
        for (let seat = 0; seat < players; seat++) {
          if (!moon.alive[seat] && moon.phase !== "shot") continue;
          if (moon.phase === "talk") {
            const said = botSay(moon, seat, random);
            if (said) assert.ok(say(moon, said.seat, said.line, said.about));
            look(moon);
            continue;
          }
          const target = botPick(moon, seat, random);
          if (target !== NONE) assert.ok(pick(moon, seat, target), "a bot only does what is allowed");
          look(moon);
        }
      }
      next(moon, random);
      look(moon);
    }
    wins[moon.winner]++;
    wins.days += moon.day;
  }
  return wins;
}
