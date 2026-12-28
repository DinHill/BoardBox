# Game Brief: Board Box

> Board Box 0.0.1 is a free portfolio demo (28 Dec 2026). All six games support bots and online rooms.
> The owner has tested multiplayer, chat and voice with a friend. The new Home screen still needs testing on physical phones.
> The full design is in the design doc
> ([Board Box](https://docs.google.com/document/d/1S3MKhQxtOp_n55mNr_bdKeu5d_J9O2YHNnrVCoNXj1o/edit), v1.20, nine
> tabs: Overview, Style guide, Rooms and social, Last Card, Home Stretch, Billion Street, Next games, Technology,
> Implementation plan). Every number is in the
> [Board Box balance sheet](https://docs.google.com/spreadsheets/d/1WwGUAcp9YXZxveqWNv1slYzMantNIJMNrO9zrcPTyQQ/edit) (starter values, 2026-12-22).

## In your words

A box of classic board and card games played online with friends, in the browser, on a phone or a PC. One player
opens a room and shares its code or link; everyone in the room plays, chats and talks together. No install, no
account, nothing kept after the session.

It is also a portfolio project: it shows multiplayer, live chat and voice, performance and running a web game, so it
must be easy to try alone (**Play now** starts Last Card against bots) and show its engineering (a stats panel and a
How it's made page).

## Games

| Game | Family | Players | Notes |
|---|---|---|---|
| **Last Card** | Shedding card game | 2 to 8 | 108-card deck; One round or a Points race to 500; house rules Stacking (on), Mix, Double play, Draw until play, 7-0, Jump-in, No challenge; "Last card!" and Catch buttons |
| **Home Stretch** | Race game | 2 to 4 | One 15 by 15 board, 52-square track, home column H1 to H6; the host picks International (default) or Vietnamese rules every game (Vietnamese: leave on 1 or 6, no passing, exact-number climb one step at a time) |
| **Billion Street** | Property game, Vietnamese mobile style | 2 to 4 | Vietnam Journey board of 32 tiles (Hanoi, Saigon, Ha Long Bay and others); Lunar New Year Festival, Deserted Island, Travel; buyouts; instant wins; Quick (20 rounds) or Classic (30 rounds, 25 minutes) |

English everywhere, including place and rule names. Rules are free to use; the UNO, Monopoly and Ludo King names,
card designs and board art are not. All three names still need a trademark search before launch.

### Next games (designed and built 2026-12-23)

All three are well known in Vietnam, and none uses normal playing cards (owner, 2026-12-23). Names are working names. Full
rules, bots, screens and acceptance criteria: the doc's Next games tab. Win rates come from quick tests with simple bots.

| Game | Known as | Players | Version 1 | Main risk and answer |
|---|---|---|---|---|
| **Five in a Row** | Cờ caro | 2, others queue | 15 by 15; a five blocked at both ends does not win (option, on); 20 s a move; first to 1, 2 or 3 wins (2); Easy, Normal and Hard bots | Most of a full room watches: winner stays on. Squares are about 25 px on a phone: tap to preview, tap again to place, pinch to zoom |
| **Short Fuse** | Mèo Nổ style | 2 to 6 | 7 cards and a Water Bucket each, one Firecracker fewer than players. A 3 s window to cancel an action card. The kitten appears only on Home. | Players who are out wait (about half the game with 5): ghosts vote on who gets a card. A lawyer checks name and patents first |
| **Full Moon** | Ma Sói | 5 to 8 | Wolves, seer, guard, villagers; night 30 s, talk 60, 90 or 120 s, vote 30 s | Roles must stay secret: the room server runs the game, not the host's browser. Private voice for wolves and for players who are out |

Built 2026-12-23, all three, with these details added on the way:

- **Five in a Row:** a game is a draw as soon as nobody can still make five; between two players, three draws end the match. The player who
  starts (X) won all 200 test games between Hard bots, so strong players will want the Swap2 opening rule later.
- **Short Fuse:** the No Way window is 3 s at every turn speed. "Ghosts send cards" is a room option (on).
- **Full Moon:** talk and vote end early once everyone is done; the night never does, so nobody can tell who is awake. After a vote
  everyone sees who voted for whom. With friends the server runs it, from 2 people with bots up to 5 players or more (owner, 2026-12-23); alone, you
  practise against bots on your own device. The seer taps twice, because the answer is final. By night nobody sees who joins or
  mutes voice, and the chat says who can read you.

Full Moon roles: 5 players have 1 wolf; 6, 7 and 8 have 2; always a seer and a guard. With 6 and 7 nobody dies on the first
night. The village won 39 to 71% of test games, depending on the number of players and how well they vote.

## Look

Game night: a plum tablecloth on a wooden table under a warm lamp, cream cards and paper, gold accents, popcorn and a
mug of coffee. Picked by the owner from four drawn styles (2026-12-22). Palette, fonts,
components, layouts and motion are in the doc's Style guide tab.

### Choosing a game on Home

Home opens on Full Moon after profile setup. A room invitation goes straight to the room after setup.
Use either arrow to cycle through the games or select a box directly. The gold border, title and player count
change immediately. **Create room** always uses the highlighted game. Selecting that box again opens its room
list when available, or creates a room otherwise. **Play now** starts Last Card with three bots.

Keep the six game buttons in one row in [landscape](../docs/images/home.png) and two rows of three in
[portrait](../docs/images/home-phone.png). Each button stays square, including its title and player count.
Round its width down to a whole screen pixel and let the cover fill the space above the labels.

Scale each painting uniformly and keep the subject above the buttons. Leave the left side dark enough
to read the title and controls. On [ultrawide screens](../docs/images/home-ultrawide.png), centre the
painting and blend its edges into the plum background. Only the plain fabric and tabletop between the
props extend to fill the extra width.

| Game | Scene |
|---|---|
| Last Card | A fan of cards by a window overlooking a fair |
| Home Stretch | Horse pieces racing along a country track |
| Billion Street | A house and coins overlooking a riverside town |
| Five in a Row | A wooden board with Xs and Os in a moonlit garden |
| Short Fuse | A kitten holding a bomb with a lit fuse |
| Full Moon | A wolf looking up at the moon above a village |

Paintings crossfade over 480 ms. A reversal retraces the fade. Rapid taps shorten the current fade
and keep only the latest pending selection, so at most two paintings are visible. The bulbs glow gently,
leaves sway, popcorn occasionally pops and the pawn bounces on selection. **Reduce motion** freezes the
decorations and covers and changes paintings immediately.

See the [WebGL measurements](../production/qa/home-webgl.md) for the desktop test setup and results.

## Rooms

6-character codes (`ABC-234`, no look-alike letters), links `/r/CODE`, nickname and avatar only (remembered on the
device, with Forget me), bots in empty seats and in place of dropped players (a bot plays after a few seconds), a game that goes on when the host leaves,
rematch in the same room. The device remembers the nickname, avatar and settings (built 2026-12-23): the name question comes
once, together with the birth year, as the first thing after loading (owner, 2026-12-23). Turn speeds Relaxed / Normal / Fast / Off.

## Chat, voice and safety

Board Box's own system. A room server on Cloudflare (one Durable Object per room) carries text and quick chat, applies
the profanity filter, and lets players into one opt-in group voice call per room. Our own browser code runs the call
and Cloudflare Realtime forwards the audio. Self-hosted LiveKit is the fallback if iPhone tests fail. A
birth-year question in the first step, with the name and avatar; under 13 gets quick chat only. The year is typed, used once and never saved.

At the table the game comes first: chat is closed until a player opens it, and what people say shows as a bubble next to their
name for 3 to 7 seconds. Reactions, voice and leaving voice are one tap in the top bar.

## Platform and tech

- **Web only**, any window shape, phones upright included, one build for phone and desktop browsers, 2D, English (font with Vietnamese letters).
- Unity 6.6, WebGL 2. Games with friends run through our own room server (2026-12-23), not through Netcode and Relay as first planned:
  every device plays the same game from the same seed, and the server puts the moves in one order. The packages are still installed.
- Pure rules engines in a `BaseGame.Rules` assembly with no Unity references, covered by EditMode tests.
- **Own website on Cloudflare Workers** (static assets plus the room server for chat and voice), on its
  free address until a domain is bought. GitHub Actions:
  test, build, deploy, on a push to `main` only.
- Budgets: under 20 MB first download, under 300 MB memory on an iPhone, game traffic under 1.2 KB per second per
  player on average (first set for Unity Relay's free allowance). Voice stops itself at 90% of Cloudflare's free 1,000 GB a month.
- Web build: **Tools > BaseGame > Build Web** or `commands.build` in `project.yaml`, to `Builds/Web`.

## Pillars

- Seconds to the table: a link or code goes straight to the room.
- Together, not alone: chat and voice in every game, free.
- Familiar rules, house rules and Vietnamese rules as options.
- Short sessions: every game has a quick mode.

## Out of scope

Accounts, saves across devices, video calls, native mobile apps, itch.io.

## Build order

The doc's Implementation plan tab has the tasks, "done when" list and evidence for each phase.

The games are built in Unity first; phone tests wait for the first deploy (owner, 2026-12-22). The rules, bots, turn timers
and boards of all three games are built, ahead of the rest of 0.0.1. Still missing in them: sounds, the roll history, trade and auction screens, and the balance sheet importer.

Automatic test (2026-12-22): about 180,000 bot-only games in Unity, none stuck; results in the balance sheet's Auto test tab.
Estimated length with 4 people: a Last Card round 5 minutes, Home Stretch 42 (International) or 24 (Vietnamese, 2 horses),
Billion Street 18 (Quick) or 23 (Classic). Suggested to the owner, not changed: 2 horses by default in 3-player Vietnamese
games (with 4, the seats win 41%, 34% and 25%), and stopping a Last Card round at 250 turns instead of 400.

1. **0.0.1 Foundation:** the UI draft, chat, the age question and voice, all six games against bots and with friends
   (built), then phone tests and the live site. Checklist: `production/todo-0.0.1.md`.
2. **0.0.2 Last Card:** complete on the live website: sounds, roll history, a test with real players.
3. **0.0.3 Home Stretch:** the same, both rule sets.
4. **0.0.4 Billion Street:** the same, with trades, auctions and a balance pass.
5. **0.1 Launch:** polish, legal checks, own domain, How it's made page.
6. **0.2 Short Fuse:** complete, after the launch (playable since 0.0.1).
7. **0.3 Full Moon:** a test with 5 to 8 real people, voice included (built in 0.0.1).
