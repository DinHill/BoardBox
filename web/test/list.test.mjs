// The list of open rooms on the first screen: who is in it, and when a room goes away.
import assert from "node:assert/strict";
import { after, before, test } from "node:test";
import { startServer } from "../tools/server.mjs";

let server;
let count = 0;
before(async () => (server = await startServer({ forceLocal: true, persist: false, vars: { LIST_CHECK_MS: "300" } })));
after(() => server.close());

const newRoom = () => "LIST" + String(++count).padStart(2, "0");
const setup = (seats = 4, game = 1) => ({ t: "setup", setup: { game, options: [0], seats: Array(seats).fill("") } });
const pause = (ms) => new Promise((resolve) => setTimeout(resolve, ms));

async function join(room, name, extra = {}) {
  const player = { inbox: [], socket: new WebSocket(`${server.url.replace("http", "ws")}/api/room/${room}`) };
  player.send = (message) => player.socket.send(JSON.stringify(message));
  player.leave = () => player.socket.close(4000);
  player.socket.onmessage = (event) => player.inbox.push(JSON.parse(event.data));
  await new Promise((resolve) => (player.socket.onopen = resolve));
  player.send({ t: "hello", name, avatar: "fox", grownUp: true, ...extra });
  player.welcome = await until(() => player.inbox.find((message) => message.t === "welcome"));
  return player;
}

async function until(get, limitMs = 3000) {
  for (const end = Date.now() + limitMs; Date.now() < end; await pause(20)) {
    const found = await get();
    if (found) return found;
  }
  throw new Error("It did not happen");
}

const rooms = async () => (await (await fetch(server.url + "/api/rooms")).json()).rooms;
const find = async (code) => (await rooms()).find((room) => room.code === code);

/** An open room that its host put in the list. */
async function listed(seats) {
  const code = newRoom();
  const host = await join(code, "Host");
  host.send(setup(seats));
  host.send({ t: "list", on: true });
  await until(() => find(code));
  return { code, host };
}

test("a room is private until its host lists it", async () => {
  const code = newRoom();
  const host = await join(code, "Host");
  host.send(setup());
  await pause(200);
  assert.equal(await find(code), undefined);
  assert.equal(host.welcome.listed, false);
  host.send({ t: "list", on: true });
  assert.deepEqual(await until(() => find(code)), { code, game: 1, host: "Host", avatar: "fox", taken: 1, seats: 4, playing: false });
  const guest = await join(code, "Guest", { join: true });
  assert.equal(guest.welcome.listed, true, "guests know that strangers can come in");
  await until(async () => (await find(code)).taken === 2);
  host.send({ t: "list", on: false });
  await until(async () => !(await find(code)));
  assert.ok(guest.inbox.some((message) => message.t === "listed" && !message.on));
});

test("only the host lists a room, and nobody under 13", async () => {
  const code = newRoom();
  const host = await join(code, "Host", { grownUp: false });
  const guest = await join(code, "Guest");
  host.send(setup());
  host.send({ t: "list", on: true });
  guest.send({ t: "list", on: true });
  await pause(300);
  assert.equal(await find(code), undefined);
});

test("locked and full rooms are not shown, and come back when there is a place", async () => {
  const { code, host } = await listed(2);
  host.send({ t: "lock", on: true });
  await until(async () => !(await find(code)));
  host.send({ t: "lock", on: false });
  await until(() => find(code));
  const guest = await join(code, "Guest", { join: true });
  await until(async () => !(await find(code)));
  guest.leave();
  await until(() => find(code));
  host.send({ t: "setup", setup: { game: 1, options: [0], seats: ["", "bot:frog:0"] } });
  await until(async () => !(await find(code)));
});

test("the list shows the game, whether it runs, and forgets a room when everybody has left", async () => {
  const { code, host } = await listed(4);
  const guest = await join(code, "Guest", { join: true });
  host.send(setup(8, 0));
  await until(async () => { const room = await find(code); return room.game === 0 && room.seats === 8; });
  guest.send({ t: "ready", on: true });
  await until(() => host.inbox.some((message) => message.t === "person" && message.person.ready));
  host.send({ t: "table-start", build: "b", setup: { game: 0, options: [], seats: [host.welcome.id, guest.welcome.id, "", "", "", "", "", ""] } });
  await until(async () => (await find(code)).playing);
  host.send({ t: "table-stop" });
  await until(async () => !(await find(code)).playing);
  host.leave();
  await until(async () => (await find(code)).host === "Guest");
  guest.leave();
  await until(async () => !(await find(code)));
  const next = await join(code, "Next", { join: true });
  next.send(setup());
  await pause(200);
  assert.equal(await find(code), undefined, "whoever comes next starts with a private room");
});

test("a quiet room stays in the list when it is asked", async () => {
  const { code } = await listed(4);
  await pause(700);
  assert.ok(await find(code));
  assert.ok(await find(code));
});
