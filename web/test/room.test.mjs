import assert from "node:assert/strict";
import { after, before, test } from "node:test";
import { startServer } from "../tools/server.mjs";

let server;
let rooms = 0;
before(async () => (server = await startServer({ forceLocal: true, persist: false })));
after(() => server.close());

const newRoom = () => "ROOM" + String(++rooms).padStart(2, "0");

/** One pretend player: join(), send(), and next(type) waits for a message of that type. */
class Player {
  constructor(room, at = server) {
    this.inbox = [];
    this.waiting = [];
    this.socket = new WebSocket(`${at.url.replace("http", "ws")}/api/room/${room}`);
    this.closed = new Promise((resolve) => (this.socket.onclose = (event) => resolve(event.code)));
    this.socket.onmessage = (event) => {
      this.inbox.push(JSON.parse(event.data));
      this.waiting.forEach((check) => check());
    };
  }

  static async join(room, name = "Player", extra = {}, at = server) {
    const player = new Player(room, at);
    await new Promise((resolve) => (player.socket.onopen = resolve));
    player.send({ t: "hello", name, avatar: "fox", grownUp: true, ...extra });
    const result = await Promise.race([player.next("welcome"), player.closed]);
    if (typeof result === "number") return result;
    player.welcome = result;
    player.id = result.id;
    return player;
  }

  send(message) {
    this.socket.send(typeof message === "string" ? message : JSON.stringify(message));
  }

  next(type, limitMs = 3000) {
    return new Promise((resolve, reject) => {
      const check = () => {
        const index = this.inbox.findIndex((message) => message.t === type);
        if (index < 0) return;
        clearTimeout(timer);
        this.waiting = this.waiting.filter((other) => other !== check);
        resolve(this.inbox.splice(index, 1)[0]);
      };
      const timer = setTimeout(() => reject(new Error(`No "${type}" message`)), limitMs);
      this.waiting.push(check);
      check();
    });
  }

  has(type) {
    return this.inbox.some((message) => message.t === type);
  }

  leave() {
    this.socket.close(4000);
  }
}

test("people see each other, and the first one in is host", async () => {
  const room = newRoom();
  const an = await Player.join(room, "An");
  const binh = await Player.join(room, "Bình");
  assert.deepEqual(binh.welcome.people.map((p) => [p.name, p.host]), [["An", true], ["Bình", false]]);
  const news = await an.next("person");
  assert.equal(news.person.name, "Bình");
  assert.equal(news.joined, true);
  an.leave();
  assert.equal((await binh.next("left", 1500)).id, an.id);
  await binh.next("person"); // An's connection dropped
  const host = (await binh.next("person")).person;
  assert.deepEqual([host.id, host.host], [binh.id, true], "host moves on");
});

test("rooms are separate", async () => {
  const an = await Player.join(newRoom());
  const binh = await Player.join(newRoom());
  binh.send({ t: "chat", text: "hello" });
  await binh.next("chat");
  assert.equal(an.has("chat"), false);
});

test("chat: length, filter, line breaks and speed", async () => {
  const room = newRoom();
  const an = await Player.join(room);
  const binh = await Player.join(room);
  an.send({ t: "chat", text: "one\ntwo\u202E three" });
  assert.equal((await binh.next("chat")).text, "one two  three");
  an.send({ t: "chat", text: "x".repeat(300) });
  assert.equal((await an.next("notice")).code, "cut");
  assert.equal((await binh.next("chat")).text.length, 200);
  an.send({ t: "chat", text: "fuck" });
  assert.notEqual((await binh.next("chat")).text, "fuck");
  an.send({ t: "quick", phrase: 3 });
  assert.equal((await binh.next("chat")).phrase, 3);
  an.send({ t: "chat", text: "five" });
  await binh.next("chat");
  an.send({ t: "chat", text: "six is too many" });
  assert.equal((await an.next("notice")).code, "slow");
  assert.equal(binh.has("chat"), false);
});

test("under 13: no free text either way, quick chat works", async () => {
  const room = newRoom();
  const kid = await Player.join(room, "Kid", { grownUp: false });
  const an = await Player.join(room);
  an.send({ t: "chat", text: "secret" });
  const line = await kid.next("chat");
  assert.deepEqual([line.hidden, line.text], [true, ""]);
  kid.send({ t: "chat", text: "hi" });
  assert.equal((await kid.next("notice")).code, "age");
  kid.send({ t: "voice-start", attempt: 1 });
  assert.equal((await kid.next("voice-failed")).code, "age");
  await an.next("chat");
  kid.send({ t: "quick", phrase: 0 });
  assert.equal((await an.next("chat")).from, kid.id);
});

