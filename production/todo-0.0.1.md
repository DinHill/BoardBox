# Board Box 0.0.1: Foundation

Status: [ ] to do, [~] in progress, [x] done. Current work is on `polishing` against design doc v1.18, tabs
Implementation plan (0.0.1), Technology, Rooms and social, Style guide, Next games (Five in a Row).

**Current scope (2026-12-27)**

Board Box is a free, noncommercial portfolio demo. Focus on bugs, game feel, technical issues and the Unity entry flow in section 5.
Manual testing is complete. Public release preparation is out of scope.
The separate portfolio website will cover the project showcase and how Board Box was built.

## 1. Setup
- [x] Research: networking, hosting, voice, rooms on the web, the three games (2026-12-22)
- [x] Packages: Netcode for GameObjects 2.14.0, Multiplayer Services 2.6.0, Authentication 3.9.1,
      Multiplayer Play Mode 3.0.0 (built into 6.6), Multiplayer Tools 2.2.13, 2D Sprite; unused 3D modules removed
      (owner, 2026-12-22). Headless import and compile clean
- [x] Web build script: `WebBuild` (Tools > BaseGame > Build Web), `commands.build` targets Web, product name Board Box
- [x] Chat and voice: our own room server and voice client on Cloudflare, self-hosted LiveKit as the fallback (owner,
      2026-12-22; replaces the LiveKit Cloud and Agora choice). Vivox package and its settings file removed; Unity re-resolves packages on the next Editor focus
- [x] Design doc v1.0, v1.1, then v1.2 (eight tabs) and the balance sheet in English with starter values (2026-12-22)
- [x] `BaseGame.Rules` assembly (no engine references) and its test reference (2026-12-22)
- [ ] Localization package
- [~] `WebBuild` uses Brotli, hashed names, native decompression, data caching and IL2CPP size (2026-12-26).
      Verify a fresh Unity build, threading, external symbols, Wasm target, memory growth and stripping.
- [x] Custom page template (`Assets/WebGLTemplates/BoardBox`): full window, logo, progress bar, error message with Try again,
      at most 2 dots a pixel on phones. `/r/CODE` redirects to `/?room=CODE`, so saved names stay under one address (2026-12-23)
- [~] First web build runs in a local browser (2026-12-22, `npm start` in `web/`); Windows test build not tried

## 2. UI draft, checked in Unity (built)
- [x] Theme (`UI/Themes/BoardBox.tss`, `UI/Styles/`) with the Style guide tokens; fonts with Vietnamese characters
- [x] The interface fits any window (`ScreenFit`): phones both ways up, tablets, laptops, desktops, ultrawide; Interface size
- [x] Safe area: no button, card or text leaves it or covers another (`UiLayoutTests`; every screen also checked at 18
      window sizes, 2026-12-22)
- [x] Components: buttons, inputs, code input, toggles, sliders, seat plate, toasts, dialogs, side panel, timer ring
- [x] Table background. The Turn your phone screen is gone: the game now also works upright
- [x] Clickable draft of every screen with sample data: Unity Home, name, room, chat and
      voice panel, settings, results
- [x] Last Card table: hand, piles, seats, turn timer. Card and seat sizes come from the free space (`TableLayout`), up to
      230 in hand and 240 on the pile
- [x] Fake `IRoomLink` with sample chat messages and speaking players (sample friends and their messages removed 2026-12-23: Play mode has you and bots)
- [x] UI colour and style: four styles drawn and compared, owner picked Game night (2026-12-22); Style guide and draft
      updated; the owner approved the style and colours (2026-12-22)
- [x] Layout rebuilt after the owner's check (2026-12-22): top bar in its own strip, Start in the game panel, your hand and
      buttons together in the middle, chat beside or sliding over the screen. Screenshots: `production/qa/evidence/layout-*.png`
- [x] Polish pass (owner, 2026-12-23): name, avatar and settings remembered on the device (`Core/Device/`), new cards, boards and
      covers drawn in code, movement and effects in all three games, results moment, Reduce motion follows the device.
      Screenshots: `production/qa/evidence/polish-*.png`
- [x] How to play on Home, in the room and behind a ? at the table, and one line under every house rule. Tests: `GuideTests`.
      Screenshots: `production/qa/evidence/guide-*.png` (2026-12-25)
- [x] Privacy and Terms pages linked from the loading screen and web Settings (2026-12-26)
- [ ] Owner checks the new layout in the Game view, before the rooms (section 5) start

## 2b. The three games against bots, before the rooms (owner, 2026-12-22)
Rules engines in `Scripts/Rules/`, one match class per game for timers and bots in `Scripts/Runtime/Gameplay/`, numbers in
`ScriptableObjects/`. Design doc tabs: Last Card, Home Stretch, Billion Street.
- [x] Last Card: every rule and house rule, bots, turn timers with safe moves, points race; table with stacking, challenge,
      Catch, swap and score questions (2026-12-22). Tests: `LastCardRulesTests`, `LastCardMatchTests`. Screenshots:
      `production/qa/evidence/last-card-*.png`
