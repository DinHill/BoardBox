import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import vm from "node:vm";

const script = readFileSync(new URL("../../Assets/_Project/Plugins/WebGL/RoomBridge.jslib", import.meta.url), "utf8");

function fullscreenPage(document, navigator = {}, overrides = {}) {
  const context = { document, navigator, window: { matchMedia: () => ({ matches: false }), ...overrides },
    LibraryManager: { library: {} }, mergeInto: Object.assign, autoAddDeps() {} };
  vm.runInNewContext(readFileSync(new URL("../../Assets/_Project/Plugins/WebGL/BrowserPage.jslib", import.meta.url), "utf8"), context);
  context.BoardBoxPage = context.BrowserPage.$BoardBoxPage;
  return context.BrowserPage;
}

test("fullscreen follows the browser, including an exit by gesture and a rejected tap", async () => {
  const document = {
    fullscreenEnabled: true,
    documentElement: { requestFullscreen() { document.fullscreenElement = this; } },
    exitFullscreen() { this.fullscreenElement = null; },
  };
  const page = fullscreenPage(document);
  assert.equal(page.BoardBoxPageFullscreen(), 0);
  page.BoardBoxPageToggleFullscreen();
  assert.equal(document.fullscreenElement, document.documentElement);
  assert.equal(page.BoardBoxPageFullscreen(), 1);
  page.BoardBoxPageToggleFullscreen();
  assert.equal(page.BoardBoxPageFullscreen(), 0);
  page.BoardBoxPageToggleFullscreen();
  document.exitFullscreen();
  assert.equal(page.BoardBoxPageFullscreen(), 0);
  document.documentElement.requestFullscreen = () => Promise.reject(new Error("blocked"));
  page.BoardBoxPageToggleFullscreen();
  await Promise.resolve();
  assert.equal(page.BoardBoxPageFullscreenFailed(), true);
  assert.equal(page.BoardBoxPageFullscreenFailed(), false);
});

test("Chrome on iPhone uses the toolbar swipe only when native fullscreen is unavailable", () => {
  const device = { userAgent: "iPhone CriOS" };
  let active = false;
  const document = { documentElement: { classList: { contains: () => active } } };
  const page = fullscreenPage(document, device, { toggleBoardBoxBars() { active = !active; } });
  assert.equal(page.BoardBoxPageFullscreen(), -2);
  page.BoardBoxPageToggleFullscreen();
  assert.equal(page.BoardBoxPageFullscreen(), 2);
  page.BoardBoxPageToggleFullscreen();
  assert.equal(page.BoardBoxPageFullscreen(), -2);
  document.fullscreenEnabled = true;
  document.documentElement.requestFullscreen = options => {
    assert.equal(options.navigationUI, "hide");
    document.fullscreenElement = document.documentElement;
  };
  page.BoardBoxPageToggleFullscreen();
  assert.equal(page.BoardBoxPageFullscreen(), 1);
  document.fullscreenElement = null;
  device.standalone = true;
  assert.equal(page.BoardBoxPageFullscreen(), -1);
  assert.equal(fullscreenPage({}).BoardBoxPageFullscreen(), -1);
});

test("Forget me removes room keys even before the first connection", () => {
  const keys = ["boardbox.room.ABC234", "unrelated", "boardbox.room.DEF234"];
  const sessionStorage = {
    get length() { return keys.length; },
    key: (i) => keys[i],
    removeItem: (key) => keys.splice(keys.indexOf(key), 1),
  };
  const context = { sessionStorage, LibraryManager: { library: {} }, mergeInto: Object.assign, autoAddDeps() {} };
  const removed = [];
  context.window = { boardBoxLegacyPrefs: "/idbfs/aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa/PlayerPrefs" };
  context.FS = { analyzePath: () => ({ exists: true }), unlink: path => removed.push(path) };
  vm.runInNewContext(script, context);
  context.RoomBridge.BoardBoxForgetRooms();
  assert.deepEqual(removed, ["/idbfs/aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa/PlayerPrefs"]);
  assert.deepEqual(keys, ["unrelated"]);
});

test("the browser leave warning only applies inside a room", () => {
  let address;
  const context = { window: new EventTarget(), history: { replaceState(_, __, path) { address = path; } }, location: { pathname: "/" },
    UTF8ToString: s => s, LibraryManager: { library: {} }, mergeInto: Object.assign, autoAddDeps() {} };
  vm.runInNewContext(readFileSync(new URL("../../Assets/_Project/Plugins/WebGL/BrowserPage.jslib", import.meta.url), "utf8"), context);
  context.BoardBoxPage = context.BrowserPage.$BoardBoxPage;
  const navigate = () => context.window.dispatchEvent(new Event("beforeunload", { cancelable: true }));
  context.BrowserPage.BoardBoxPageShowRoom("KTM482");
  assert.equal(address, "?room=KTM482");
  assert.equal(navigate(), false);
  context.BrowserPage.BoardBoxPageShowRoom("");
  assert.equal(address, "/");
  assert.equal(navigate(), true);
});
