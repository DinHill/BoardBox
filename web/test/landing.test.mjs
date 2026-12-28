import assert from "node:assert/strict";
import { createHash } from "node:crypto";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import { chromium } from "playwright-core";
import { startServer } from "../tools/server.mjs";
import { servePlayer } from "../src/build.ts";

test("root serves Unity assets internally without changing the address", async () => {
  const env = { ASSETS: { fetch: request => new Response(new URL(request.url).pathname) } };
  for (const path of ["/", "/?quick", "/?create=full-moon", "/?room=KTM482", "/icon.svg", "/StreamingAssets/settings.json"]) {
    const result = await servePlayer(new Request("https://example.com" + path), env.ASSETS);
    assert.equal(result.status, 200);
    assert.equal(await result.text(), "/play" + path.split("?")[0]);
  }
  const template = readFileSync(new URL("../../Assets/WebGLTemplates/BoardBox/index.html", import.meta.url), "utf8");
  assert.ok(template.includes("await profileReady;"));
  assert.ok(template.includes("restoreBoardBoxProfile"));
  assert.ok(template.indexOf("await profileReady;") < template.indexOf("createUnityInstance("));
});

test("legacy links retain the intended room or game", async t => {
  const server = await startServer({ forceLocal: true, persist: false });
  t.after(() => server.close());
  for (const path of ["/play", "/play/", "/play/index.html", "/play/?create", "/play/?browse", "/play/?quick", "/play/?create=full-moon", "/play/?room=KTM482"]) {
    const response = await fetch(server.url + path, { redirect: "manual" });
    assert.equal(response.status, 302, path);
    assert.equal(response.headers.get("location"), "/" + new URL(server.url + path).search);
  }
});

test("a saved Unity profile migrates once on this origin and stays forgotten after reset", async t => {
  const server = await startServer({ forceLocal: true, persist: false });
  t.after(() => server.close());
  const browser = await chromium.launch({ channel: process.env.VOICE_BROWSER || "chrome" });
  t.after(() => browser.close());
  const page = await browser.newPage();
  await page.route(server.url + "/", route => route.fulfill({ contentType: "text/html", body: '<script src="/profile.js"></script>' }));
  await page.goto(server.url);
  const dir = suffix => "/idbfs/" + createHash("md5").update(server.url + suffix).digest("hex");
  const result = await page.evaluate(async ([oldDir, newDir]) => {
    await restoreBoardBoxProfile();
    const db = await new Promise((resolve, reject) => {
      const open = indexedDB.open("/idbfs", 21);
      open.onupgradeneeded = () => open.result.createObjectStore("FILE_DATA");
      open.onsuccess = () => resolve(open.result);
      open.onerror = () => reject(open.error);
    });
    const files = () => db.transaction("FILE_DATA", "readwrite").objectStore("FILE_DATA");
    const read = key => new Promise(resolve => {
      const request = files().get(key);
      request.onsuccess = () => resolve(request.result?.contents[0]);
    });
    const oldKey = oldDir + "/PlayerPrefs", newKey = newDir + "/PlayerPrefs";
    files().put({ mode: 16895 }, oldDir);
    files().put({ contents: new Uint8Array([42]) }, oldKey);
    await Promise.all([restoreBoardBoxProfile(), restoreBoardBoxProfile()]);
    const migrated = await read(newKey);
    files().put({ contents: new Uint8Array([77]) }, newKey);
    await restoreBoardBoxProfile();
    const newer = await read(newKey);
    files().delete(newKey);
    await restoreBoardBoxProfile();
    const values = [migrated, newer, await read(newKey), await read(oldKey), window.boardBoxLegacyPrefs === oldKey];
    db.close();
    return values;
  }, [dir("/play"), dir("")]);
  assert.deepEqual(result, [42, 77, undefined, 42, true]);
});
