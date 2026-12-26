import assert from "node:assert/strict";
import { after, before, test } from "node:test";
import { startServer } from "../tools/server.mjs";

let server;
before(async () => (server = await startServer({ forceLocal: true, persist: false })));
after(() => server.close());

const open = (path) => fetch(server.url + path, { redirect: "manual" });

test("the production configuration never serves the local voice harness", async () => {
  for (const path of ["/voice-test", "/voice-test.html", "/voice-test/"]) {
    assert.equal((await open(path)).status, 404, path);
  }
});

test("privacy and terms open directly and link back to play", async () => {
  for (const path of ["/privacy", "/terms"]) {
    const answer = await open(path);
    assert.equal(answer.status, 200);
    assert.match(answer.headers.get("content-type"), /text\/html/);
    const html = await answer.text();
    assert.match(html, /href="\/play\/"/);
    assert.ok(html.includes(path === "/privacy" ? 'href="/terms"' : 'href="/privacy"'));
  }
  assert.equal((await open("/legal.css")).status, 200);
});

test("the front page opens the game", async () => {
  const answer = await open("/");
  assert.equal(answer.status, 302);
  assert.equal(answer.headers.get("location"), "/play/");
});

for (const link of ["/r/KTM482", "/r/ktm-482", "/r/KTM482/"]) {
  test(`the invite link ${link} opens its room`, async () => {
    const answer = await open(link);
    assert.equal(answer.status, 302);
    assert.equal(answer.headers.get("location"), "/play/?room=KTM482");
  });
}

for (const link of ["/r/", "/r/KTM", "/r/KTM4825", "/r/%22%3E%3Cb%3E", "/r/..%2Fapi"]) {
  test(`the broken invite link ${link} opens Home and passes nothing on`, async () => {
    const answer = await open(link);
    assert.equal(answer.status, 302);
    assert.equal(answer.headers.get("location"), "/play/");
  });
}

test("pages come with the security headers, and only this site may use the microphone", async () => {
  const answer = await open("/room-client.js");
  assert.equal(answer.status, 200);
  assert.equal(answer.headers.get("x-content-type-options"), "nosniff");
  assert.equal(answer.headers.get("referrer-policy"), "same-origin");
  assert.match(answer.headers.get("permissions-policy"), /microphone=\(self\)/);
  assert.match(answer.headers.get("content-security-policy"), /default-src 'self'/);
});
