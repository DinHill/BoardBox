import assert from "node:assert/strict";
import { mkdirSync, mkdtempSync, rmSync, truncateSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { test } from "node:test";
import { brotliCompressSync } from "node:zlib";
import { serveBuild } from "../src/build.ts";
import { checkBuild, limit } from "../tools/build-budget.mjs";

const hash = "a".repeat(32);
const files = ["loader.js", "framework.js.br", "wasm.br", "data.br"].map((ext) => "Build/" + hash + "." + ext);

test("initial download gate counts the linked payload and rejects stale and oversized builds", (t) => {
  const dir = mkdtempSync(join(tmpdir(), "boardbox-build-"));
  t.after(() => rmSync(dir, { recursive: true, force: true }));
  mkdirSync(join(dir, "Build"));
  const html = JSON.stringify(files);
  const index = join(dir, "index.html");
  writeFileSync(index, html);
  for (const file of [...files, "icon.svg"]) writeFileSync(join(dir, file), "x");
  const size = html.length + 5;
  assert.equal(checkBuild(dir), size);
  truncateSync(join(dir, files[2]), limit - size + 1);
  assert.throws(() => checkBuild(dir), /below 20000000/);
  writeFileSync(index, html.replaceAll(hash, "Web"));
  assert.throws(() => checkBuild(dir), /content-hashed/);
});

test("Brotli payloads keep their original bytes, correct MIME and immutable cache headers", async () => {
  const body = brotliCompressSync("hello");
  const types = ["application/javascript", "application/javascript", "application/wasm", "application/octet-stream"];
  const assets = { fetch: async () => new Response(body) };
  for (const [i, file] of files.entries()) {
    const response = await serveBuild(new Request("https://example.com/play/" + file), assets);
    assert.equal(response.headers.get("content-type"), types[i]);
    assert.equal(response.headers.get("content-encoding"), i === 0 ? null : "br");
    assert.match(response.headers.get("cache-control"), /immutable/);
    assert.deepEqual(Buffer.from(await response.arrayBuffer()), body);
  }
  const missing = new Response("missing", { status: 404 });
  const result = await serveBuild(new Request("https://example.com/play/" + files[2]), { fetch: async () => missing });
  assert.equal(result, missing);
});
