# Board Box: website and room server

One Cloudflare Worker serves the website and the game, and runs the rooms: who is here, chat, setting up voice, and the game Full
Moon.

## Balance imports

Export a whole tab from the Board Box balance workbook as a UTF-8 CSV with the original headings and cell positions.
From the repository root, preview the changes before adding `--apply` to the same command.

```sh
node web/tools/import-balance.mjs General.csv
node web/tools/import-balance.mjs --sheet "Last Card" cards.csv
node web/tools/import-balance.mjs --sheet "Full Moon" moon.csv
node web/tools/import-balance.mjs --sheet "Full Moon online" moon.csv
```

| Sheet argument | Values written |
| --- | --- |
| General (default) | Shared turn speeds, timers, idle timeout and bot delays |
| Last Card | Hand size, penalties, race target and turn cap |
| Home Stretch | Standard and Quick horse counts, bonus roll limit. Both rule sets must agree |
| Street Economy | Starting money, later-seat bonus, salary, rent and buyout multipliers, sale and construction rates, bot reserves |
| Street Presets | Quick and Classic round caps and Classic minutes |
| Five in a Row | Draw limit, bot weights, mistakes and search settings |
| Short Fuse | Hand size, larger deck threshold, Peek count and Pass the Box turns |
| Full Moon | Practice timers and bot delays. Morning and verdict use the same duration |
| Full Moon online | Server phase and bot timers from the Full Moon tab. Both bot delay cells must agree |

Each invocation updates one file. Close unsaved Inspector edits before applying changes. Review the Git diff after import.
The online option edits `web/src/village.ts`. Other options edit Unity assets in `Assets/_Project/ScriptableObjects`.
Only mapped inputs are imported. Keep board content, card lists, role counts, talk choices and computed cells separate.
The importer accepts Vietnamese and English number formatting. Export percentages with the percent sign.
Voice sound goes through Cloudflare Realtime, which forwards it between browsers.

```text
browser ── WebSocket ──> RoomServer (one per room) ── HTTPS, with the key ──> Cloudflare Realtime
   └────────────────────── voice, encrypted WebRTC ─────────────────────────────────┘
```

## Game entry points

Unity opens at `/`. New visitors choose their name and avatar and enter a birth year. Returning players go straight to Home. The game stores the age group only. The six game guides and room controls live in Unity.

| Address | Destination after profile setup |
| --- | --- |
| `/` | Home |
| `/r/KTM482` | Redirect to `/?room=KTM482` and join the room |
| `/?browse` | Browse available rooms |
| `/?create` or `/?create=full-moon` | Create a room, optionally with a game selected |
| `/?quick` | Last Card with three bots |

The Worker serves the generated files in `public/play` internally at the root. Keep that staging directory separate from static files. Old `/play` and `/play/` bookmarks redirect to `/` with their query intact.

Unity derives its IndexedDB path from the page directory. Before the first root mount, `public/profile.js` copies the previous PlayerPrefs record if the destination does not exist. The Worker returns only directory names at `/api/profile-paths`. Forget me clears both preference locations. No preferences go to the server. A different browser, device or origin cannot access that data.

## Try it on this PC

No account needed. A small stand-in replaces Cloudflare Realtime, so sound stays on this PC.

```sh
cd web
npm install
npm start
```

- **The game:** http://127.0.0.1:8787, after **Tools > BaseGame > Build Web** in Unity.
- **Local voice test page:** http://127.0.0.1:8787/voice-test.html. Open it in two tabs with the same room code. Use headphones.
  Only the loopback development server loads `tools/voice-test.html`. It assumes adult testers and stays outside the deployed assets.
- **Unity's Play mode:** start this server before pressing Play. **Online In Editor** in `Assets/_Project/ScriptableObjects/OnlineConfig` is enabled by default. With no local listener, Play starts offline with bots. Restart Play after starting the server. Adult profiles can test public and private rooms and the room list. Untick the option to force offline play. Voice requires a browser.

## Use the real voice service

1. In the Cloudflare dashboard, open **Realtime** and create an SFU app. It gives an App ID and a secret.
2. Copy `.dev.vars.example` to `.dev.vars` and fill in both. Git ignores this file. Never commit the secret.
3. `npm start` now says "Voice goes through Cloudflare".

## Deploy with GitHub Actions

[build-and-deploy.yml](../.github/workflows/build-and-deploy.yml) does everything on GitHub's computers. Nothing is uploaded by hand.

```text
push to main ──> room server tests ───────────────────┐
             └─> game tests ──> Unity web build ──────┴──> deploy ──> check the live site
```

Only `main` starts it, and there is one site, the Worker `boardbox`. A push to any other branch, such as `version/...`, does nothing.

A failed test or check stops it. Changes to documents only do not start it. To start it by hand: **Actions > Build and deploy > Run
workflow**. On a branch other than `main` that tests and builds, but does not deploy.

It needs these secrets, under **Settings > Secrets and variables > Actions** in the GitHub repository:

