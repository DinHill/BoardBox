# Game Brief: Board Box

> Board Box 0.0.1 is a free portfolio demo (28 Dec 2026). All six games support bots and online rooms.
> The owner has tested multiplayer, chat and voice with a friend. The owner also confirmed phone and PC testing.
> The full design is in the design doc
> ([Board Box](https://docs.google.com/document/d/1S3MKhQxtOp_n55mNr_bdKeu5d_J9O2YHNnrVCoNXj1o/edit), v1.25, nine
> tabs: Overview, Style guide, Rooms and social, Last Card, Home Stretch, Billion Street, Strategy, bluffing and deduction,
> Technology, Release record). Hosts can add a bot from an empty seat. Guests tap an empty seat to move there. See the
> [Board Box balance sheet](https://docs.google.com/spreadsheets/d/1WwGUAcp9YXZxveqWNv1slYzMantNIJMNrO9zrcPTyQQ/edit) and [Moon simulations](https://docs.google.com/spreadsheets/d/1WwGUAcp9YXZxveqWNv1slYzMantNIJMNrO9zrcPTyQQ/edit#gid=122901) (29 Dec 2026). See [Solo practice](https://docs.google.com/spreadsheets/d/1WwGUAcp9YXZxveqWNv1slYzMantNIJMNrO9zrcPTyQQ/edit#gid=123025) for starting seats and bot counts.

## In your words

A box of classic board and card games played online with friends, in the browser, on a phone or a PC. One player
opens a room and shares its code or link; everyone in the room plays, chats and talks together. No install, no
account, nothing kept after the session.

It is also a portfolio project: it shows multiplayer, live chat and voice, performance and running a web game, so it
must be easy to try alone (**Play vs bots** starts the highlighted game) and show its engineering (a stats panel and a
How it's made page).

## Games

| Game | Family | Players | Notes |
|---|---|---|---|
| **Last Card** | Shedding card game | 2 to 8 | 108-card deck; One round or a Points race to 500; house rules Stacking (on), Mix, Double play, Draw until play, 7-0, Jump-in, No challenge; "Last card!" and Catch buttons |
| **Home Stretch** | Race game | 2 to 4 | One 15 by 15 board, 52-square track, home column H1 to H6; the host picks International (default) or Vietnamese and one die (default) or two dice. See the race rules below. |
| **Billion Street** | Property game, Vietnamese mobile style | 2 to 4 | Vietnam Journey board of 32 tiles (Hanoi, Saigon, Ha Long Bay and others); Lunar New Year Festival, Deserted Island, Travel; buyouts; instant wins; Quick (20 rounds) or Classic (24 rounds, 25 minutes) |

English everywhere, including place and rule names. Rules are free to use; the UNO, Monopoly and Ludo King names,
card designs and board art are not. All three names still need a trademark search before launch.

### Strategy, bluffing and deduction

All three are well known in Vietnam, and none uses normal playing cards (owner, 2026-12-23). Names are working names. Full
rules, bots, screens and acceptance criteria: the doc's Strategy, bluffing and deduction tab. Win rates come from quick tests with simple bots.

| Game | Known as | Players | Version 1 | Main risk and answer |
|---|---|---|---|---|
| **Five in a Row** | Cờ caro | 2, others queue | 15 by 15; a five blocked at both ends does not win (option, on); 20 s a move; first to 1, 2 or 3 wins (2); Easy, Normal and Hard bots | Most of a full room watches: winner stays on. Squares are about 25 px on a phone: tap to preview, tap again to place, pinch to zoom |
| **Short Fuse** | Mèo Nổ style | 2 to 6 | 7 cards and a Water Bucket each, one Firecracker fewer than players. A 3 s window to cancel an action card. The kitten appears only on Home. | Players who are out wait (about half the game with 5): ghosts vote on who gets a card. |
| **Full Moon** | Ma Sói | 5 to 8 | Wolves, villagers, optional seer, guard, witch, hunter and cupid; night 30 s, talk 60, 90 or 120 s, vote 30 s | Roles must stay secret: the room server runs the game, not the host's browser. Private voice for wolves and for players who are out |

Built 2026-12-23, all three, with these details added on the way:

- **Five in a Row:** a game is a draw as soon as nobody can still make five; between two players, three draws end the match. The optional Swap2 opening is off by default. The opener places X, O, X. The other player picks a side or adds O and X for the opener to choose. O plays next. A missed choice takes X. A move timeout uses the highlighted legal square or an Easy bot move.
- **Short Fuse:** the No Way window is 3 s at every turn speed. "Ghosts send cards" is a room option (on).
- **Full Moon:** talk and vote end early once everyone is done; the night never does, so nobody can tell who is awake. After a vote
  everyone sees who voted for whom. With friends the server runs it, from 2 people with bots up to 5 players or more (owner, 2026-12-23); alone, you
  practise against bots on your own device. The seer taps twice, because the answer is final. By night nobody sees who joins or
  mutes voice, and the chat says who can read you.

### Home Stretch race rules

The local stable and player plate sit at bottom right. The outside arrow starts a horse at step 0. After 51 steps it reaches the middle gate beside the start. H1 through H6 are steps 52 through 57. International stars stay in their original physical squares.

| Mode | Leave the stable | Bonus roll |
| --- | --- | --- |
| International, one die | 6 | 6 |
| Vietnamese, one die | 1 or 6 | 1 or 6 |
| International, two dice | Spend a 6 or either die of a double | Doubles |
| Vietnamese, two dice | Spend either die of doubles or a 1 + 6 pair | Doubles or 1 + 6 |

Use each playable die once, in either order, on the same horse or different horses. Resolve captures after each landing. Recheck the other die and discard it if blocked. The third consecutive bonus throw forfeits that throw. Capture and finish options award at most one extra throw after the pair.

International horses may pass the gate and need an exact finish. Vietnamese horses cannot jump or share squares. One die must land exactly on the gate before another enters the column. From the gate, enter the numbered square matching the die, then roll the next number to climb. Fill the highest two or four squares to win.

### Full Moon decks

The host chooses up to one each of Seer, Guard, Witch, Hunter and Cupid. Seer and Guard default on. Allow 2, 3, 4 or 5 specialists at 5, 6, 7 or 8 seats respectively. Villagers fill the remaining seats. Only the deck composition is public. Roles are dealt secretly.

| Seats | Deck | Wolves | Opening after Cupid |
| --- | --- | --- | --- |
| 5 | Without Seer | 1 | Discussion and vote before the first attack |
| 5 | With Seer | 1 | Attack allowed on night one |
| 6 to 8 | Without Seer | 1 | Attack allowed on night one |
| 6 to 8 | Seer, Guard and Witch together | 2 | Attack allowed on night one |
| 6 to 8 | Other decks with Seer | 2 | First night for investigation, no attack |

Cupid links two distinct players before the first round. Lovers cannot vote against each other and die together. A mixed pair wins only as the final two. After an attacking night the Witch can heal the victim and poison one player, once each per game. A fallen Hunter shoots before victory is checked. Unfinished mandatory choices are filled randomly at timeout. No survivors means a draw.

Run `node web/tools/balance-moon.mjs 10000 700000000` from the project root to simulate each legal deck. The [balance report](full-moon-balance.html) compares the original and revised rules with the same starting seeds. Village wins divided by village plus wolf wins fell within 40–60% for 101 of 105 decks, up from 30. Across 1,050,000 revised games, the village won 46.60%, wolves 45.91%, lovers 6.35% and draws accounted for 1.14%. Human balance still needs playtesting.

## Look

Game night: a plum tablecloth on a wooden table under a warm lamp, cream cards and paper, gold accents, popcorn and a
mug of coffee. Picked by the owner from four drawn styles (2026-12-22). Palette, fonts,
components, layouts and motion are in the doc's Style guide tab.

### Choosing a game on Home

Home opens on Full Moon after profile setup. A room invitation goes straight to the room after setup.
Use either arrow to cycle through the games or select a box directly. The gold border, title and player count
change immediately. **Create room** always uses the highlighted game. Selecting that box again opens its room
list when available, or creates a room otherwise. **Play vs bots** starts the featured game.
Five in a Row adds one bot. Full Moon fills the deck minimum, with four bots for the default Seer and Guard deck.
Last Card, Home Stretch, Billion Street and Short Fuse each add three bots.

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

**Join with code** accepts a room code or an invitation link. When public listing is available, new rooms
default to **Private**. Hosts can select **Public** or change **Room access** later. Select **Add bot** on an empty
seat to fill it. To keep the room and change games, select **Change**, preview a game and confirm with **Switch game**.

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

## Current implementation

All six games are part of 0.0.1. Home Stretch includes roll history. Billion Street includes trading and auctions.
Vietnamese races default to two horses at three or four seats. Last Card retains the 400-turn limit.
The [CSV importer](../web/README.md#balance-imports) supports shared timings and selected settings for each game.

The [checklist](../production/todo-0.0.1.md) tracks the demo. The older public launch roadmap is archived.
