// The games that the players' devices run in step, through the real room server: one order of moves for everybody.
import assert from "node:assert/strict";
import { after, before, describe, test } from "node:test";
import { startServer } from "../tools/server.mjs";

let server;
before(async () => (server = await startServer({ forceLocal: true, persist: false })));
after(() => server.close());

const pause = (ms) => new Promise((resolve) => setTimeout(resolve, ms));

class Player {
  static async join(room, name, extra = {}) {
    const player = new Player();
    player.inbox = [];
    player.socket = new WebSocket(`${server.url.replace("http", "ws")}/api/room/${room}`);
    player.socket.onmessage = (event) => player.inbox.push(JSON.parse(event.data));
    await new Promise((resolve) => (player.socket.onopen = resolve));
    player.send({ t: "hello", name, avatar: "fox", grownUp: true, ...extra });
    Object.assign(player, await player.until("welcome"));
    return player;
  }

  send(message) {
    this.socket.send(JSON.stringify(message));
  }

  async until(type, fits = () => true, limitMs = 5000) {
    for (const end = Date.now() + limitMs; Date.now() < end; await pause(5)) {
      const found = this.inbox.find((message) => message.t === type && fits(message));
      if (found) return found;
    }
    throw new Error("No " + type + " came");
  }

  count(type) {
    return this.inbox.filter((message) => message.t === type).length;
  }

  play(at, move, own = false) {
    this.send({ t: "table-play", id: this.table, at, own, move });
  }

  /** The moves as this player has them. */
  get moves() {
    const start = this.inbox.findLast((message) => message.t === "table").table;
    return this.inbox.filter((message) => message.t === "table-play" && message.at >= start.moves.length).reduce((all, m) => [...all, m.move], start.moves);
  }
}

/** The friends say they are ready, and the host has heard it. */
async function readyUp(host, ...friends) {
  for (const friend of friends) friend.send({ t: "ready", on: true });
  for (const friend of friends) await host.until("person", (message) => message.person.id === friend.id && message.person.ready);
}

const setupFor = (...seats) => ({ game: 3, options: [1, 1, 1, 1], seats });
const BOT = "bot:frog:0";

/** A room with this many people who have just started a game, and a bot in the last seat. */
async function started(room, count) {
  const players = [];
  for (let i = 0; i < count; i++) players.push(await Player.join(room, "P" + i));
  await readyUp(...players);
  players[0].send({ t: "table-start", build: "b1", setup: setupFor(...players.map((player) => player.id), BOT) });
  for (const player of players) player.table = (await player.until("table")).table.id;
  return players;
}

