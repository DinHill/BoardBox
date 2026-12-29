// Full Moon through the real room server: what arrives in each browser, with the timers 20 times faster.
import assert from "node:assert/strict";
import { after, before, describe, test } from "node:test";
import { startServer } from "../tools/server.mjs";
import { SKIP } from "../src/moon.ts";

let server;
before(async () => (server = await startServer({ forceLocal: true, persist: false, vars: { MOON_SPEED: "20" } })));
after(() => server.close());

class Player {
  static async join(room, name, extra = {}) {
    const player = new Player();
    player.inbox = [];
    player.socket = new WebSocket(`${server.url.replace("http", "ws")}/api/room/${room}`);
    player.socket.onmessage = (event) => player.inbox.push(JSON.parse(event.data));
    await new Promise((resolve) => (player.socket.onopen = resolve));
    player.send({ t: "hello", name, avatar: "fox", grownUp: true, ...extra });
    Object.assign(player, { room, name }, await player.until((message) => message.t === "welcome"));
    return player;
  }

  send(message) {
    this.socket.send(JSON.stringify(message));
  }

  /** The first message that fits, already here or still coming. */
  async until(fits, limitMs = 8000) {
    for (const end = Date.now() + limitMs; Date.now() < end; await new Promise((resolve) => setTimeout(resolve, 10))) {
      const found = this.inbox.find(fits);
      if (found) return found;
    }
    throw new Error("The message did not come");
  }

  phase(phase, day = 1) {
    return this.until((message) => message.t === "moon" && message.moon.phase === phase && message.moon.day === day).then((message) => message.moon);
  }

  get moon() {
    return this.inbox.findLast((message) => message.t === "moon")?.moon;
  }

  lines() {
    return this.inbox.filter((message) => message.t === "chat").map((message) => message.text + (message.group && ":" + message.group));
  }

  get role() {
    return this.moon.players[this.moon.you].role;
  }
}

const pause = (ms) => new Promise((resolve) => setTimeout(resolve, ms));
const table = async (room, count) => {
  const players = [];
  for (let i = 0; i < count; i++) players.push(await Player.join(room, "P" + i));
  for (const player of players.slice(1)) {
    player.send({ t: "ready", on: true });
    await players[0].until((message) => message.t === "person" && message.person.id === player.id && message.person.ready);
  }
  return players;
};

