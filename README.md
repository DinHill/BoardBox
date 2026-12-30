# Board Box

Classic board and card games to play with friends, in the browser, on a phone or a PC. One player opens a room and shares its
code or link and everyone can play together. No install or account required. The browser remembers your profile and settings.
Read the [privacy notice](web/public/privacy.html) and [terms of play](web/public/terms.html) for details.

## Trailer

https://github.com/user-attachments/assets/e559137d-ac83-4103-abb9-65854baf8d74

## The games

Select a screenshot to see the full WebGL table.

| | | |
|---|---|---|
| [![Last Card](docs/images/last-card.png)](docs/images/last-card.png) | [![Home Stretch](docs/images/home-stretch.png)](docs/images/home-stretch.png) | [![Billion Street](docs/images/billion-street.png)](docs/images/billion-street.png) |
| **Last Card**, 2 to 8 players, 5 to 15 min. Match the top card by colour, number or symbol, and be the first with no cards. Call "Last card!" before somebody catches you. | **Home Stretch**, 2 to 4 players. Roll the die and race your horses home, with International or Vietnamese (cờ cá ngựa) rules. | **Billion Street**, 2 to 4 players. Buy cities on a journey through Vietnam, build landmarks and collect rent. |
| [![Five in a Row](docs/images/five-in-a-row.png)](docs/images/five-in-a-row.png) | [![Short Fuse](docs/images/short-fuse.png)](docs/images/short-fuse.png) | [![Full Moon](docs/images/full-moon.png)](docs/images/full-moon.png) |
| **Five in a Row** (cờ caro), 2 play and up to 6 queue. The first line of five wins. Three bot levels. | **Short Fuse**, 2 to 6 players. Draw cards and don't get the firecracker, unless you hold a bucket of water. The last one in wins. | **Full Moon** (ma sói), 5 to 8 players. Wolves hunt at night; by day the village talks and votes somebody out. |

The names, cards and boards are our own.

## Status

Board Box 0.0.1 is a free portfolio demo. The owner has tested multiplayer, chat and voice with a friend.

## Starting a game

