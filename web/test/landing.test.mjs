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

test("the board fills the first landscape viewport and both notch directions", async t => {
  const browser = await chromium.launch({ channel: process.env.VOICE_BROWSER || "chrome" });
  t.after(() => browser.close());
  const page = await browser.newPage({ viewport: { width: 390, height: 844 }, isMobile: true, hasTouch: true });
  const template = readFileSync(new URL("../../Assets/WebGLTemplates/BoardBox/index.html", import.meta.url), "utf8");
  await page.setContent(template.split('<div id="loading">')[0]);
  const cdp = await page.context().newCDPSession(page);
  const bridge = readFileSync(new URL("../../Assets/_Project/Plugins/WebGL/BrowserPage.jslib", import.meta.url), "utf8");
  await page.addScriptTag({ content: "var LibraryManager={library:{}},mergeInto=Object.assign,autoAddDeps=()=>{},HEAPF32=new Float32Array(4);" + bridge });
  async function check(width, height, left, top, right, bottom) {
    await page.setViewportSize({ width, height });
    await cdp.send("Emulation.setSafeAreaInsetsOverride", { insets: { left, top, right, bottom } });
    await page.waitForFunction(expected => {
      BrowserPage.BoardBoxPageInsets(0, 4, 8, 12);
      return HEAPF32.every((n, i) => Math.abs(n - expected[i]) < 0.00001);
    }, [left / width, top / height, right / width, bottom / height], { timeout: 3000 });
    assert.deepEqual(await page.locator("#canvas").boundingBox(), { x: 0, y: 0, width, height });
    assert.equal(await page.evaluate(() => document.documentElement.scrollHeight), height);
  }
  await check(390, 844, 0, 47, 0, 34);
  await check(844, 390, 59, 0, 0, 21);
  await check(844, 390, 0, 0, 59, 21);
  await check(844, 390, 59, 0, 0, 21);
  await check(390, 844, 0, 47, 0, 34);
});

test("the phone install uses the Board Box icon and launches at Home without a room code", async t => {
  const server = await startServer({ forceLocal: true, persist: false });
  t.after(() => server.close());
  const browser = await chromium.launch({ channel: process.env.VOICE_BROWSER || "chrome" });
  t.after(() => browser.close());
  const page = await browser.newPage({ isMobile: true, hasTouch: true });
  const template = readFileSync(new URL("../../Assets/WebGLTemplates/BoardBox/index.html", import.meta.url), "utf8");
  await page.route(server.url + "/?room=KTM482", route => route.fulfill({
    contentType: "text/html", body: template.split("<body>")[0] + "<body></body></html>",
  }));
  await page.goto(server.url + "/?room=KTM482");
  const cdp = await page.context().newCDPSession(page);
  const { data, errors } = await cdp.send("Page.getAppManifest");
  assert.deepEqual(errors, []);
  const manifest = JSON.parse(data);
  assert.equal(manifest.start_url, "/");
  assert.equal(manifest.scope, "/");
  assert.equal(manifest.display, "standalone");
  const appleIcon = await page.locator('link[rel="apple-touch-icon"]').getAttribute("href");
  for (const size of [180, 192, 512]) {
    const src = size === 180 ? appleIcon : manifest.icons.find(icon => icon.sizes === size + "x" + size).src;
    const dimensions = await page.evaluate(async url => {
      const image = new Image();
      image.src = url;
      await image.decode();
      return [image.naturalWidth, image.naturalHeight];
    }, src);
    assert.deepEqual(dimensions, [size, size]);
  }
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
