import { readFileSync, statSync } from "node:fs";
import { join } from "node:path";

export const limit = 20_000_000;

// Count the actual entry files, not debug symbols or stale artifacts from previous builds.
// Uncompressed HTML, icon and loader sizes give a conservative estimate before deployment.
export function checkBuild(directory) {
  const html = readFileSync(join(directory, "index.html"), "utf8");
  const files = ["index.html", "icon.svg"];
  if (html.includes('src="/profile.js"')) files.push("../profile.js");
  const linked = [...html.matchAll(/"Build\/([\w.-]+)"/g)].map((match) => match[1]);
  for (const ext of ["loader.js", "framework.js.br", "data.br", "wasm.br"]) {
    const file = linked.find((name) => name.endsWith("." + ext));
    if (!file || !/^[a-f0-9]{32,64}\./i.test(file)) {
      throw new Error("Expected a content-hashed " + ext + " file. Rebuild with Tools > BaseGame > Build Web.");
    }
    files.push("Build/" + file);
  }
  const bytes = files.reduce((sum, file) => sum + statSync(join(directory, file)).size, 0);
  if (bytes >= limit) throw new Error(`First load is ${bytes} bytes. It must be below ${limit} before deployment.`);
  return bytes;
}
