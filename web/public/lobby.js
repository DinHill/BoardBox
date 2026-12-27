const code = document.querySelector("#code");
const error = document.querySelector("#error");
code.addEventListener("input", () => {
  code.removeAttribute("aria-invalid");
  error.textContent = "";
});
document.querySelector("#join").addEventListener("submit", event => {
  event.preventDefault();
  const room = code.value.trim().toUpperCase();
  // Same alphabet as RoomCode.cs. Never silently join a truncated code.
  if (!/^[ABCDEFGHJKMNPQRSTVWXYZ2-9]{3}[- ]?[ABCDEFGHJKMNPQRSTVWXYZ2-9]{3}$/.test(room)) {
    error.textContent = "Check the six characters, like ABC-234.";
    code.setAttribute("aria-invalid", "true");
    code.focus();
    return;
  }
  location.assign("/r/" + room.replace(/[- ]/, ""));
});
for (const card of document.querySelectorAll("article")) {
  const guide = card.querySelector("dialog");
  card.querySelector(".info button").addEventListener("click", () => guide.showModal());
  guide.querySelector("button").addEventListener("click", event => {
    event.preventDefault();
    guide.close();
  });
}

// Warm the immutable game files after paint. Never start Unity or request a microphone here.
async function warmGame() {
  const network = navigator.connection;
  if (document.hidden || network?.saveData || /[23]g/.test(network?.effectiveType)) return;
  const page = await fetch("/play/", { priority: "low" });
  if (!page.ok) return;
  const paths = (await page.text()).matchAll(/"Build\/([a-f0-9]{32,64}\.(?:loader\.js|framework\.js\.br|data\.br|wasm\.br))"/gi);
  const seen = new Set();
  for (const [, file] of paths) {
    if (document.hidden || network?.saveData) return;
    if (seen.has(file)) continue;
    seen.add(file);
    const hint = document.createElement("link");
    hint.rel = "prefetch";
    hint.href = "/play/Build/" + file;
    document.head.append(hint);
  }
}
requestAnimationFrame(() => requestAnimationFrame(() => warmGame().catch(() => {})));
