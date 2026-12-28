# Changelog

Changes to Board Box. Each phase gets an entry; the plan is in [production/todo-0.0.1.md](production/todo-0.0.1.md).

## 0.0.1 (in progress, started 2026-12-22; first merged into main 2026-12-23)

### Gameplay and room updates

- Hosts can enable Swap2 in Five in a Row. The second player chooses a side or adds two marks for the opener to decide.
- Full and locked rooms offer another attempt. A failed code reservation lets the host create the same game again.
- Services that fail to initialize skip frame updates. Closing the UI disconnects voice before room teardown.
- The [balance importer](web/README.md#balance-imports) previews and applies selected settings for all six games.

### Spotlight Home

- All six game buttons stay square as the window changes size. On ultrawide screens the paintings, lights and corner props keep their proportions.
- Select a game box or use the arrows to change the scene, title and player count. Full Moon opens the show. Create room uses the selected game.
- Six paintings crossfade behind fixed curtains and a tabletop. The bulbs glow, leaves sway, popcorn pops and the pawn bounces on selection. Reduce motion freezes decorative movement and switches scenes immediately.
- Portrait screens show all six games in two rows. Rapid navigation draws at most two paintings at once. See the [WebGL measurements](production/qa/home-webgl.md).

### P6 - One Home screen

- Unity opens at `/`. New visitors set up a profile before choosing a game. Returning visitors see Home immediately. Invitations resume after onboarding.
- Old `/play/` links forward to the root with their query intact. A same-origin upgrade copies the original Unity preferences before startup.
- Warm string lights frame the six animated covers. Room actions share one row on wide screens and wrap on portrait screens.

### Earlier changes

- Web builds use hashed Brotli files and a 20 MB initial download limit. The deployment check verifies headers and decoded content.
- Privacy and Terms are available while loading and in web Settings. The voice test page stays on the local development server.
- Voice reconnect discards stale work. Browser tests check the active audio tracks and the full night of Full Moon.

- Project setup: web build target and build script, Netcode for GameObjects, Multiplayer Services, Authentication
- UI draft in Unity, at phone and desktop size: home, name, room, side panel, settings, results and the Last Card table, with
  sample data
- Game night style for every screen: plum tablecloth on wood, evening room with a lamp, new card design and card back, pictures
  for the three games, confetti on the results screen
- Layout that fits every window, phones held upright included, and keeps everything inside a safe area; tests check that
  nothing on the table overlaps
- Tapping a game on the home screen creates a room with that game
- Room server on Cloudflare Workers (`web/`): text chat, quick chat, emotes, word filter, rate limit, kick and lock
- Group voice in the browser: join, mute, volume per player, speaking ring, hold V to talk
- Age question before free chat or voice; under 13 gets quick chat only
- Last Card is playable against bots: all rules and house rules, turn timers, calling and catching, challenges and points race
- Home Stretch is playable against bots: International and Vietnamese rules, 2 or 4 horses, extra-roll options and turn timer
- Billion Street is playable against bots: every tile and Chance card, buyouts, raising money, instant wins, Quick and Classic
- The device remembers your nickname, avatar and settings: the name question comes once, "Not you?" on Home changes it, and
  Forget me clears everything
- Last Card: new card faces and back, cards that deal, fly and turn over, drag to play, fans of cards for the others, a ring
  that shows the direction, and a shake for a card that does not fit
- Home Stretch: horse pieces, a wooden board with paddocks, a big die you can tap, and effects for captures and horses home
- Billion Street: a street inside the tiles for the pawns, a city at night in the middle, coloured special tiles, flying coins and
  money that counts up and down
- Bots never use the same animal as someone else at the table
- The sample friends who joined and chatted by themselves in Unity are gone: rooms have you, your bots and real people
- Screens slide in, buttons answer the finger, Home shows each game's own pieces, and the winner gets a crown and confetti.
  Reduce motion turns the movement off, and follows the device until the player chooses
- The game fills the whole browser window behind a Board Box loading screen, with a message and Try again when loading fails
- Room links (`/r/ABC234`) open the room, Copy and Share work in the browser, phones buzz when your turn starts
- Security headers for the website; only this site may ask for the microphone
- Five in a Row (cờ caro) is playable against bots: chequered paper, Easy, Normal and Hard, 1 to 3 games to win, and with more than
  two in the room the winner stays on while the others queue
- Short Fuse (Mèo Nổ style) is playable against bots: Firecrackers and Water Buckets, a 3-second No Way window, and players who are
  out come back as ghosts who vote on who gets a card
- Full Moon (Ma Sói) is playable with friends through the room server, and alone against bots to learn it. The server keeps every
  role secret, only lets wolves chat and talk with wolves at night, and lets a bot play on for somebody who left
- Home and the game picker show six games at every window size
- Deep check of all six games. In every game: a message when your time runs out and the game moves for you, dialogs that work with
  keyboard and gamepad, and messages that no longer cover the players on a phone
- Home Stretch: numbers on your horses, and the reason when a horse cannot move. Billion Street: says why you cannot buy, who
  paid whom and why somebody is out, arrow keys choose tiles, and bots finish quickly once every person is out
- Five in a Row: X or O on each portrait, and three draws only end a match between two players
- Last Card: your cards are sorted, thin cards on a phone need a second tap, and the challenge names its colour. Short Fuse: a
  short pause when you draw, and buttons that keep their place
- Full Moon: nobody can see a wolf join or mute voice at night, a wolf's late message never reaches the village, the clock is right
  after switching tabs, a lost connection is shown, whoever missed the end goes back to the room, the seer confirms with a second tap,
  and all votes are listed
- Complete README with pictures of the six games, and `npm run check-site` in `web/`: after a deploy it checks every game file, the room
  links, and that two people can meet and chat
- GitHub Actions pipeline: every push to `main` runs all tests, builds the game, deploys it and checks the site. Other branches start nothing
- Five in a Row: the board no longer zooms when a click brushes the wheel (Ctrl or Command and the wheel zooms), **Whole board** brings
  a zoomed board back, a quick double tap places the mark even when the finger slips to the next square, and a click made while the
  other player's mark is still being drawn counts
- Chat stays closed at the table and in the room until you open it, and comes back as you left it on a wide window. What people say pops up
  as a bubble next to their name, and never blocks a tap. **T** opens the chat, Esc closes it, and "Your turn" shows over an open chat
- A reactions button with every emote and phrase, one tap to send, when other people are in the room
- Voice: the button says Join voice, Mic on or Muted, a green ring shows that others hear you, a number shows how many are talking, and a
  red button leaves. An empty chat explains itself and has an Invite button
- **All six games can be played with friends**, from two people, with bots in the empty seats. Everyone in the room sees the host's game,
  settings, bots and seats, and the game starts for all at the same time. Refreshing the page or losing the connection brings you back to
  your seat, a bot plays for somebody who left, late guests can watch, and the game goes on when the host leaves
- Full Moon starts with 2 people and 3 bots; before, it needed 5 people
- The host can end a game for everyone from Leave, and a game against bots has a way back to the room. When the first friend arrives while you
  play against bots, the game offers to go back and start together
- The first thing after loading is who you are: avatar, name and birth year in one step, once per device. After that the game never
  stops to ask, also not for chat or voice
- Fixed: Enter and the number keys answer the questions at the table again, and in Five in a Row the arrows and Enter place your mark
  instead of opening Leave
- Sounds for cards, dice, pieces, money, your turn, winning and losing, a tick for each of your last five seconds, and quiet music.
  Settings has sliders for sound and music, music starts switched off on phones, and it gets quieter while somebody talks in voice chat
- How to play: a one-screen guide with pictures for each game, on the first screen, in the room and behind a ? at the table, which glows the
  first time you play a game. In a room it also explains the settings the host chose. A game against bots waits while you read
- One line under every setting in the room says what it changes
- A bot takes over for somebody who does nothing for two turns, or for a few minutes when the turn timer is off, and any tap gives the seat
  back. In Full Moon a bot plays for whoever does and says nothing for a whole day
- Friends say when they are ready. The host sees who everybody waits for and can start without them
- The host can make somebody else host. When the host does not react, **Host away?** asks them, and without an answer in 15 seconds the
  one who asked becomes the host
- On a computer, Invite copies the link and shows a QR code to scan with a phone. Phones still open their own share menu
- Not tested yet: real phones, Safari, Firefox and the real Cloudflare voice service

# Template history (BaseGameUnity)

## 1.0.0 (2026-12-08)

First version, extracted from Hordebreak 0.0.1.

- Unity 6000.6.6f1 setup: URP, Input System only, UI Toolkit, Test Framework, Force Text, visible meta files
- Service framework: `GameBootstrapper`, `ServiceRunner`, `ServiceRegistry`, `ServicePriorities` (core, world,
  gameplay and presentation bands), `IGameService` / `ITickService` / `ILateTickService`
- Starter code: `GameSession`, `GameInput`, `PoolPrewarm`, `SpatialHashGrid`, `GameSceneAutoOpen`
- `Game.unity` with `Systems/Game`, `Environment/Sun`, `UI`, `Main Camera`
- EditMode tests for the bootstrap, the scene, `GameSession` and `SpatialHashGrid`
- Claude Code Game Studios v1.3.0, configured for Unity
- `tools/new-game.sh` to name a new game; the unified workflow in `docs/unity-guide.md`
