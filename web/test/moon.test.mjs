// Full Moon: the rules, and that nobody is ever sent what they may not know.
import { numbers, playGames } from "../tools/moon-games.mjs";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import { NONE, SKIP, botPick, botSay, canPick, deal, next, pick, rolesFor, say, start, viewOf, wantVote } from "../src/moon.ts";
import { Village } from "../src/village.ts";

const cases = JSON.parse(readFileSync(new URL("./moon-cases.json", import.meta.url), "utf8")).cases;
const people = (count) => Array.from({ length: count }, (_, i) => ({ id: "p" + i, name: "P" + i, avatar: "fox", bot: false }));

test("optional specialists are replaced with villagers for every table size", () => {
  for (const players of [5, 6, 7, 8]) for (const seer of [true, false]) for (const guard of [true, false]) {
    const roles = deal(players, numbers(players), { seer, guard });
    const wolves = players === 5 || !seer ? 1 : 2;
    assert.equal(roles.length, players);
    assert.equal(roles.filter(r => r === "wolf").length, wolves);
    assert.equal(roles.filter(r => r === "villager").length, players - wolves - Number(seer) - Number(guard));
    assert.equal(roles.includes("seer"), seer);
    assert.equal(roles.includes("guard"), guard);
  }
});

for (const { name, roles, steps } of cases) {
  test("rules: " + name, () => {
    const moon = start([...roles]);
    steps.forEach((step, index) => {
      const at = "step " + index;
      if (step.next) {
        const random = [...(step.random ?? [])];
        next(moon, () => random.shift() ?? assert.fail(at + ": no random pick expected"));
      } else assert.equal(pick(moon, step.seat, step.target), step.ok, at);
      if (!step.check) return;
      const seen = { phase: moon.phase, alive: moon.alive.map(Number).join(""), out: moon.out, winner: moon.winner };
      assert.deepEqual(seen, { phase: step.phase, alive: step.alive, out: step.out, winner: step.winner }, at);
    });
  });
}

test("roles for every number of players", () => {
  const count = (players, role) => rolesFor(players).filter((r) => r === role).length;
  assert.deepEqual([5, 6, 7, 8].map((n) => count(n, "wolf")), [1, 2, 2, 2]);
  for (const players of [5, 6, 7, 8]) {
    assert.deepEqual([rolesFor(players).length, count(players, "seer"), count(players, "guard")], [players, 1, 1]);
    assert.deepEqual(deal(players, numbers(players)).sort(), rolesFor(players).sort());
  }
});

test("nobody is shown a role, a choice or a finding they may not know", () => {
  let looks = 0;
  for (const players of [5, 6, 7, 8]) {
    playGames(players, 40, (moon) => {
      for (let you = NONE; you < players; you++) {
        const view = viewOf(moon, you, people(players));
        const role = moon.roles[you];
        view.players.forEach((shown, seat) => {
          const isPack = role === "wolf" && moon.roles[seat] === "wolf";
          const mayKnow = seat === you || !moon.alive[seat] || moon.phase === "over" || isPack;
          assert.equal(shown.role, mayKnow ? moon.roles[seat] : "", `${role} looks at a ${moon.roles[seat]} in ${moon.phase}`);
          const mayPick = seat === you || moon.phase === "verdict" || (moon.phase === "night" && isPack && moon.alive[you]);
          if (!mayPick) assert.equal(shown.pick, NONE);
          if (role !== "seer") assert.equal(shown.found, "");
          // At night "done" would tell who has a role.
          if (moon.phase === "night") assert.equal(shown.done, false);
        });
        assert.deepEqual(Object.keys(view).sort(), ["canHeal", "canPoison", "day", "fallen", "guarded", "lovers", "out", "partner", "phase", "players", "quiet", "victim", "winner", "you"]);
        if (role !== "guard") assert.equal(view.guarded, NONE);
        looks++;
      }
    });
  }
  assert.ok(looks > 10_000);
});