| Secret | Where it comes from |
|---|---|
| `UNITY_EMAIL`, `UNITY_PASSWORD` | A Unity account with the free Personal licence. It needs a normal password (not only a Google login) and no two-step sign-in. The password must not start with `@` or `-`, or the build tool could print it in the public log |
| `CLOUDFLARE_API_TOKEN` | Cloudflare > My Profile > API Tokens > Create Token > template **Edit Cloudflare Workers** |
| `CLOUDFLARE_ACCOUNT_ID` | Cloudflare > Workers & Pages, in the account details |
| `REALTIME_APP_ID`, `REALTIME_APP_SECRET` | Optional, for voice: the SFU app from above. Without them everything but voice works |

Cloudflare's own GitHub connection cannot build a Unity game. Keep it disconnected, or both will write to the same Worker.

Rebuild with **Tools > BaseGame > Build Web** after switching from the old gzip format. Unity writes hashed Brotli files.
The Worker serves them with native browser decoding, the correct MIME types and an immutable cache for hashed files.
The game page is revalidated so it can select a new build. Staging rejects a first load of 20,000,000 bytes or more.
Run `npm run check-site -- https://address` after staging the same build with `node tools/copy-game.mjs`.
It compares decoded files, checks headers, room links, public policies and the absence of the test harness, then tests chat.

`GUESTS` in `wrangler.jsonc` is `on`: anyone with the address can open a room, without an account (owner, 2026-12-23). When it is `off`, only
players with a Unity sign-in for the project in `UNITY_PROJECT_ID` get in, and the game does not send one yet.

## Files

| File | What it does |
|---|---|
| `src/room.ts` | One room: people, ready, the host and how the role moves on, chat rules, kick and lock, voice setup |
| `src/protocol.ts` | Every message and limit. The game's side is `Core/Online/RoomLink.cs` |
| `src/moon.ts` | The rules of Full Moon, what each player may see, and its bots |
| `src/table.ts` | The other five games: seats, the seed, one order for all moves, and a bot for whoever stops reacting. It knows no rules |
| `src/village.ts` | One game of Full Moon: seats, timers, bots, and who hears whom |
| `src/realtime.ts` | The calls to Cloudflare Realtime |
| `src/budget.ts` | Estimates the month's voice data and stops new voice joins at 90% of the free 1,000 GB |
| `src/auth.ts` | Checks Unity sign-in tokens |
| `src/filter.ts` | English and Vietnamese word filter |
| `public/room-client.js` | The browser's side: connection, chat and voice. The game and the test page share it |
| `tools/local-realtime.mjs` | The stand-in for Cloudflare Realtime |
| `tools/check-site.mjs` | The check to run after a deploy |

## Full Moon

The only game the server runs itself: in a browser, a host could read everyone's role. Each player is sent only what they may
know, and at night chat, speaking rings and voice go from wolf to wolf only. The dead hear and talk to each other.

The host starts it with 5 to 8 players: at least 2 people, and up to 6 bots. A bot plays for somebody who left until they are back. While a
game runs, its state (names, avatars, roles) is stored with the room so it survives a server restart; it is deleted when
the game ends or everyone has left.

Unity has the same rules in C# for practice against bots (`Assets/_Project/Scripts/Rules/FullMoon/`). `test/moon-cases.json` is run
against both, so change the two together.

## The other five games

Every device runs the whole game itself (`Gameplay/Match/BoardMatch.cs`), with the seed and the moves this server sends. The server gives the
moves one order, stores them, and checks who may send them: a player for their own seat, and any device for bots, the clock or somebody whose
time is up, but only when no other move came first. A move that the rules do not allow does nothing, on every device alike.

One device, the *driver*, moves the bots and the clock: the host's, or the next one while the host's page is in the background, where games
stand still. Whoever comes back gets the seed and all moves again. The game is deleted when it ends, when the host stops it, or when every player has left.

## Tests

`npm test` runs the room rules, ready, host and idle players, Full Moon, sign-in and filter, then real voice between Chrome tabs with Chrome's pretend microphone, and
measures the sound that arrives. `npm run check` checks types. Chrome is the default. On Windows with Edge installed, run
`$env:VOICE_BROWSER='msedge'` in PowerShell before `npm test -- --test-concurrency=1`. Set `VOICE_CONCURRENCY=3` to stress
the voice tests side by side. The default runs them individually to reduce interference with timing and audio measurements.

The stand-in is not Cloudflare: its limits, reconnects and strict networks still need a test with a real account, and on phones.

## Known limits

- At nightfall in Full Moon it can take a moment (about 0.1 to 0.3 s) until voices are cut off.
- iPhones ignore volume set by a web page, so there the per-player slider only does on and off.
- Without a TURN key (`TURN_KEY_ID`, `TURN_KEY_SECRET`), voice fails on networks that block direct connections, such as some offices.
- In guest mode, a kicked person can come back as a new guest. With sign-in they stay out for 10 minutes.