test("only the host can kick and lock", async () => {
  const room = newRoom();
  const host = await Player.join(room);
  const guest = await Player.join(room);
  guest.send({ t: "kick", id: host.id });
  guest.send({ t: "lock", on: true });
  host.send({ t: "lock", on: true });
  assert.equal((await guest.next("locked")).on, true);
  assert.equal(await Player.join(room), 4005, "locked");
  host.send({ t: "kick", id: guest.id });
  assert.equal(await guest.closed, 4003);
  assert.equal((await host.next("left")).kicked, true);
  assert.equal(await Player.join(room, "Again", { id: guest.id, secret: guest.welcome.secret }), 4003, "stays out");
  assert.equal(host.has("locked"), true);
});

test("a dropped player comes back as the same person, even to a locked room", async () => {
  const room = newRoom();
  const host = await Player.join(room);
  const an = await Player.join(room, "An");
  await host.next("person");
  host.send({ t: "lock", on: true });
  await an.next("locked");
  an.socket.close(1000);
  await an.closed;
  const back = await Player.join(room, "An", { id: an.id, secret: an.welcome.secret });
  assert.equal(back.id, an.id);
  assert.equal(back.welcome.locked, true);
  const thief = await Player.join(room, "Thief", { id: an.id, secret: "guess" });
  assert.equal(thief, 4005, "a wrong secret is a stranger");
  assert.equal(host.has("left"), false, "a short drop makes no noise");
});

test("a code that nobody opened leads nowhere, and says so", async () => {
  const room = newRoom();
  assert.equal(await Player.join(room, "An", { join: true }), 4008);
  const host = await Player.join(room, "Host");
  const an = await Player.join(room, "An", { join: true });
  assert.equal(an.welcome.people.length, 2);
  host.leave();
  an.leave();
  await Promise.all([host.closed, an.closed]);
  const late = await Player.join(room, "Late", { join: true });
  assert.equal(late.welcome.people.length, 1, "an empty room stays open for a while");
});

test("an empty room closes, and only somebody who was in it can open it again", async () => {
  const quick = await startServer({ forceLocal: true, persist: false, vars: { KEEP_ROOM_MS: "400" } });
  try {
    const room = newRoom();
    const host = await Player.join(room, "Host", {}, quick);
    host.leave();
    await host.closed;
    const an = await Player.join(room, "An", { join: true }, quick);
    assert.ok(an.id, "still open");
    await new Promise((resolve) => setTimeout(resolve, 700));
    assert.ok((await Player.join(room, "Binh", { join: true }, quick)).id, "it does not close while somebody is in it");
    an.leave();
    await an.closed;
    const other = newRoom();
    const alone = await Player.join(other, "Alone", {}, quick);
    alone.leave();
    await alone.closed;
    await new Promise((resolve) => setTimeout(resolve, 900));
    assert.equal(await Player.join(other, "Late", { join: true }, quick), 4008, "closed");
    assert.ok((await Player.join(other, "Alone", { join: true, id: alone.id, secret: alone.welcome.secret }, quick)).id, "back after a long break");
  } finally {
    await quick.close();
  }
});

test("concurrent creators cannot share a code, but a guest can still join", async () => {
  const code = newRoom();
  const pair = await Promise.all(["An", "Binh"].map((name) => Player.join(code, name, { join: false })));
  assert.equal(pair.filter((result) => result === 4009).length, 1);
  const guest = await Player.join(code, "Mai", { join: true });
  assert.equal(guest.welcome.people.length, 2);
});

test("number duplicate names after cleaning, keeping the suffix within the limit", async () => {
  const code = newRoom();
  for (const name of ["Mai", "Mai 2", "mai!", "ABCDEFGHIJKLMNOP", "ABCDEFGHIJKLMNOP"]) await Player.join(code, name);
  const other = await Player.join(code, "An");
  assert.deepEqual(other.welcome.people.map((p) => p.name).sort(),
    ["Mai", "Mai 2", "mai 3", "ABCDEFGHIJKLMNOP", "ABCDEFGHIJKLMN 2", "An"].sort());
});

test("a second tab takes over from the first", async () => {
  const room = newRoom();
  const first = await Player.join(room);
  const second = await Player.join(room, "Player", { id: first.id, secret: first.welcome.secret });
  assert.equal(await first.closed, 4001);
  assert.equal(second.welcome.people.length, 1);
});

