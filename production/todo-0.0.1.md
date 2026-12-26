# Board Box 0.0.1: Foundation

Status: [ ] to do, [~] in progress, [x] done. Current work is on `polishing` against design doc v1.15, tabs
Implementation plan (0.0.1), Technology, Rooms and social, Style guide, Next games (Five in a Row).

Goal: a room on the real website that people on phones and computers can join, chat and talk in, built on the
final architecture. Voice on phones and host migration are proven or replaced here.

**Order changed (owner, 2026-12-22):** the game is built in Unity next, phone tests wait for the first deploy. The UI draft, chat
and voice are built (sections 2, 4 and 6), and all three games play against bots (section 2b). The UI style is Game night. Section 2c
(three new games) is built too. Next are sections 3, 5 and 7 here.

## 1. Setup
- [x] Research: networking, hosting, voice, rooms on the web, the three games (2026-12-22)
- [x] Packages: Netcode for GameObjects 2.14.0, Multiplayer Services 2.6.0, Authentication 3.9.1,
      Multiplayer Play Mode 3.0.0 (built into 6.6), Multiplayer Tools 2.2.13, 2D Sprite; unused 3D modules removed
      (owner, 2026-12-22). Headless import and compile clean
- [x] Web build script: `WebBuild` (Tools > BaseGame > Build Web), `commands.build` targets Web, product name Board Box
- [x] Chat and voice: our own room server and voice client on Cloudflare, self-hosted LiveKit as the fallback (owner,
      2026-12-22; replaces the LiveKit Cloud and Agora choice). Vivox package and its settings file removed; Unity re-resolves packages on the next Editor focus
- [x] Design doc v1.0, v1.1, then v1.2 (eight tabs) and the balance sheet in English with starter values (2026-12-22)
- [ ] Owner: link the project to a Unity Cloud project (Edit > Project Settings > Services); development and
      production environments; Authentication and Multiplayer Services with Relay on
- [x] `BaseGame.Rules` assembly (no engine references) and its test reference (2026-12-22)
- [ ] Localization package
- [~] `WebBuild` uses Brotli, hashed names, native decompression, data caching and IL2CPP size (2026-12-26).
      Verify a fresh Unity build, threading, external symbols, Wasm target, memory growth and stripping.
- [x] Custom page template (`Assets/WebGLTemplates/BoardBox`): full window, logo, progress bar, error message with Try again,
      at most 2 dots a pixel on phones. `/r/CODE` redirects to `/play/?room=CODE`, so saved names stay under one address (2026-12-23)
- [~] First web build runs in a local browser (2026-12-22, `npm start` in `web/`); Windows test build not tried

## 2. UI draft, checked in Unity (built)
- [x] Theme (`UI/Themes/BoardBox.tss`, `UI/Styles/`) with the Style guide tokens; fonts with Vietnamese characters
- [x] The interface fits any window (`ScreenFit`): phones both ways up, tablets, laptops, desktops, ultrawide; Interface size
- [x] Safe area: no button, card or text leaves it or covers another (`UiLayoutTests`; every screen also checked at 18
      window sizes, 2026-12-22)
- [ ] Safe area on a real phone with a notch (first deploy)
- [x] Components: buttons, inputs, code input, toggles, sliders, seat plate, toasts, dialogs, side panel, timer ring
- [x] Table background. The Turn your phone screen is gone: the game now also works upright
- [x] Clickable draft of every screen with sample data: home (stand-in for the web landing page), name, room, chat and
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
- [ ] Balance sheet importer (the numbers are typed into the assets by hand until then)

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
- [ ] Names, and for Short Fuse patents, checked by a lawyer before the launch

## 3. Core services
- [ ] SettingsService, WebBridgeService, AuthService (one profile per tab), AudioService, TweenService, UIService
- [~] Settings screen: voice volume, Reduce motion, Interface size, vibration and Forget me work and are saved (2026-12-23).
      The version number shows. Sound and music sliders work (2026-12-25)
- [ ] Stats panel: frame rate, ping, data per second, memory, voice quality

## 4. Voice (built; phone tests at the first deploy)
- [ ] Owner: free Cloudflare account; check whether Realtime asks for a card
- [~] Local-only test page (`web/tools/voice-test.html`) and room server (`web/`), one Durable Object per room. Works on this PC
      with a local stand-in for Cloudflare Realtime; not yet run against the real service (needs the account)
- [ ] Try it on iPhone Safari (iOS 26 and 27), Android Chrome, desktop Chrome, Firefox and Safari, over HTTPS: join,
      mute, speaker vs earpiece, echo, phone locked and back, an incoming call, 8 people
- [ ] Decision recorded in `production/qa/`: keep our own voice or switch to self-hosted LiveKit
- [x] Unity side: `RoomBridge.jslib`, `IVoiceService`, `IRoomLink` (.NET WebSocket in the Editor), `NullVoice`
- [~] Room server checks the Unity sign-in (tested with our own keys; the game does not send a token yet, needs the Unity
      Cloud link), refuses voice and free text under 13, stops new voice joins at 90% of the free 1,000 GB a month
      (no test for the limit yet); room server tests (`npm test` in `web/`)

