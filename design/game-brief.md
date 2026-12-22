# Game Brief: Board Box

> Status: pre-production (2026-12-22): packages and the web build are set up; nothing playable yet. This brief is
> the short version. The full design is the GDD Google Doc
> ([Board Box](https://docs.google.com/document/d/1S3MKhQxtOp_n55mNr_bdKeu5d_J9O2YHNnrVCoNXj1o/edit)), written
> before anything is built; the numbers will live in a balance sheet (Google Sheet) once a game needs them.

## In your words

A box of classic board and card games played online with friends, in the browser, on a phone or a PC. One player
opens a room and shares its code or link; everyone in the room plays, chats and talks together. No install, no
account, nothing kept after the session.

## Games

| Game | Family | Players | Notes |
|---|---|---|---|
| Card game (name to choose) | Shedding cards, the UNO family (Crazy Eights) | 2 to 8 | House rules as host switches |
| Race game (name to choose) | Ludo, Cờ cá ngựa | 2 to 4 | Cờ cá ngựa rules as an option |
| Property game (name to choose) | The Monopoly family, Cờ tỷ phú | 2 to 6 | Timed mode by default; numbers in the balance sheet |

Rules are free to use; the commercial names, card designs and board art are not. Every game gets its own name and art.

## Platform and tech

- **Web only**, one build for phone and desktop browsers, 2D, English. Deployed to Board Box's own website (not itch.io).
- Unity 6.6, Netcode for GameObjects 2.14 (the room host's tab is the authority), Multiplayer Services 2.6
  (Sessions: room code, player list, host migration) over Relay with secure WebSockets, anonymous Unity
  Authentication (one profile per tab), Vivox 16.13 for voice, text chat over the game's own connection.
- Web build: **Tools > BaseGame > Build Web** or `commands.build` in `project.yaml`, to `Builds/Web`.

## Pillars

- Seconds to the table: a link or code goes straight to the room.
- Together, not alone: chat and voice in every game, free.
- Familiar rules, house rules as options.
- Phone first.

## Out of scope

Accounts, saves across devices, video calls, native mobile apps, itch.io.

## Build order

1. **0.0.1 Foundation:** web build, home screen, create and join a room, room screen, text chat, a voice test on
   real phones, first deploy to the website. Checklist: `production/todo-0.0.1.md`.
2. **0.0.2:** the card game.
3. **0.0.3:** the race game.
4. **0.0.4:** the property game, with its balance sheet.
5. **0.1:** polish and public launch.
