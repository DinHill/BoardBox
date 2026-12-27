import assert from "node:assert/strict";
import { test } from "node:test";
import { chromium } from "playwright-core";
import { startServer } from "../tools/server.mjs";

test("landing actions work on phone and desktop before Unity loads", async t => {
  const server = await startServer({ forceLocal: true, persist: false });
  t.after(() => server.close());
  const browser = await chromium.launch({ channel: process.env.VOICE_BROWSER || "chrome" });
  t.after(() => browser.close());
  const page = await browser.newPage();
  const errors = [];
  page.on("pageerror", error => errors.push(error.message));
  const file = "a".repeat(32) + ".wasm.br";
  await page.route("**/play/**", route => route.fulfill({
    contentType: "text/html", body: ('codeUrl: "Build/' + file + '" ').repeat(2)
  }));
  for (const width of [320, 360, 540, 768, 1280]) {
    await page.setViewportSize({ width, height: 820 });
    await page.goto(server.url);
    await page.waitForSelector('link[rel="prefetch"]', { state: "attached", timeout: 4000 });
    assert.equal(await page.locator('link[rel="prefetch"]').count(), 1);
    assert.equal(await page.locator('link[rel="prefetch"]').getAttribute("href"), "/play/Build/" + file);
    assert.equal(await page.evaluate(() => document.documentElement.scrollWidth), width);
    if (process.env.LOBBY_PREVIEW) await page.screenshot({ path: "../Temp/board-box-" + width + ".png", fullPage: true });
    for (const card of await page.locator("article").all()) {
      await card.locator(".info button").click();
      const dialog = page.getByRole("dialog");
      assert.equal(await dialog.locator("h2").innerText(), await card.locator("h3").innerText());
      assert.equal(await dialog.locator("a").getAttribute("href"), "/play/?create=" + await card.getAttribute("id"));
      await dialog.getByRole("button").click();
    }
    await page.locator("#code").fill("ABC-1234");
    await page.locator("#code").press("Enter");
    await page.locator('[aria-invalid="true"]').waitFor({ timeout: 2000 });
    await page.locator("#code").fill("ktm-482");
    await page.locator("#join button").click();
    await page.waitForURL(server.url + "/play/?room=KTM482", { timeout: 4000 });
  }
  for (const route of ["?browse", "?create", "?quick", "?create=full-moon"]) {
    await page.goto(server.url);
    await page.locator('a[href="/play/' + route + '"]').first().click();
    await page.waitForURL(server.url + "/play/" + route, { timeout: 4000 });
  }
  assert.deepEqual(errors, []);
});