test("every legal deck can finish and both main teams have a chance", () => {
  const roles = ["seer", "guard", "witch", "hunter", "cupid"];
  let checked = 0;
  for (let players = 5; players <= 8; players++) {
    for (let mask = 0; mask < 32; mask++) {
      const deck = Object.fromEntries(roles.map((name, i) => [name, Boolean(mask & (1 << i))]));
      if (Object.values(deck).filter(Boolean).length > players - 3) continue;
      const wins = playGames(players, 200, undefined, deck, 98765 + mask * 100003);
      assert.equal(wins.village + wins.wolves + wins.lovers + wins.draw, 200);
      // Wide regression guard for a small deterministic sample. Use balance-moon for estimates.
      const share = wins.village / (wins.village + wins.wolves);
      assert.ok(share > 0.22 && share < 0.78, JSON.stringify({ players, deck, wins }));
      checked++;
    }
  }
  assert.equal(checked, 105);
});

test("bot games end, and both sides win some", () => {
  for (const players of [5, 6, 7, 8]) {
    const wins = playGames(players, 200, () => {});
    assert.ok(wins.village > 20 && wins.wolves > 20, `${players} players: ${JSON.stringify(wins)}`);
  }
});

test("talk buttons: only the living, by day, and about somebody else", () => {
  const moon = start(["wolf", "seer", "guard", "villager", "villager"]);
  next(moon, () => 0);
  assert.equal(say(moon, 1, "suspect", 0), false, "night");
  pick(moon, 0, 3);
  next(moon, () => 0);
  next(moon, () => 0);
  assert.equal(say(moon, 3, "suspect", 0), false, "out");
  assert.equal(say(moon, 1, "wolf", 0), true);
  assert.equal(say(moon, 1, "suspect", 1), false, "yourself");
  assert.equal(say(moon, 1, "suspect", 9), false, "nobody there");
  assert.equal(say(moon, 1, "skip", NONE), true);
  assert.equal(say(moon, 1, "hello", NONE), false);
  assert.equal(wantVote(moon, 1), true);
  assert.equal(wantVote(moon, 1), false, "once");
  assert.equal(canPick(moon, 1, SKIP), false, "not a vote yet");
});

const crowd = (count) => people(count).map(({ id, name, avatar }) => ({ id, secret: "s", name, avatar }));

test("no bot has the animal of a player or of another bot", () => {
  const animals = ["frog", "turtle", "duck", "bear", "koala", "penguin", "tiger", "fox", "cat", "dog", "owl", "rabbit", "panda"];
  for (let count = 1; count <= 7; count++) {
    for (let first = 0; first < animals.length; first++) {
      const players = crowd(count).map((player, i) => ({ ...player, avatar: animals[(first + i) % animals.length] }));
      const seats = Village.begin(players, 6, 90, 1, 0).data.seats;
      assert.equal(new Set(seats.map((seat) => seat.avatar)).size, seats.length, seats.map((seat) => seat.avatar).join());
      assert.equal(new Set(seats.map((seat) => seat.id)).size, seats.length);
    }
  }
});

test("each additional specialist requires another seat, with no silent substitutions", () => {
  for (let count = 2; count <= 5; count++) {
    const deck = { seer: true, guard: true, witch: count >= 3, hunter: count >= 4, cupid: count >= 5 };
    const min = 3 + count;
    assert.equal(Village.begin(crowd(min - 1), 0, 90, 1, 0, deck), null);
    const village = Village.begin(crowd(min), 0, 90, 1, 0, deck);
    assert.deepEqual(village.data.moon.roles.sort(), rolesFor(min, deck).sort());
  }
});

