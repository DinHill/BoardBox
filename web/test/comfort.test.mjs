// Nobody can get a room stuck: people who do nothing, a host who is not there, and friends who are not ready.
import assert from "node:assert/strict";
import { after, before, describe, test } from "node:test";
import { startServer } from "../tools/server.mjs";

const ASK_MS = 400;
let server;
before(async () => (server = await startServer({ forceLocal: true, persist: false, vars: { ASK_HOST_MS: String(ASK_MS), MOON_SPEED: "40" } })));
after(() => server.close());

const pause = (ms) => new Promise((resolve) => setTimeout(resolve, ms));
const BOT = "bot:frog:0";
const setupFor = (...seats) => ({ game: 3, options: [1, 1, 1, 1], seats });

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

  async until(type, fits = () => true, limitMs = 6000) {
    for (const end = Date.now() + limitMs; Date.now() < end; await pause(5)) {
      const found = this.inbox.find((message) => message.t === type && fits(message));
      if (found) return found;
    }
    throw new Error("No " + type + " came");
  }

  /** Another person as this player sees them now. */
  person(id) {
    return this.inbox.findLast((message) => message.t === "person" && message.person.id === id)?.person ?? this.people.find((person) => person.id === id);
  }

  async sees(id, fits) {
    for (const end = Date.now() + 6000; Date.now() < end; await pause(5)) if (fits(this.person(id))) return;
    throw new Error("Never seen");
  }

  has(type, fits = () => true) {
    return this.inbox.some((message) => message.t === type && fits(message));
  }

  ready(on = true) {
    this.send({ t: "ready", on });
  }

  late(at, seconds = 20) {
    this.send({ t: "table-play", id: this.table, at, own: false, move: `${at} ${this.seat} 1`, late: seconds });
  }

  plays(at) {
    this.send({ t: "table-play", id: this.table, at, own: true, move: `${at} ${this.seat} 2` });
  }
}

/** Two people and a bot in a running game. */
async function started(room) {
  const host = await Player.join(room, "Host");
  const friend = await Player.join(room, "Friend");
  friend.ready();
  await host.sees(friend.id, (person) => person?.ready);
  host.send({ t: "table-start", build: "b1", setup: setupFor(host.id, friend.id, BOT) });
  for (const [seat, player] of [host, friend].entries()) Object.assign(player, { seat, table: (await player.until("table")).table.id });
  return [host, friend];
}

const seatNews = (seat, away) => (message) => message.seat === seat && message.away === away;

