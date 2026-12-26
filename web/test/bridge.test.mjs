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
