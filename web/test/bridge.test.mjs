import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import vm from "node:vm";

const script = readFileSync(new URL("../../Assets/_Project/Plugins/WebGL/RoomBridge.jslib", import.meta.url), "utf8");

test("Forget me removes room keys even before the first connection", () => {
  const keys = ["boardbox.room.ABC234", "unrelated", "boardbox.room.DEF234"];
  const sessionStorage = {
    get length() { return keys.length; },
    key: (i) => keys[i],
    removeItem: (key) => keys.splice(keys.indexOf(key), 1),
  };
  const context = { sessionStorage, LibraryManager: { library: {} }, mergeInto: Object.assign, autoAddDeps() {} };
  vm.runInNewContext(script, context);
  context.RoomBridge.BoardBoxForgetRooms();
  assert.deepEqual(keys, ["unrelated"]);
});

test("the browser leave warning only applies inside a room", () => {
  const context = { window: new EventTarget(), history: { replaceState() {} }, location: { pathname: "/play/" },
    UTF8ToString: s => s, LibraryManager: { library: {} }, mergeInto: Object.assign, autoAddDeps() {} };
  vm.runInNewContext(readFileSync(new URL("../../Assets/_Project/Plugins/WebGL/BrowserPage.jslib", import.meta.url), "utf8"), context);
  context.BoardBoxPage = context.BrowserPage.$BoardBoxPage;
  const navigate = () => context.window.dispatchEvent(new Event("beforeunload", { cancelable: true }));
  context.BrowserPage.BoardBoxPageShowRoom("KTM482");
  assert.equal(navigate(), false);
  context.BrowserPage.BoardBoxPageShowRoom("");
  assert.equal(navigate(), true);
});
