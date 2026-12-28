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

/** Resolve the public player URL without exposing the build staging directory. */
export async function servePlayer(request: Request, assets: Fetcher): Promise<Response | null> {
  const url = new URL(request.url);
  if (url.pathname === "/play" || url.pathname === "/play/" || url.pathname === "/play/index.html")
    return new Response(null, { status: 302, headers: { Location: "/" + url.search, "Cache-Control": "no-store" } });
  if (url.pathname === "/api/profile-paths") {
    // Unity WebGL names its IDBFS directory after the page URL up to the final slash.
    // Only public path names are computed here. PlayerPrefs never leave the device.
    const directory = async (suffix: string) => {
      const hash = await crypto.subtle.digest("MD5", new TextEncoder().encode(url.origin + suffix));
      return "/idbfs/" + Array.from(new Uint8Array(hash), b => b.toString(16).padStart(2, "0")).join("");
    };
    return Response.json(await Promise.all([directory("/play"), directory("")]));
  }
  if (url.pathname === "/" || url.pathname === "/icon.svg" ||
      url.pathname.startsWith("/Build/") || url.pathname.startsWith("/StreamingAssets/")) {
    url.pathname = "/play" + url.pathname;
    const asset = new Request(url, request);
    if (url.pathname.startsWith("/play/Build/")) return serveBuild(asset, assets);
    return assets.fetch(asset);
  }
  // Already-open tabs from before the move may still request their original assets.
  if (url.pathname.startsWith("/play/Build/")) return serveBuild(request, assets);
  return null;
}