describe("A game that everybody's device plays", { concurrency: true }, () => {
  for (const game of [0, 4]) test("only seats receive the deal and moves for game " + game, async () => {
    const code = "DEALS" + game;
    const host = await Player.join(code, "Host");
    const friend = await Player.join(code, "Friend");
    const watcher = await Player.join(code, "Watching");
    await readyUp(host, friend);
    host.send({ t: "table-start", build: "b1", setup: { ...setupFor(host.id, friend.id, BOT), game } });
    const { table } = await host.until("table");
    await watcher.until("notice", m => m.code === "private-deal");
    watcher.table = host.table = table.id;
    watcher.play(0, "1 2 3");
    host.play(0, "1 0 1", true);
    await friend.until("table-play");
    const late = await Player.join(code, "Late", { id: friend.id, secret: "wrong" });
    await late.until("notice", m => m.code === "private-deal");
    const back = await Player.join(code, "Back", { id: friend.id, secret: friend.secret });
    const restored = (await back.until("table")).table;
    assert.deepEqual(restored.moves, ["1 0 1"]);
    assert.equal(restored.seed, table.seed);
    for (const guest of [watcher, late]) {
      assert.equal(guest.count("table"), 0);
      assert.equal(guest.count("table-play"), 0);
    }
  });

  test("the host's picks reach everyone, also people who come later", async () => {
    const host = await Player.join("TABLE1", "Host");
    const friend = await Player.join("TABLE1", "Friend");
    const setup = setupFor(host.id, "", friend.id, BOT);
    friend.send({ t: "setup", setup: setupFor(friend.id) });
    host.send({ t: "setup", setup: { ...setup, seats: ["<b>"] } });
    host.send({ t: "setup", setup });
    assert.deepEqual((await friend.until("setup")).setup, setup);
    const late = await Player.join("TABLE1", "Late");
    assert.deepEqual((await late.until("setup")).setup, setup);
    assert.equal(host.count("setup"), 0, "nobody but the host picks");
  });

  test("only the host starts, and everyone gets the same game", async () => {
    const host = await Player.join("TABLE2", "Host");
    const friend = await Player.join("TABLE2", "Friend");
    await readyUp(host, friend);
    friend.send({ t: "table-start", build: "b1", setup: setupFor(friend.id, host.id) });
    host.send({ t: "table-start", build: "b1", setup: setupFor(host.id) });
    await pause(100);
    assert.equal(host.count("table"), 0, "one player is not a game");
    // Somebody who just left is not seated.
    host.send({ t: "table-start", build: "b1", setup: setupFor(friend.id, "gone", BOT, host.id) });
    const { table } = await host.until("table");
    assert.deepEqual((await friend.until("table")).table.seed, table.seed);
    assert.deepEqual(table.seats.map((seat) => seat.id), [friend.id, BOT, host.id]);
    assert.ok(table.seats.every((seat) => !("secret" in seat)));
    assert.equal(table.driver, host.id);
    assert.match(table.seed, /^\d+$/);
  });

  test("the server gives the moves one order and refuses what is not allowed", async () => {
    const [host, friend] = await started("TABLE3", 2);
    friend.play(0, "0 0 5", true);
    host.play(0, "0 1 6");
    host.play(0, "0 2");
    host.play(0, "0 2 1; drop");
    await pause(100);
    assert.deepEqual(host.moves, [], "not your seat, a friend who is here, and two broken ones");

    // A bot's move from two devices at once counts once.
    host.play(0, "0 2 7");
    friend.play(0, "0 2 7");
    await friend.until("table-play");
    await pause(50);
    assert.equal(friend.moves.length, 1);
    // A player's own move counts even when another came first.
    friend.play(0, "1 1 9", true);
    await host.until("table-play", (message) => message.at === 1);
    host.play(2, "2 -1 0");
    await Promise.all([host, friend].map((player) => player.until("table-play", (message) => message.at === 2)));
    assert.deepEqual(host.moves, ["0 2 7", "1 1 9", "2 -1 0"]);
    assert.deepEqual(friend.moves, host.moves);
  });

  test("whoever comes back has every move, and the seat again", async () => {
    const [host, friend] = await started("TABLE4", 2);
    for (let i = 0; i < 120; i++) {
      host.play(i, i + " 2 " + i);
      await host.until("table-play", (message) => message.at === i);
      // The server allows 30 messages a second.
      if (i % 20 === 19) await pause(1000);
    }
    friend.socket.close(4000);
    const left = await host.until("table-seat");
    assert.deepEqual([left.seat, left.away], [1, true]);
    // Now a bot plays for them.
    host.play(120, "120 1 3");
    const back = await Player.join("TABLE4", "Friend", { id: friend.id, secret: friend.secret });
    assert.equal(back.id, friend.id);
    const { table } = await back.until("table");
    assert.equal(table.moves.length, 121);
    assert.deepEqual([table.moves[0], table.moves[99], table.moves[120]], ["0 2 0", "99 2 99", "120 1 3"]);
    assert.equal(table.seats[1].away, false);
    await host.until("table-seat", (message) => !message.away);
    const watcher = await Player.join("TABLE4", "Watcher");
    assert.equal((await watcher.until("table")).table.moves.length, 121);
    watcher.table = table.id;
    watcher.play(121, "1 0 1", true);
    await pause(100);
    assert.equal(host.moves.length, 121, "somebody who watches has no seat");
  });

  test("another device looks after the bots while the host's page is in the background", async () => {
    const [host, friend] = await started("TABLE5", 2);
    host.send({ t: "awake", on: false });
    assert.equal((await friend.until("table-driver")).driver, friend.id);
    host.send({ t: "awake", on: true });
    await friend.until("table-driver", (message) => message.driver === host.id);
    // Wait for the new handoff, without matching the earlier background event.
    friend.inbox.length = 0;
    host.socket.close(4000);
    assert.equal((await friend.until("table-driver")).driver, friend.id);
  });

  test("a game ends when it is over, when the host stops it, and when every player has left", async () => {
    const [host, friend] = await started("TABLE6", 2);
    const watcher = await Player.join("TABLE6", "Watcher");
    host.play(0, "0 2 7");
    await host.until("table-play");
    // The server doesn't broadcast a normal finish. A subsequent ready change on
    // the same socket confirms it processed the report before a new player joins.
    const reportEnd = async (at, ready) => {
      friend.send({ t: "table-over", id: friend.table, at });
      friend.send({ t: "ready", on: ready });
      await watcher.until("person", m => m.person.id === friend.id && m.person.ready === ready);
    };
    await reportEnd(0, false);
    assert.equal((await (await Player.join("TABLE6", "Late")).until("table")).table.moves.length, 1, "one move behind is not the end");
    await reportEnd(1, true);
    assert.equal((await (await Player.join("TABLE6", "Later")).until("table-off")).stopped, false);

    const start = () => host.send({ t: "table-start", build: "b1", setup: setupFor(host.id, friend.id) });
    start();
    const second = await friend.until("table", (message) => message.table.id !== friend.table);
    friend.send({ t: "table-stop" });
    host.send({ t: "table-stop" });
    assert.equal((await friend.until("table-off", (message) => message.stopped)).stopped, true);
    await watcher.until("table-off", m => m.stopped);
    // Only count events from the final game, after the watcher saw the host stop.
    watcher.inbox.length = 0;
    start();
    const third = await watcher.until("table");
    assert.notEqual(third.table.id, second.table.id);
    host.socket.close(4000);
    friend.socket.close(4000);
    assert.equal((await watcher.until("table-off")).stopped, false);
    assert.equal(watcher.count("table-off"), 1);
  });
});
