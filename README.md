# Board Box

Classic board and card games to play with friends, in the browser, on a phone or a PC. One player opens a room and shares its
code or link; everyone in it plays, chats and talks together. No install, no account, and nothing is kept after the session.

![Board Box's first screen with its six games](docs/images/home.png)

## The games

| | | |
|---|---|---|
| ![Last Card](docs/images/last-card.png) | ![Home Stretch](docs/images/home-stretch.png) | ![Billion Street](docs/images/billion-street.png) |
| **Last Card**, 2 to 8 players, 5 to 15 min. Match the top card by colour, number or symbol, and be the first with no cards. Call "Last card!" before somebody catches you. | **Home Stretch**, 2 to 4 players. Roll the die and race your horses home, with International or Vietnamese (cờ cá ngựa) rules. | **Billion Street**, 2 to 4 players. Buy cities on a journey through Vietnam, build landmarks and collect rent. |
| ![Five in a Row](docs/images/five-in-a-row.png) | ![Short Fuse](docs/images/short-fuse.png) | ![Full Moon](docs/images/full-moon.png) |
| **Five in a Row** (cờ caro), 2 play and up to 6 queue. The first line of five wins. Three bot levels. | **Short Fuse**, 2 to 6 players. Draw cards and don't get the firecracker, unless you hold a bucket of water. The last one in wins. | **Full Moon** (ma sói), 5 to 8 players. Wolves hunt at night; by day the village talks and votes somebody out. |

The names, cards and boards are our own.

## Status

In development, version 0.0.1. Not online yet: the first deploy is the next step.

| Part | State |
|---|---|
| All six games against bots | Working, with animations and turn timers. No sounds yet |
| Full Moon with other people | Working through the room server. Tried with simulated players, not yet with real ones |
| The other five games with other people | Not built yet: friends can share the room, chat and talk, but each plays against bots |
| Billion Street trades and auctions | The rules are built and tested; the screens are not |
| Rooms, text chat, quick chat, emotes | Working on one PC |
| Group voice | Working on one PC in Chrome. Not tried on phones or on the real Cloudflare service |
| Phones | Every screen fits, upright too, checked at phone sizes in Chrome. Not tried on a real phone, in Safari or in Firefox |
| How to play, Privacy and Terms pages | Not written yet |

What comes next is in the [task list](production/todo-0.0.1.md), and what changed is in the [changelog](CHANGELOG.md).

## Features

- **Bots** fill empty seats and take over for a player who drops out of Full Moon. **Play now** starts Last Card at once.
- **Chat and voice** are our own: text, quick phrases, emotes and a group call, with mute, volume per player and push to talk.
  An English and Vietnamese word filter and a rate limit keep it friendly.
- **Child safety:** the birth year is asked once before free chat or voice, and never saved or sent. Under 13 gets quick
  phrases and emotes only.
- **Secret roles stay secret:** Full Moon runs on the server, which sends each player only what they may know. By night only the
  wolves hear and read each other.
- **Any screen:** phones both ways up, tablets, laptops and ultrawide. Touch, mouse, keyboard and gamepad.
- **Comfort:** Reduce motion, an Interface size setting, and shapes as well as colours on cards.
- **Remembered on your device only:** nickname, avatar and settings. **Forget me** in Settings clears them.

### Keys

| Key | What it does |
|---|---|
| Space or Enter | Roll, confirm or end the turn |
| Arrow keys, then Enter | Choose a square or tile |
| 1 to 9 | Play a card or pick a choice |
| D, L, C | Draw, call Last card, catch somebody who forgot |
| Hold V | Talk |
| Esc | Close or go back |

## How it works

```text
browser (Unity WebGL) ── WebSocket ──> room server, one per room ── HTTPS ──> Cloudflare Realtime
   └─────────────────────── voice, encrypted WebRTC ───────────────────────────────────┘
```

- **Game:** Unity 6.6 (6000.6.6f1), C#, UI Toolkit, built for WebGL 2. The rules are plain C# without Unity, so tests and bots can
  play thousands of games quickly. One bootstrapper starts and updates every system in order. Numbers live in ScriptableObjects.
- **Room server:** one Cloudflare Worker in TypeScript serves the website and runs each room as a Durable Object: who is here,
  chat, kick and lock, voice setup, and the whole game of Full Moon.
- **Voice:** the browser sends its voice once over WebRTC, and Cloudflare Realtime forwards it to the others.
- **Planned for the other games:** Unity Multiplayer Services rooms over Relay, with the host's browser running the rules.

| Folder | What is in it |
|---|---|
| `Assets/_Project/Scripts/Rules/` | The rules and bots of the six games, without Unity |
| `Assets/_Project/Scripts/Runtime/` | Services, matches, online connection and screens |
| `Assets/_Project/UI/`, `ScriptableObjects/` | Layouts, styles, icons and fonts; the numbers of each game |
| `Assets/_Project/Tests/EditMode/` | The game's automatic tests |
| `web/` | The website and room server, with its own [README](web/README.md) |
| `design/`, `docs/`, `production/` | Design, guides, tasks and screenshots |

## Run it on your PC

You need [Unity 6000.6.6f1](https://unity.com/releases/editor/archive) with Web Build Support, [Git LFS](https://git-lfs.com/)
and [Node.js](https://nodejs.org/) for the website part.

```sh
git lfs install
git clone https://github.com/DinHill/BoardBox.git
```

- **In Unity:** open the folder as a project, press **Play** and pick a game. You play against bots.
- **In a browser, with rooms, chat and voice:** in Unity choose **Tools > BaseGame > Build Web**, then:

  ```sh
  cd web
  npm install
  npm start
  ```

  Open http://127.0.0.1:8787 in two windows and join the same room. No Cloudflare account is needed: a stand-in on your PC
  carries the voice.

## Tests

| What | How |
|---|---|
| Game rules, bots, matches, layout at many window sizes (1,067 tests) | Unity's **Test Runner**, EditMode |
| Room server, Full Moon, real voice between browser tabs (54 tests) | `npm test` in `web/`, needs Chrome |
| Types of the server code | `npm run check` in `web/` |
| A site after a deploy | `npm run check-site -- https://address` in `web/` |

Full Moon's rules exist twice, in C# and TypeScript, and both run the same test cases.

## Deployment

The site is one Cloudflare Worker with the game's files, about 20 MB. From `web/`, after a web build in Unity:

1. `npx wrangler login`, once per PC.
2. For voice: create an SFU app under **Realtime** in the Cloudflare dashboard, then store its two values with
   `npx wrangler secret put REALTIME_APP_ID` and `npx wrangler secret put REALTIME_APP_SECRET`. Without them everything but
   voice works. Never put them in a file that is committed.
3. Decide who may enter rooms: `GUESTS` in `web/wrangler.jsonc`. When it is `off`, only players with a Unity sign-in get in, which
   the game does not send yet.
4. `npm run deploy`, then `npm run check-site -- https://address`.

More about the server and its limits is in [web/README.md](web/README.md).

## Documents

- [Game brief](design/game-brief.md): the short version of the design, with links to the full design document
- [Tasks for 0.0.1](production/todo-0.0.1.md) and the [changelog](CHANGELOG.md)
- [Unity guide](docs/unity-guide.md): the code structure and workflow

`main` is the stable branch. Work happens on version branches such as `version/0.0.1` and is merged back.

## License and credits

[MIT](LICENSE) © 2026 DinHill.

- Avatars and emotes: [Noto Emoji](https://github.com/googlefonts/noto-emoji). Icons: [Phosphor](https://phosphoricons.com/). Fonts:
  Baloo 2 and Nunito, under the SIL Open Font License. Each license file sits next to its files in `Assets/_Project/UI/`.
- The `.claude/` tooling is MIT © 2026 Donchitos; see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