describe("Room comfort", { concurrency: true }, () => {
  test("after two turns without a sign of life a bot plays, until the player touches the game", async () => {
    const [host, friend] = await started("IDLE01");
    friend.late(0);
    // The same turn can take a second move, which is no second turn.
    friend.late(1);
    await host.until("table-play", (message) => message.at === 1);
    host.plays(2);
    await friend.until("table-play", (message) => message.at === 2);
    assert.ok(!host.has("table-seat"));
    friend.late(3);
    await host.until("table-seat", seatNews(1, true));
    await friend.until("table-seat", seatNews(1, true));
    // Nobody waits for them: any device may move for that seat at once.
    host.send({ t: "table-play", id: host.table, at: 4, own: false, move: "4 1 3" });
    await host.until("table-play", (message) => message.at === 4);
    const watcher = await Player.join("IDLE01", "Watcher");
    assert.deepEqual((await watcher.until("table")).table.seats.map((seat) => seat.away), [false, true, false]);
    assert.ok(!("late" in watcher.inbox.find((message) => message.t === "table").table.seats[1]));

    friend.send({ t: "here" });
    await host.until("table-seat", seatNews(1, false));
    await friend.until("table-seat", seatNews(1, false));
  });

  test("a move of your own starts the count again, and takes the seat back", async () => {
    const [host, friend] = await started("IDLE02");
    friend.late(0);
    await host.until("table-play");
    host.plays(1);
    await friend.until("table-play", (message) => message.at === 1);
    friend.plays(2);
    await host.until("table-play", (message) => message.at === 2);
    host.plays(3);
    await friend.until("table-play", (message) => message.at === 3);
    friend.late(4);
    await host.until("table-play", (message) => message.at === 4);
    await pause(50);
    assert.ok(!host.has("table-seat"));
    host.plays(5);
    await friend.until("table-play", (message) => message.at === 5);
    friend.late(6);
    await host.until("table-seat", seatNews(1, true));
    friend.plays(7);
    await host.until("table-seat", seatNews(1, false));
  });

  test("one very long wait is enough, and a player who was away is asked again before the next game", async () => {
    const [host, friend] = await started("IDLE03");
    friend.late(0, 180);
    await host.until("table-seat", seatNews(1, true));
    host.send({ t: "table-over", id: host.table, at: 1 });
    await host.sees(friend.id, (person) => person.ready === false);
    // Leaving while a bot plays for you still ends the game once nobody is left.
    const [first, second] = await started("IDLE04");
    second.late(0, 180);
    await first.until("table-seat", seatNews(1, true));
    const watcher = await Player.join("IDLE04", "Watcher");
    first.socket.close(4000);
    await watcher.until("table-seat", seatNews(0, true));
    await pause(50);
    assert.ok(!watcher.has("table-off"), "somebody is still here");
    second.socket.close(4000);
    await watcher.until("table-off");
  });

  test("ready: everyone sees it, other rules take it back, and only who is ready gets a seat", async () => {
    const [host, friend, late] = [await Player.join("READY1", "Host"), await Player.join("READY1", "Friend"), await Player.join("READY1", "Late")];
    const setup = setupFor(host.id, friend.id, late.id);
    host.send({ t: "setup", setup });
    friend.ready();
    await late.sees(friend.id, (person) => person?.ready);
    // A bot more changes nothing for them, another setting does.
    host.send({ t: "setup", setup: setupFor(host.id, friend.id, late.id, BOT) });
    await friend.until("setup", (message) => message.setup.seats.length === 4);
    assert.ok(host.person(friend.id).ready);
    host.send({ t: "setup", setup: { ...setup, options: [2, 1, 1, 1] } });
    await host.sees(friend.id, (person) => !person.ready);
    host.send({ t: "table-start", build: "b1", setup });
    await pause(80);
    assert.ok(!host.has("table"), "nobody to play with");
    friend.ready();
    await host.sees(friend.id, (person) => person.ready);
    host.send({ t: "table-start", build: "b1", setup });
    const { table } = await late.until("table");
    assert.deepEqual(table.seats.map((seat) => seat.id), [host.id, friend.id]);
    late.ready();
    late.ready(false);
    await host.sees(late.id, (person) => person?.ready === false);
  });

  test("the host can hand over, and whoever leaves is not the host when they come back", async () => {
    const [host, friend, third] = [await Player.join("HOST01", "Host"), await Player.join("HOST01", "Friend"), await Player.join("HOST01", "Third")];
    friend.send({ t: "make-host", id: friend.id });
    host.send({ t: "make-host", id: "nobody" });
    await pause(50);
    assert.ok(!host.has("person", (message) => message.person.id === friend.id && message.person.host));
    host.send({ t: "make-host", id: third.id });
    await friend.sees(third.id, (person) => person?.host);
    await friend.sees(host.id, (person) => person?.host === false && person.ready);
    host.send({ t: "lock", on: true });
    third.send({ t: "lock", on: true });
    await friend.until("locked");
    third.send({ t: "lock", on: false });
    const newcomer = await friend.until("locked", (message) => !message.on).then(() => Player.join("HOST01", "New"));
    assert.deepEqual(newcomer.people.map((person) => person.host), [false, false, true, false]);
    third.socket.close(4000);
    await friend.sees(host.id, (person) => person.host);
  });

  test("a host who does not answer is replaced, and one who does stays", async () => {
    const [host, friend] = [await Player.join("HOST02", "Host"), await Player.join("HOST02", "Friend")];
    host.send({ t: "ask-host" });
    friend.send({ t: "ask-host" });
    assert.deepEqual((({ by, ms }) => [by, ms])(await host.until("still-there")), ["Friend", ASK_MS]);
    host.send({ t: "here" });
    await friend.until("notice", (message) => message.code === "host-here");
    await pause(ASK_MS + 100);
    assert.ok(!friend.has("person", (message) => message.person.id === friend.id && message.person.host));
    // They have just answered.
    friend.send({ t: "ask-host" });
    await pause(50);
    assert.equal(host.inbox.filter((message) => message.t === "still-there").length, 1);

    const [silent, other] = [await Player.join("HOST03", "Silent"), await Player.join("HOST03", "Other")];
    other.send({ t: "ask-host" });
    await other.until("notice", (message) => message.code === "asked");
    await other.sees(other.id, (person) => person?.host);
    assert.equal(other.person(silent.id).ready, false, "nobody waits for them again");
  });

  test("Full Moon: a bot takes over from somebody who is silent all day, until they come back", async () => {
    const players = [];
    for (let i = 0; i < 6; i++) players.push(await Player.join("MIDLE1", "P" + i));
    for (const player of players.slice(1)) {
      player.ready();
      await players[0].sees(player.id, (person) => person?.ready);
    }
    players[0].send({ t: "moon-start", bots: 0, talk: 60 });
    const view = (player) => player.inbox.findLast((message) => message.t === "moon")?.moon;
    await players[0].until("moon", ({ moon }) => moon.phase === "talk");
    // The first one says something, everybody else is silent.
    players[0].send({ t: "quick", phrase: 0 });
    await players[0].until("moon", ({ moon }) => moon.phase === "verdict");
    const after = view(players[0]);
    assert.equal(after.players[after.you].away, false);
    const living = after.players.flatMap((seat, index) => (index !== after.you && seat.alive ? [index] : []));
    const sleeping = after.players.flatMap((seat, index) => (seat.away ? [index] : []));
    assert.ok(sleeping.length >= living.length, "everyone who was silent");
    const seat = living[0];
    assert.ok(after.players[seat].bot);
    players[seat].send({ t: "here" });
    await players[0].until("moon", ({ moon }) => moon.phase === "verdict" && !moon.players[seat].away);
  });
});