## 5. Rooms
- [ ] Landing page: Create room, Join with code; name screen with a random nickname and the 24 avatars
- [x] All five other games with friends, through our own room server instead of Netcode and Relay (owner, 2026-12-23: "make sure all
      games are playable with my friend too"). Tests: `web/test/table.test.mjs`, `OnlineTableTests` (several devices, slow messages, sleeping
      host, leaving and coming back)
- [x] First step after loading, once per device: avatar, name and birth year together, then the games or the friend's room (owner, 2026-12-23)
- [x] Full Moon from 2 people, with bots up to 5 players or more
- [x] The host's game, settings, bots and seats show for everyone; only the host changes them and starts
- [ ] Owner plays every game with a friend over the internet, on the live site
- [x] Room screen: seats, host start, kick, lock, turn speed, game picker, people who only watch
- [x] Dropped players: a bot plays after 8 s, refresh back into the seat, newest tab wins, resume after background
- [x] The host leaves or hides the page: the next player's device looks after bots and timers, and the room has a new host
- [x] Room comfort (owner, 2026-12-24): a bot for idle players, Ready, Make host, Host away? and a QR code in Invite. Numbers: `LIMITS` in
      `web/src/protocol.ts` and `MatchTiming.asset`. Tests: `web/test/comfort.test.mjs`, `RoomComfortTests`. Screenshots:
      `production/qa/evidence/comfort-*.png` (2026-12-25)
- [ ] Decide: remove the Netcode, Multiplayer Services and Authentication packages, which nothing uses now (smaller download)
- [ ] Every message in the Rooms and social error table

## 6. Chat and safety
- [x] Text chat through the room server, quick chat phrases and emotes, English and Vietnamese profanity lists,
      rate limit
- [x] Birth-year question before free text or voice; under 13 quick chat only
- [x] Voice controls: Join voice, mute self, per-player volume, mute a player for me, speaking ring, Tap to hear
- [x] Chat and voice at the table (owner, 2026-12-23): chat closed until opened, speech bubbles, reactions button, voice button with
      words and a leave button, T and Esc. Tests: `TouchAndTalkTests`. Screenshots: `production/qa/evidence/talk-*.png`
- [ ] Typing with a composing keyboard (Windows' built-in Telex, macOS) does not reach the game's text fields in a web
      build. UniKey-style typing and paste do. Likely fix: a real HTML text box over the chat field. Check on real phones too

## 7. Website and deploy
- [~] Cloudflare Worker project: `/` and `/r/CODE` open the game, CSP and Permissions-Policy (`web/public/_headers`) are in
      (2026-12-23). The Worker serves hashed Brotli files with immutable caching (2026-12-26). A separate landing page remains open.
- [~] GitHub Actions (owner, 2026-12-23: no uploads by hand): `.github/workflows/build-and-deploy.yml` runs the tests, the web build and the
      deploy, on a push to `main` only, to the one Worker `boardbox` (owner, 2026-12-23). First full run passed (tests, web build, preview deploy and site check, 2026-12-23).
      Not yet: `main` to the live site
- [ ] Owner: delete the old Worker `boardbox-preview` once `boardbox` is online
- [ ] Owner: disconnect Cloudflare's own GitHub build from the Worker `boardbox`, (secrets are in; list in `web/README.md`)
- [x] Site check script, `npm run check-site -- https://address`: SHA-256 of each build file, headers, room links, two people chat;
      passes on the local server, and `wrangler deploy --dry-run` packs the site (2026-12-23)
- [x] Guests may enter rooms on the deployed site, without an account (owner, 2026-12-23)
- [x] First deploy to the free Cloudflare address (preview site), by the pipeline, which also runs the site check (2026-12-23)
- [~] Privacy and Terms written. Review the wording and verify the production links after deployment.
- [ ] After the first deploy: microphone over HTTPS and a room link, on a real phone

## 8. Close 0.0.1 (done when)
- [ ] The owner approved the UI draft in Unity
- [ ] The live address loads on iPhone Safari, Android Chrome and desktop browsers within the loading budget
- [ ] Two phones and a PC join one room (link and code), chat and talk
- [x] Refresh returns to the seat; a second tab takes the seat over
- [x] Host leaves an online game and the room carries on
- [ ] Under-13 answer hides the text box and voice button
- [~] Cold load in Edge was 17.27 MB with the existing game repacked as Brotli (2026-12-26).
      Confirm the fresh Unity build on the live site and measure iPhone memory.
- [ ] RoomCodeTests, ChatFilterTests, BalanceImportTests pass in CI; screenshots in `production/qa/evidence/`;
      CHANGELOG, README
- [x] First merge of `version/0.0.1` into `main`, before the online rooms (owner, 2026-12-23)
- [ ] Last merge of `version/0.0.1` into `main`, when this list is done
