// Unity compresses the payload once. Tell the browser to decode it and the Worker to send the bytes unchanged.
const types = new Map([
  ["wasm.br", "application/wasm"],
  ["data.br", "application/octet-stream"],
  ["framework.js.br", "application/javascript"],
  ["symbols.json.br", "application/json"],
  ["loader.js", "application/javascript"],
]);

export async function serveBuild(request: Request, assets: Fetcher): Promise<Response> {
  const url = new URL(request.url);
  const file = url.pathname.split("/").pop()!;
  const extension = file.slice(file.indexOf(".") + 1);
  const type = types.get(extension);
  if (!type) return assets.fetch(request);
  const source = await assets.fetch(request);
  if (source.status !== 200) return source;
  const headers = new Headers(source.headers);
  headers.set("Content-Type", type);
  if (extension.endsWith(".br")) {
    // Miniflare ignores no-transform and transcodes lowercase "br" to gzip when a browser
    // lists gzip first. HTTP coding names are case-insensitive. Keep the workaround local.
    headers.set("Content-Encoding", url.hostname === "127.0.0.1" ? "Br" : "br");
  }
  if (/^[a-f0-9]{32,64}\./i.test(file)) {
    headers.set("Cache-Control", "public, max-age=31536000, immutable, no-transform");
  }
  return new Response(source.body, { headers, encodeBody: extension.endsWith(".br") ? "manual" : "automatic" });
}
