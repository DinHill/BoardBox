import assert from "node:assert/strict";
import { test } from "node:test";
import { playerFromToken } from "../src/auth.ts";
import { clean } from "../src/filter.ts";

test("filter hides bad words and keeps normal ones", () => {
  assert.notEqual(clean("fuck this"), "fuck this");
  assert.notEqual(clean("đụ má"), "đụ má");
  for (const fine of ["Scunthorpe has class", "nice pass", "chào các bạn", "good game!", "Draw 2 for you 🎉"]) assert.equal(clean(fine), fine);
});

const ISSUER = "https://player-auth.services.api.unity.com";
const env = { UNITY_PROJECT_ID: "project-1" };
const algorithm = { name: "RSASSA-PKCS1-v1_5", hash: "SHA-256" };
const base64url = (value) => Buffer.from(typeof value === "string" ? value : new Uint8Array(value)).toString("base64url");
const pair = await crypto.subtle.generateKey({ ...algorithm, modulusLength: 2048, publicExponent: new Uint8Array([1, 0, 1]) }, true, ["sign", "verify"]);
const publicKey = { ...(await crypto.subtle.exportKey("jwk", pair.publicKey)), kid: "key-1" };

async function token(claims = {}, header = {}) {
  const now = Math.floor(Date.now() / 1000);
  const head = base64url(JSON.stringify({ alg: "RS256", kid: "key-1", ...header }));
  const body = base64url(JSON.stringify({ iss: ISSUER, sub: "player-1", exp: now + 600, project_id: "project-1", ...claims }));
  const signature = await crypto.subtle.sign(algorithm, pair.privateKey, new TextEncoder().encode(`${head}.${body}`));
  return `${head}.${body}.${base64url(signature)}`;
}

const check = (value) => playerFromToken(value, env, async () => [publicKey]);

test("sign-in accepts a valid token", async () => {
  assert.equal(await check(await token()), "player-1");
});

test("sign-in refuses wrong tokens", async () => {
  assert.equal(await check(await token({ exp: 1000 })), null, "expired");
  assert.equal(await check(await token({ iss: "https://example.com" })), null, "another issuer");
  assert.equal(await check(await token({ project_id: "project-2" })), null, "another game");
  assert.equal(await check(await token({}, { alg: "none" })), null, "no signature");
  assert.equal(await check(await token({}, { kid: "key-2" })), null, "unknown key");
  const [head, , signature] = (await token()).split(".");
  assert.equal(await check(`${head}.${base64url(JSON.stringify({ iss: ISSUER, sub: "someone-else", exp: 9e9, project_id: "project-1" }))}.${signature}`), null, "changed after signing");
  assert.equal(await check("not a token"), null);
});

test("sign-in looks for new keys once", async () => {
  const asked = [];
  const getKeys = async (refresh) => (asked.push(refresh), refresh ? [publicKey] : []);
  assert.equal(await playerFromToken(await token(), env, getKeys), "player-1");
  assert.deepEqual(asked, [false, true]);
});