describe("Full Moon in a room", { concurrency: true }, () => {
  test("only the host starts it, and only with 5 players", async () => {
    const players = await table("MOON01", 2);
    players[1].send({ t: "moon-start", bots: 3, talk: 90 });
    players[0].send({ t: "moon-start", bots: 2, talk: 90 });
    await players[0].until((message) => message.t === "notice" && message.code === "moon-people");
    await pause(100);
    assert.ok(players.every((player) => !player.moon));
  });

  test("only the host chooses the deck and each player sees a private deal", async () => {
    const players = await table("MOON09", 5);
    const setup = { game: 5, options: [1, 0, 1], seats: players.map(p => p.id) };
    players[0].send({ t: "setup", setup });
    await players[1].until(m => m.t === "setup" && m.setup.options[1] === 0);
    players[1].send({ t: "setup", setup: { ...setup, options: [1, 1, 0] } });
    players[0].send({ t: "moon-start", bots: 0, talk: 90 });
    const views = await Promise.all(players.map(p => p.phase("roles")));
    assert.deepEqual(views.map(v => v.players[v.you].role).sort(), ["guard", "villager", "villager", "villager", "wolf"]);
    for (const view of views) assert.equal(view.players.filter(p => p.role).length, 1);
  });

  test("the expanded deck needs eight seats and private actions stay private", async () => {
    const players = await table("MOON10", 8);
    const setup = { game: 5, options: [1, 1, 1, 1, 1, 1], seats: players.map(p => p.id) };
    players[0].send({ t: "setup", setup });
    players[0].send({ t: "moon-start", bots: 0, talk: 60 });
    await Promise.all(players.map(p => p.phase("match")));
    const cupid = players.find(p => p.role === "cupid");
    const witch = players.find(p => p.role === "witch");
    const hunter = players.find(p => p.role === "hunter");
    const wolf = players.find(p => p.role === "wolf");
    const target = players.find(p => p.role === "villager");
    cupid.send({ t: "moon-pick", target: cupid.moon.you });
    cupid.send({ t: "moon-pick", target: hunter.moon.you });
    const nights = await Promise.all(players.map(p => p.phase("night")));
    for (const [i, p] of players.entries()) {
      assert.equal(nights[i].partner, p === cupid ? hunter.moon.you : p === hunter ? cupid.moon.you : -1);
      if (p !== cupid) assert.deepEqual(nights[i].lovers, []);
    }
    wolf.send({ t: "moon-pick", target: target.moon.you });
    const potions = await Promise.all(players.map(p => p.phase("potions")));
    for (const [i, p] of players.entries()) {
      assert.equal(potions[i].victim, p === witch ? target.moon.you : -1);
      assert.equal(potions[i].canPoison, p === witch);
    }
    witch.send({ t: "moon-pick", target: -3 });
    witch.send({ t: "moon-pick", target: cupid.moon.you });
    const shot = await hunter.phase("shot");
    assert.equal(shot.players[shot.you].alive, false);
    hunter.send({ t: "moon-pick", target: wolf.moon.you });
    const morning = await hunter.phase("morning");
    assert.deepEqual(morning.fallen, [cupid.moon.you, hunter.moon.you, wolf.moon.you]);
    assert.ok(morning.players[target.moon.you].alive);
  });

  test("two friends can play it with three bots, to the end", async () => {
    const players = await table("MOON06", 2);
    players[0].send({ t: "moon-start", bots: 3, talk: 60 });
    await Promise.all(players.map((player) => player.phase("roles")));
    assert.deepEqual(players[0].moon.players.map((player) => player.bot), [false, false, true, true, true]);
    assert.equal(new Set(players[0].moon.players.map((player) => player.name)).size, 5);
    await players[1].until((message) => message.t === "moon" && message.moon.phase === "over", 150_000);
  });

  test("night chat stays with the wolves, and secrets stay on the server", async () => {
    const players = await table("MOON02", 8);
    const watcher = await Player.join("MOON02", "Watcher");
    // Both protectors enable an immediate attack so we can check private targeting.
    players[0].send({ t: "setup", setup: { game: 5, options: [1, 1, 1, 1], seats: players.map(p => p.id) } });
    players[0].send({ t: "moon-start", bots: 2, talk: 90 });
    await Promise.all([...players, watcher].map((player) => player.phase("night")));
    const wolves = players.filter((player) => player.role === "wolf");
    const others = players.filter((player) => player.role !== "wolf");
    assert.equal(wolves.length, 2);
    assert.equal(watcher.moon.you, -1);

    wolves[0].send({ t: "chat", text: "let us eat" });
    others[0].send({ t: "chat", text: "anyone awake" });
    watcher.send({ t: "chat", text: "I can see them" });
    await wolves[1].until((message) => message.t === "chat");
    await others[0].until((message) => message.t === "notice" && message.code === "night");
    const victim = wolves[0].moon.players.findIndex((player) => player.role === "");
    const before = others.map((player) => player.inbox.length);
    wolves[0].send({ t: "moon-pick", target: victim });
    await wolves[1].until((message) => message.t === "moon" && message.moon.players[wolves[0].moon.you].pick === victim);
    await pause(60);
    assert.deepEqual(others.map((player) => player.inbox.length), before, "nothing at all arrives when a wolf chooses");
    assert.deepEqual(wolves[1].lines(), ["let us eat:wolves"]);
    assert.deepEqual(watcher.lines(), ["I can see them:ghosts"]);
    assert.ok(others.every((player) => player.lines().length === 0));

    await Promise.all(players.map((player) => player.phase("morning")));
    // Every message so far, for everyone: another player's role only when the rules show it.
    for (const player of [...players, watcher]) {
      for (const { moon } of player.inbox.filter((message) => message.t === "moon")) {
        moon.players.forEach((shown, seat) => {
          const isPack = player.moon.you >= 0 && player.role === "wolf" && shown.role === "wolf";
          if (shown.role && seat !== moon.you && !isPack) assert.equal(shown.alive, false);
        });
      }
    }
  });

  test("a line for the wolves that comes too late is not read out to the village", async () => {
    const players = await table("MOON04", 6);
    players[0].send({ t: "moon-start", bots: 0, talk: 120 });
    await Promise.all(players.map((player) => player.phase("talk")));
    const wolf = players.find((player) => player.role === "wolf" && player.moon.players[player.moon.you].alive);
    wolf.send({ t: "chat", text: "let us eat Mai", group: "wolves" });
    await wolf.until((message) => message.t === "notice" && message.code === "late");
    wolf.send({ t: "chat", text: "good morning", group: "" });
    await Promise.all(players.map((player) => player.until((message) => message.t === "chat")));
    for (const player of players) assert.deepEqual(player.lines(), ["good morning"]);
  });

  test("whoever missed the end of a game is told that it is over", async () => {
    const players = await table("MOON05", 5);
    players[0].send({ t: "moon-start", bots: 0, talk: 60 });
    await players[0].phase("roles");
    const watcher = await Player.join("MOON05", "Watcher");
    await watcher.until((message) => message.t === "moon");
    assert.equal(watcher.moon.you, -1);
    assert.equal(watcher.moon.game, players[0].moon.game);
    for (const player of players) player.socket.close(4000);
    await watcher.until((message) => message.t === "moon-off");
    const back = await Player.join("MOON05", "P1", { id: players[1].id, secret: players[1].secret });
    await back.until((message) => message.t === "moon-off");
    assert.equal(back.moon, undefined);
  });

  test("somebody who was gone for long gets the seat back, and the game reaches its end", async () => {
    const players = await table("MOON03", 5);
    players[0].send({ t: "moon-start", bots: 1, talk: 60 });
    await players[1].phase("roles");
    const { id, secret, moon } = players[1];
    const role = players[1].role;
    // Leaving on purpose skips the wait for a short drop.
    players[1].socket.close(4000);
    await players[2].until((message) => message.t === "moon" && message.moon.players[moon.you].bot);
    const back = await Player.join("MOON03", "P1", { id, secret });
    assert.equal(back.id, id);
    await back.until((message) => message.t === "moon");
    assert.equal(back.role, role);
    const thief = await Player.join("MOON03", "Thief", { id, secret: "guess" });
    assert.notEqual(thief.id, id);

    // Coordinate the five test clients so random deals and split votes cannot stall the rematch.
    const all = [players[0], back, ...players.slice(2)];
    await Promise.all(all.map(player => player.until(message => message.t === "moon")));
    const wolves = all.filter(player => player.role === "wolf").map(player => player.moon.you);
    // Six seats have two wolves. If only one is human, the sole bot is the other.
    if (wolves.length === 1) wolves.push(back.moon.players.findIndex(seat => seat.bot));
    assert.equal(wolves.length, 2);
    assert.ok(wolves.every(seat => seat >= 0));
    const over = () => all[0].inbox.some((message) => message.t === "moon" && message.moon.phase === "over");
    for (const end = Date.now() + 25_000; !over() && Date.now() < end; await pause(40)) {
      for (const player of all) {
        const { phase, you, players: seats } = player.moon;
        if (!seats[you].alive) continue;
        if (phase === "talk" && !seats[you].done) player.send({ t: "moon-ready" });
        const target = wolves.find(index => seats[index].alive);
        const prey = seats.findIndex((seat) => seat.alive && !seat.role);
        if (phase === "night" && player.role === "wolf" && seats[you].pick < 0) player.send({ t: "moon-pick", target: prey });
        if (phase === "vote" && !seats[you].done) player.send({ t: "moon-pick", target: target === you ? SKIP : target });
      }
    }
    assert.ok(over(), "last phase " + all[0].moon.phase + " on day " + all[0].moon.day);
    assert.ok(all[0].moon.players.every((player) => player.role), "all roles are open at the end");
    // The room is free again: the host can start the next one.
    all[0].inbox.length = 0;
    all[0].send({ t: "moon-start", bots: 0, talk: 60 });
    await all[0].phase("roles");
  });
});
