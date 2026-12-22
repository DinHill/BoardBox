# Changelog

Changes to Board Box. Each phase gets an entry; the plan is in [production/todo-0.0.1.md](production/todo-0.0.1.md).

## 0.0.1 (in progress, started 2026-12-22)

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
- Not tested yet: phones, Safari, Firefox and the real Cloudflare voice service. Playing with other people comes later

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
