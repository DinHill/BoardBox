# Board Box: website and room server

One Cloudflare Worker serves the website and the game, and runs the rooms: who is here, chat, and setting up voice.
Voice sound goes through Cloudflare Realtime, which forwards it between browsers.

```text
browser ── WebSocket ──> RoomServer (one per room) ── HTTPS, with the key ──> Cloudflare Realtime
   └────────────────────── voice, encrypted WebRTC ─────────────────────────────────┘
```

## Try it on this PC

No account needed. A small stand-in replaces Cloudflare Realtime, so sound stays on this PC.

```sh
cd web
npm install
npm start
```

- **The game:** http://127.0.0.1:8787/play/, after **Tools > BaseGame > Build Web** in Unity.
- **Voice test page:** http://127.0.0.1:8787/voice-test.html. Open it in two tabs with the same room code. Use headphones.
- **Unity's Play mode:** tick **Online In Editor** on `Assets/_Project/ScriptableObjects/OnlineConfig`. Chat then uses this
  server. Voice only works in a browser.

## Use the real voice service

1. In the Cloudflare dashboard, open **Realtime** and create an SFU app. It gives an App ID and a secret.
2. Copy `.dev.vars.example` to `.dev.vars` and fill in both. Git ignores this file. Never put the secret anywhere else.
3. `npm start` now says "Voice goes through Cloudflare".

To put it online, run `npx wrangler login`, then `npx wrangler secret put REALTIME_APP_ID`, the same for
`REALTIME_APP_SECRET`, and `npm run deploy`. A deployed server only lets in players with a Unity sign-in for the project in
`UNITY_PROJECT_ID` (`wrangler.jsonc`). To try voice on phones before sign-in exists, deploy a separate test copy with
`npx wrangler deploy --name board-box-test --var GUESTS:on`, and set the secrets with `--name board-box-test` too. Anyone with
its address can use it, so delete it after testing.

## Files

| File | What it does |
|---|---|
| `src/room.ts` | One room: people, host, chat rules, kick and lock, voice setup |
| `src/protocol.ts` | Every message and limit. The game's side is `Core/Online/RoomLink.cs` |
| `src/realtime.ts` | The calls to Cloudflare Realtime |
| `src/budget.ts` | Estimates the month's voice data and stops new voice joins at 90% of the free 1,000 GB |
| `src/auth.ts` | Checks Unity sign-in tokens |
| `src/filter.ts` | English and Vietnamese word filter |
| `public/room-client.js` | The browser's side: connection, chat and voice. The game and the test page share it |
| `tools/local-realtime.mjs` | The stand-in for Cloudflare Realtime |

## Tests

`npm test` runs the room rules, sign-in and filter, then real voice between Chrome tabs with Chrome's pretend microphone, and
measures the sound that arrives. It needs Chrome installed. `npm run check` checks types.

The stand-in is not Cloudflare: its limits, reconnects and strict networks still need a test with a real account, and on phones.

## Known limits

- iPhones ignore volume set by a web page, so there the per-player slider only does on and off.
- Without a TURN key (`TURN_KEY_ID`, `TURN_KEY_SECRET`), voice fails on networks that block direct connections, such as some offices.
- In guest mode, a kicked person can come back as a new guest. With sign-in they stay out for 10 minutes.
