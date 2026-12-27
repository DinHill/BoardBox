import assert from "node:assert/strict";
import { test } from "node:test";
import { mkdtempSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { importGeneral } from "../tools/import-balance.mjs";

function general(overrides) {
  const rows = Array.from({ length: 61 }, () => Array(5).fill(""));
  rows[0][0] = '"General, ""timing""\nseconds"';
  const cells = { C7: '"1,5"', E7: "0.5x", B29: 3, B54: 1, B55: 2, B57: 2, B58: 3, B59: 1.2, B60: 5, B61: 0.6, ...overrides };
  [20, 10, 8, 15, 30, 60, 10, 30, 20, 20, 12].forEach((value, i) => cells["D" + (8 + i)] ??= value);
  for (const [cell, value] of Object.entries(cells)) rows[cell.slice(1) - 1][cell.charCodeAt(0) - 65] = value;
  return "\uFEFF" + rows.map(row => row.join(",")).join("\r\n");
}

test("General preview, atomic import, invalid rollback and round trip", t => {
  const directory = mkdtempSync(join(tmpdir(), "board-box-"));
  t.after(() => rmSync(directory, { recursive: true }));
  const path = join(directory, "MatchTiming.asset");
  const asset = readFileSync(new URL("../../Assets/_Project/ScriptableObjects/MatchTiming.asset", import.meta.url), "utf8");
  writeFileSync(path, asset);
  // Future imports may change the live timings. Establish the fixture only in the temporary copy.
  importGeneral(general(), true, path);
  const original = readFileSync(path, "utf8");
  const changed = general({ D8: 25, B29: 4 });
  assert.deepEqual(importGeneral(changed, false, path).map(change => change.to), [25, 240]);
  assert.equal(readFileSync(path, "utf8"), original);
  importGeneral(changed, true, path);
  const after = readFileSync(path, "utf8");
  assert.deepEqual(importGeneral(changed, true, path), []);
  for (const bad of ["", '"broken', general({ D9: "=5" }), general({ B29: 1 }), general({ B54: 4 }), general({ B61: -2 }), general({ B58: "" })]) {
    assert.throws(() => importGeneral(bad, true, path));
    assert.equal(readFileSync(path, "utf8"), after);
  }
  importGeneral(general(), true, path);
  assert.equal(readFileSync(path, "utf8"), original);
});
