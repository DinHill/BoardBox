# Board Box

Classic board and card games to play online with friends, in the browser, on a phone or a PC. One player opens a room and
shares its code; everyone in it plays, chats and talks together. No install and no account.

Six games: **Last Card** (a card game for 2 to 8), **Home Stretch** (a race game for 2 to 4), **Billion Street** (a property
game for 2 to 4), **Five in a Row** (cờ caro, 2 play and the others queue), **Short Fuse** (a card game with firecrackers for 2
to 6) and **Full Moon** (find the wolves, for 5 to 8).

![The Billion Street board](production/qa/evidence/billion-street-board-1920x1080.png)

## Status

In development (0.0.1). All six games can be played against bots. Full Moon can also be played with other people, on a local
server so far. Playing the other five online is not built yet.

| Part | State |
|---|---|
| Last Card, Home Stretch, Billion Street | Playable against bots, with animated cards, horses and coins; no sounds yet, and no trade or auction screens |
| Five in a Row, Short Fuse | Playable against bots; no sounds yet |
| Full Moon | Playable against bots, and with 5 to 8 people through the room server; no sounds yet |
| Home, name, room, settings and results screens | Built, with sample data for other people; fits any window size. Name, avatar and settings are remembered on the device |
| Text chat, quick chat, emotes, age question | Working on one PC |
| Group voice | Working on one PC in Chrome; not tried on phones or the real Cloudflare service |
| UI colours and style | Game night style chosen and used in the draft |
| Website | Loading page, room links and security headers work on one PC; not deployed |
| Online rooms | Not started |

## How it works

- **Game:** Unity 6.6 (6000.6.6f1), WebGL, UI Toolkit, C#. One bootstrapper starts and updates every system in order.
- **Chat and voice:** our own system in [web/](web/README.md). Each room is a small server on Cloudflare (a Durable Object)
  that runs chat and sets up the call. The browser sends voice over WebRTC, and Cloudflare Realtime forwards it.
- **Multiplayer (planned):** Unity Multiplayer Services rooms over Relay; the host's browser runs the rules.

## Run it on your PC

You need Unity 6000.6.6f1 through Unity Hub, Git LFS, and Node.js for the website part.

- **In Unity:** open the project and press Play, then pick a game to play against bots. Rooms, chat and voice use sample data.
- **In a browser, with chat and voice:** build with **Tools > BaseGame > Build Web**, then:

  ```sh
  cd web
  npm install
  npm start
  ```

  Open http://127.0.0.1:8787 in two windows and join the same room code.
- **Tests:** the EditMode tests in Unity's Test Runner, and `npm test` in `web/` (needs Chrome).

## Documents

- [Game brief](design/game-brief.md): the short version of the design, with links to the full design document
- [Tasks for 0.0.1](production/todo-0.0.1.md) and the [changelog](CHANGELOG.md)
- [Unity guide](docs/unity-guide.md): the workflow and code structure, from the BaseGameUnity template

## License

[MIT](LICENSE) © 2026 DinHill. The `.claude/` tooling is MIT © 2026 Donchitos; see
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