test("a village: seats, timers and early ends", () => {
  assert.equal(Village.begin(crowd(2), 2, 90, 1, 0), null, "4 players are not a village");
  assert.equal(Village.begin([], 6, 90, 1, 0), null, "nor are bots alone");
  assert.equal(Village.begin(crowd(2), 3, 90, 1, 0).data.seats.length, 5);
  assert.equal(Village.begin(crowd(1), 9, 90, 1, 0).data.seats.length, 7, "at most 6 bots");
  assert.equal(Village.begin(crowd(5), 9, 90, 1, 0).data.seats.length, 8);
  assert.equal(Village.begin(crowd(7), 2, 90, 1, 0).data.seats.length, 8);

  const village = Village.begin(crowd(5), 0, 60, 1, 0);
  const { data } = village;
  assert.equal(data.endsAt, 8000);
  village.tick(8000);
  assert.deepEqual([data.moon.phase, data.endsAt], ["night", 38_000]);
  data.moon.roles.forEach((role, seat) => {
    const target = data.moon.roles.findIndex((_, other) => canPick(data.moon, seat, other));
    if (role !== "villager") assert.ok(village.pick("p" + seat, target, 9000));
  });
  assert.equal(data.endsAt, 38_000, "the night never ends early");
  village.tick(38_000);
  village.tick(data.endsAt);
  if (village.isOver) return;
  assert.equal(data.moon.phase, "talk");
  assert.equal(data.endsAt, 38_000 + 8000 + 60_000, "the host's talk time");
  const living = data.moon.alive.flatMap((alive, seat) => (alive ? ["p" + seat] : []));
  for (const id of living) assert.ok(village.ready(id, 50_000));
  assert.equal(data.endsAt, 51_500, "everyone wants to vote");
  village.tick(51_500);
  for (const id of living) assert.ok(village.pick(id, SKIP, 52_000));
  village.tick(53_500);
  assert.equal(data.moon.phase, "verdict");
});

test("a bot plays for somebody who left, until they are back", () => {
  const village = Village.begin(crowd(5), 0, 90, 1, 0);
  village.setAway("p0", true, 0);
  village.data.moon.phase = "vote";
  village.data.endsAt = 30_000;
  village.data.botsAt = 5000;
  village.tick(5000);
  assert.notEqual(village.data.moon.picks[0], NONE);
  assert.equal(village.data.moon.picks[1], NONE);
  village.setAway("p0", false, 0);
  assert.equal(village.viewFor("p1", 0).players[0].bot, false);
  for (let i = 0; i < 5; i++) village.setAway("p" + i, true, 0);
  assert.equal(village.isEmpty, true);
});

test("when the last player everybody waits for leaves, the vote ends", () => {
  const village = Village.begin(crowd(5), 0, 90, 1, 0);
  village.data.moon.phase = "vote";
  village.data.endsAt = 30_000;
  for (let i = 1; i < 5; i++) village.pick("p" + i, SKIP, 1000);
  assert.equal(village.data.endsAt, 30_000);
  village.setAway("p0", true, 2000);
  assert.notEqual(village.data.moon.picks[0], NONE);
  assert.equal(village.data.endsAt, 3500);
});

test("what a bot says for somebody who just left is not lost", () => {
  const village = Village.begin(crowd(5), 0, 90, 1, 0);
  const { moon } = village.data;
  moon.roles = ["seer", "wolf", "guard", "villager", "villager"];
  moon.checked = [1];
  moon.phase = "talk";
  assert.deepEqual(village.setAway("p0", true, 0), [{ seat: 0, line: "wolf", about: 1 }]);
  assert.equal(village.viewFor("p1", 0).players[0].away, true);
});

test("who hears whom, by night and by day", () => {
  const village = Village.begin(crowd(8), 0, 90, 1, 0);
  const { moon } = village.data;
  moon.roles = ["wolf", "wolf", "seer", "guard", "villager", "villager", "villager", "villager"];
  moon.alive[7] = false;
  const heardBy = (speaker) => [0, 1, 2, 3, 4, 5, 6, 7, 8].filter((i) => village.canHear("p" + speaker, "p" + i)).join("");
  moon.phase = "night";
  assert.equal(heardBy(0), "01", "wolves hear each other");
  assert.equal(heardBy(4), "4", "the village sleeps");
  assert.equal(heardBy(7), "78", "ghosts and people who watch have their own talk");
  assert.equal(heardBy(8), "78");
  moon.phase = "talk";
  assert.equal(heardBy(4), "012345678");
  assert.equal(heardBy(7), "78", "the living never hear ghosts");
  assert.deepEqual([0, 4, 7, 8].map((i) => village.groupOf("p" + i)), ["all", "all", "ghosts", "ghosts"]);
  moon.alive[1] = false;
  moon.phase = "night";
  assert.equal(heardBy(0), "0", "a wolf who is out is a ghost");
  assert.deepEqual([0, 1, 4].map((i) => village.groupOf("p" + i)), ["wolves", "ghosts", "none"]);
  moon.phase = "over";
  assert.equal(heardBy(7), "012345678");
});