- [x] Last Card: dragging a card to the pile, dealing and flying cards (2026-12-23)
- [x] Last Card: sounds (2026-12-25)
- [x] Home Stretch: International and Vietnamese rules, 2 or 4 horses, extra-roll options, bots, move by itself, turn timer;
      board, horse bar and die at every window size (2026-12-22). Tests: `HomeStretchRulesTests`, `HomeStretchMatchTests`.
      Screenshots: `production/qa/evidence/home-stretch-*.png`
- [x] Billion Street: the 32-tile board, buying, building, buyouts, corners, 15 Chance cards, raising money, instant wins and
      caps, Quick and Classic, bots, turn timer with reserve (2026-12-22). Tests: `BillionStreetRulesTests`,
      `BillionStreetMatchTests`. Screenshots: `production/qa/evidence/billion-street-*.png`
- [x] Home Stretch shows the last ten rolls per player on tap and previews a legal horse path on hover (2026-12-26)
- [x] Billion Street: flying coins and counting money (2026-12-23)
- [x] Billion Street has Classic trade offers and responses, auctions, and room switches for trades, auctions and buyouts (2026-12-26)
      See the [balance recommendations](qa/balance-review-polishing-2026-12-26.md) for pending owner decisions.
- [x] Automatic test: 621 EditMode tests pass; about 180,000 bot-only games finished with none stuck (2026-12-22). Results:
      the balance sheet's Auto test tab
- [ ] Owner decides: 2 horses by default in 3-player Vietnamese games (4 horses favour one seat, 41% to 25%); a Last Card round
      stops at 250 turns instead of 400
- [ ] Playtest: Classic Billion Street with 4 players knocks somebody out in almost every game, who then waits about 11 rounds
- [ ] Owner plays the three games in Unity
- [x] General balance CSV preview and atomic import. See [P5 notes](qa/p5-2026-12-27.md). Game-specific tabs remain manual.

## 2c. Three new games (owner, 2026-12-23: build all three now)
Design doc tab: Next games. Rules in `Scripts/Rules/`, matches in `Scripts/Runtime/Gameplay/`, numbers in `ScriptableObjects/`.
- [x] Five in a Row: rules, 20 s a move, first to 1, 2 or 3 wins, winner stays on, Easy, Normal and Hard bots; chequered paper with
      preview tap, pinch or Ctrl and wheel to zoom, arrow keys and Enter. Tests: `FiveInARowRulesTests`, `FiveInARowMatchTests`