![Board Box's first screen with its six games](docs/images/home.png)

Open `/` to load Unity. On your first visit, choose an avatar, enter your name and give your birth year. Only the age group is saved. Returning players go straight to Home.

Home opens on Full Moon. Use the arrows or select a game tile to change the scenery behind the curtains. Turn on **Reduce motion** in Settings to stop the animations and switch scenes instantly. [See the portrait layout](docs/images/home-phone.png).

**Create room** uses the featured game. Select its highlighted tile again to find rooms for that game, or create one if browsing is unavailable. **Browse rooms** shows the full list for eligible players. **Play vs bots** starts the featured game. **How to play** opens its rules.

When public rooms are available, **Create room** starts with **Private** selected. Choose **Public** to list the room, then confirm. Hosts can change **Room access** later. To switch games, select **Change**, preview a game and confirm with **Switch game**. Select **Add bot** on an empty seat to fill it. **Start** begins the game.

A friend's `/r/ABC234` link opens the room directly after any required profile setup. **Join with code** also accepts pasted invite links. Older `/play/` links keep their room or game selection when redirected to the root. Saved preferences carry over in the same browser on the same origin.

| Part | State |
|---|---|
| All six games against bots | Working, with animations, turn timers, sounds and quiet music |
| All six games with friends | Working through the room server, from 2 people, with bots in the empty seats. Multiplayer checked with a friend |
| Billion Street trades and auctions | Players can offer trades and bid in timed auctions |
| Rooms, chat and voice | The owner checked multiplayer, chat and voice with a friend |
| Phones and PCs | The owner confirmed testing on both. See the [desktop measurements](production/qa/home-webgl.md) for recorded performance data |
| Five in a Row | Hosts can enable Swap2. A player can take either side or extend the opening by two marks |
| How to play | A one-screen guide for each game, on the first screen, in the room and behind the ? at the table |
| Privacy and Terms pages | Available from the loading screen and Settings in the web build |

What comes next is in the [task list](production/todo-0.0.1.md), and what changed is in the [changelog](CHANGELOG.md).

## Features

- **Play together:** the host picks the game, the settings and the bots, and everyone in the room sees them and starts at the same
  time. Whoever refreshes the page or loses the connection comes back to their seat, and people who come late can watch.
- **Bots** fill empty seats and take over for a player who drops out or stops reacting, until they are back. Practice uses one opponent in Five in a Row, enough bots for the selected Full Moon deck, and three bots in other games.
- **Chat and voice** are our own: text, quick phrases, emotes and a group call, with mute, volume per player and push to talk.
  At the table chat stays closed: what people say pops up next to their name, and reactions are one tap away.
  An English and Vietnamese word filter and a rate limit keep it friendly.
- **Child safety:** the birth year is asked once, with the name and avatar before the first game, and never saved or sent. Under 13 gets quick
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
- **Games with friends:** every browser plays the same game with the same shuffled cards and dice, and the room server puts
  all moves in one order. One player's browser moves the bots and the clock, and another takes over when that page goes to the background.
  The server knows no rules except Full Moon's. The other side of that: in Last Card and Short Fuse, somebody with programming tools could look up the
  other hands in their own browser. The roles in Full Moon never leave the server.
- **Voice:** the browser sends its voice once over WebRTC, and Cloudflare Realtime forwards it to the others.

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

- **In Unity:** press **Play** to play against bots. To test the browser's room flow, run `npm install` and `npm start` in `web/` before entering Play mode. The Editor uses the local server on port 8787 when available. Adult profiles can browse rooms and choose public or private creation. Voice requires a browser.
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
| Game rules, bots, matches, layout at many window sizes (1,210 tests) | Unity's **Test Runner**, EditMode |
| Room server, Full Moon, site, packaging and voice (81 tests) | `npm test -- --test-concurrency=1` in `web/`, needs Chrome or [Edge](web/README.md#tests) |
| Types of the server code | `npm run check` in `web/` |
| A site after a deploy | `npm run check-site -- https://address` in `web/` |

Full Moon's rules exist twice, in C# and TypeScript, and both run the same test cases.

## Deployment

GitHub Actions does it all: a code push to `main` runs the tests, builds the game with Unity, puts it on Cloudflare and checks the site.
Documentation and screenshot updates skip automatic deployment. To deploy those changes, run **Build and deploy** manually on `main`. The secrets it needs are listed in
[web/README.md](web/README.md#deploy-with-github-actions).

## Documents

- [Game design document](https://docs.google.com/document/d/1S3MKhQxtOp_n55mNr_bdKeu5d_J9O2YHNnrVCoNXj1o/edit) and [balance workbook](https://docs.google.com/spreadsheets/d/1WwGUAcp9YXZxveqWNv1slYzMantNIJMNrO9zrcPTyQQ/edit#gid=123025) with the starting seats and bots for all six games

- [Game brief](design/game-brief.md): the short version of the design, with links to the full design document
- [Tasks for 0.0.1](production/todo-0.0.1.md) and the [changelog](CHANGELOG.md)
- [Unity guide](docs/unity-guide.md): the code structure and workflow

`main` is the stable branch. Work happens on version branches such as `version/0.0.1` and is merged back.

## License and credits

[MIT](LICENSE) © 2026 DinHill.

- Avatars and emotes: [Noto Emoji](https://github.com/googlefonts/noto-emoji). Icons: [Phosphor](https://phosphoricons.com/). Fonts:
  Baloo 2 and Nunito, under the SIL Open Font License. Each license file sits next to its files in `Assets/_Project/UI/`.
- Sounds and music: our own, made by [tools/audio/make_sounds.py](tools/audio/make_sounds.py). No recordings or samples.
- The `.claude/` tooling is MIT © 2026 Donchitos; see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