test("a full room says so", async () => {
  const room = newRoom();
  for (let i = 0; i < 18; i++) assert.ok((await Player.join(room)).id);
  assert.equal(await Player.join(room), 4004);
});

test("bad or too many messages close the connection", async () => {
  const room = newRoom();
  const an = await Player.join(room);
  an.send("not json");
  assert.equal(await an.closed, 4007);
  const binh = await Player.join(room);
  for (let i = 0; i < 40; i++) binh.send({ t: "speaking", on: true });
  assert.equal(await binh.closed, 4007);
});

test("other websites and plain requests are refused", async () => {
  const url = `${server.url}/api/room/${newRoom()}`;
  assert.equal((await fetch(url)).status, 426);
  assert.equal((await fetch(server.url + "/api/other")).status, 404);
});

test("voice stops taking people when the month's data runs out, and chat goes on", async () => {
  const spent = await startServer({ forceLocal: true, persist: false, vars: { VOICE_GB_PER_MONTH: "0" } });
  try {
    const an = await Player.join(newRoom(), "An", {}, spent);
    an.send({ t: "voice-start", attempt: 1 });
    assert.equal((await an.next("voice-failed")).code, "budget");
    an.send({ t: "chat", text: "still here" });
    assert.equal((await an.next("chat")).text, "still here");
    an.leave();
  } finally {
    await spent.close();
  }
});

test("without guests, only signed-in players of this game come in", async () => {
  const strict = await startServer({ forceLocal: true, persist: false, vars: { GUESTS: "off", UNITY_PROJECT_ID: "project-1" } });
  try {
    /** How a connection from a page on `origin` ends: its close code, or 1006 when it never opened. */
    const tryFrom = (origin, hello) =>
      new Promise((resolve) => {
        const socket = new WebSocket(`${strict.url.replace("http", "ws")}/api/room/${newRoom()}`, { headers: origin ? { Origin: origin } : {} });
        socket.onopen = () => socket.send(JSON.stringify({ t: "hello", name: "An", avatar: "fox", ...hello }));
        socket.onmessage = () => resolve("came in");
        socket.onclose = (event) => resolve(event.code);
      });
    assert.equal(await tryFrom(strict.url, {}), 4006, "no sign-in");
    assert.equal(await tryFrom(strict.url, { token: "not.a.token" }), 4006, "wrong sign-in");
    assert.equal(await tryFrom(strict.url, { id: "someone", secret: "guess" }), 4006, "a guest's way in");
    assert.equal(await tryFrom("https://example.com", {}), 1006, "another website");
    assert.equal(await tryFrom("", {}), 1006, "no website");
  } finally {
    await strict.close();
  }
});

test("only six alphanumeric characters identify a room", async () => {
  for (const code of ["AB234", "ABC2345", "AB_234", "AB-234"]) {
    assert.equal((await fetch(server.url + "/api/room/" + code)).status, 404);
  }
  const host = await Player.join("MIX123");
  const guest = await Player.join("mix123", "Friend", { join: true });
  assert.ok(guest.welcome.people.some(p => p.id === host.id));
});

test("a seat move is atomic, uses the sender's identity and cannot displace someone", async () => {
  const room = newRoom();
  const host = await Player.join(room);
  const guest = await Player.join(room);
  host.send({ t: "setup", setup: { game: 1, options: [], seats: [host.id, guest.id, "", ""] } });
  await guest.next("setup");
  guest.send({ t: "take-seat", at: 2, id: host.id });
  for (const p of [host, guest]) assert.deepEqual((await p.next("setup")).setup.seats, [host.id, "", guest.id, ""]);
  host.send({ t: "take-seat", at: 2 });
  assert.equal((await host.next("notice")).code, "seat-taken");
});

test("the spectator limit also applies to small games and seats taken by bots", async () => {
  const room = newRoom();
  const host = await Player.join(room);
  host.send({ t: "setup", setup: { game: 1, options: [], seats: [host.id, "bot:fox:0", "", ""] } });
  for (let i = 0; i < 12; i++) assert.ok((await Player.join(room)).id);
  assert.equal(await Player.join(room), 4004);
  host.send({ t: "setup", setup: { game: 1, options: [], seats: [host.id, "bot:fox:0", "bot:frog:1", ""] } });
  assert.equal((await host.next("notice")).code, "spectators");
});