- [x] Short Fuse: rules, No Way window, ghosts, bots, screen. Tests: `ShortFuseRulesTests`, `ShortFuseMatchTests`
- [x] Full Moon on the room server: rules, secret roles, private chat and voice, bots, seats kept. Tests: `web/test/moon*.mjs`
- [x] Full Moon in Unity: practice against bots, online screen, chat marks for wolves and ghosts. Tests: `FullMoonRulesTests` (the
      server's cases too), `PracticeVillageTests`, `RoomLinkTests`
- [x] Full Moon played once from start to end by Unity and four simulated people on the local server (2026-12-23)
- [x] Home and game picker for six games. Screenshots: `production/qa/evidence/{five-in-a-row,short-fuse,full-moon,home-six}*.png`
- [x] Deep check of all six games, rules and interface; problems fixed (2026-12-23)
- [x] A How to play page for each game: the ? at the table glows the first time, nothing opens by itself (2026-12-25)
- [ ] Owner decides: when time runs out in Five in a Row, place the square the player was pointing at instead of a bot's move
- [ ] Owner plays the three new games
- [ ] Full Moon with 5 to 8 real people, with voice
- [x] Balance sheet tabs for Five in a Row, Short Fuse and Full Moon (confirmed 2026-12-26)
- [x] Five in a Row and Short Fuse played online (2026-12-23, see section 5)
- [ ] Five in a Row, later: the Swap2 opening (X won all 200 games between Hard bots)
- [x] Sounds for all three (2026-12-25)

## 3. Core services
- [ ] SettingsService, WebBridgeService, AuthService (one profile per tab), AudioService, TweenService, UIService
- [~] Settings screen: voice volume, Reduce motion, Interface size, vibration and Forget me work and are saved (2026-12-23).
      The version number shows. Sound and music sliders work (2026-12-25)
- [x] P2 settings diagnostics show FPS and Unity memory, plus browser room ping, traffic and voice packet loss when available.

## 4. Voice
- [x] The owner confirmed gameplay, voice and chat with a friend. Manual testing is complete for this demo.
- [x] Cloudflare Realtime voice with a Durable Object per room and a local test page in `web/tools/voice-test.html`.
- [x] Unity side: `RoomBridge.jslib`, `IVoiceService`, `IRoomLink` (.NET WebSocket in the Editor), `NullVoice`
- [x] Guests play without Unity sign-in. The room server uses the age group flag to restrict typed chat and voice.
      New voice joins stop at 90% of the monthly traffic budget.

## 5. Rooms
- [x] Home features six paintings, a fixed stage, subtle motion and a reduced-motion mode.
      [Desktop WebGL checks](qa/home-webgl.md) cover regular and rapid changes. Physical phone testing remains open.
- [x] P6 replaces the P3 web lobby with Unity Home. The first visit asks for a name, avatar and birth year.
      Home offers six games, guides, Create room, Join with code, Browse rooms and Play now.
      The browser migrates existing Unity preferences on the same origin. Tests live in `web/test/landing.test.mjs`.
- [x] All five other games with friends, through our own room server instead of Netcode and Relay (owner, 2026-12-23: "make sure all
      games are playable with my friend too"). Tests: `web/test/table.test.mjs`, `OnlineTableTests` (several devices, slow messages, sleeping
      host, leaving and coming back)
- [x] First step after loading, once per device: avatar, name and birth year together, then the games or the friend's room (owner, 2026-12-23)
- [x] Full Moon from 2 people, with bots up to 5 players or more
- [x] Hosts control game settings, bots and Start. Players can move to empty seats in the lobby.
- [x] P2 room checks enforce six-character codes and ten spectators. The lobby shows the waiting order,
      seats waiting players when space opens and notifies players when they start watching or playing.
      Browsers can warn before leaving a room after the player interacts with the page.
- [x] Owner confirmed manual testing complete (2026-12-27), including multiplayer, voice and chat with a friend.
- [x] Room screen: seats, host start, kick, lock, turn speed, game picker, people who only watch
- [x] Dropped players: a bot plays after 8 s, refresh back into the seat, newest tab wins, resume after background
- [x] The host leaves or hides the page: the next player's device looks after bots and timers, and the room has a new host
- [x] Room comfort (owner, 2026-12-24): a bot for idle players, Ready, Make host, Host away? and a QR code in Invite. Numbers: `LIMITS` in
      `web/src/protocol.ts` and `MatchTiming.asset`. Tests: `web/test/comfort.test.mjs`, `RoomComfortTests`. Screenshots:
      `production/qa/evidence/comfort-*.png` (2026-12-25)
- [x] Removed the unused Netcode, Multiplayer Services, Authentication, Multiplayer Tools and Play Mode dependencies.
- [x] Room discovery has a creation choice, Browse rooms, manual refresh and server checks when selecting a row.
- [x] Last Card and Short Fuse exclude spectators from replay. Seated friends still share a deterministic deal.
- [~] Added seat and spectator errors alongside connection recovery. Reconcile the full error table during the GDD update.

## 6. Chat and safety
- [x] Text chat through the room server, quick chat phrases and emotes, English and Vietnamese profanity lists,
      rate limit
- [x] Birth-year question before free text or voice; under 13 quick chat only
- [x] Voice controls: Join voice, mute self, per-player volume, mute a player for me, speaking ring, Tap to hear
- [x] Chat and voice at the table (owner, 2026-12-23): chat closed until opened, speech bubbles, reactions button, voice button with
      words and a leave button, T and Esc. Tests: `TouchAndTalkTests`. Screenshots: `production/qa/evidence/talk-*.png`
- [x] Web text fields use native inputs with composition handling in `PageFields.jslib`.

## 7. Website
- [x] Cloudflare serves Unity at `/`. Old `/play/` URLs preserve their query. Invites bypass Home after profile setup.
      CSP and Permissions-Policy are in `web/public/_headers`. Hashed Brotli files use immutable caching.
- [x] GitHub Actions workflow in `.github/workflows/build-and-deploy.yml`. The preview build, deployment and site check passed on 2026-12-23.
- [x] Site check script, `npm run check-site -- https://address`: SHA-256 of each build file, headers, room links, two people chat;
      passes on the local server, and `wrangler deploy --dry-run` packs the site (2026-12-23)
- [x] Guests may enter rooms on the deployed site, without an account (owner, 2026-12-23)
- [x] First deploy to the free Cloudflare address (preview site), by the pipeline, which also runs the site check (2026-12-23)
- [x] Updated Privacy and Terms for the free portfolio demo on 2026-12-27, including voice, chat, room visibility, age limits and data retention.

## Archived release notes

Public release preparation was removed from scope on 2026-12-27. The former launch checklist covered Unity Cloud setup,
name and patent review, device sign-off, live performance measurements, CI evidence, release notes, the final merge to
`main` and Cloudflare Worker cleanup. These are no longer milestones for the demo.

The first merge to `main` was on 2026-12-23. Earlier checks confirmed seat recovery, tab takeover and host departure.
The 2026-12-26 Edge cold load measured 17.27 MB with the existing Brotli build.
