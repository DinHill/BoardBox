# P4 local checkpoint · 27 December 2026

Base commit 4143a7b on polishing. Completed on polishing in f14ef71. Last Card stays at 400 turns by owner decision. Google documents are deferred.

Seeded simulations finished using Unity Mono with tools/balance/Program.cs and the project rules (1,000 games per case unless indicated). These are bot comparisons, not human win rates.

- Home Stretch, Vietnamese three-seat wins. Four horses gave 41.3/32.3/26.4%, two gave 31.5/33.6/34.9%. Default to two and retain the host override.
- Billion Street, four-player Classic. At 30 versus 24 rounds, the first eliminated player's mean wait fell from 13.25 to 9.30 rounds among games with eliminations. Side wins fell from 16 to 3 per thousand. Keep side wins, +100 per seat and Quick at 20. No human trades or clock simulation.
- Short Fuse, five seats. Two spare buckets reduce first-draw risk from 4/16 to 4/17. Mean turns increased from 24.27 to 26.11. The larger deck took 47.34 turns with one spare.
- Five in a Row, eight Normal seats. Shuffling narrowed the seat win spread from 13.0 to 3.1 percentage points. Hard's new second X move produced 31 X wins and 2 draws in 60 games. Timeout uses an available aimed square.
- Full Moon, node web/tools/balance-moon.mjs 10000. Village wins at 5/6/7/8 seats changed from 53.33/29.13/31.62/24.65% to 53.33/53.06/51.82/41.59%. Independent C# runs gave 55/54.4/54.9/39%. Role counts and night rules unchanged.

Rules, Runtime and EditMode assemblies compiled. TypeScript and 19 Moon tests passed. Next session should review the diff, run Unity EditMode tests and validate online replay, host overrides and aimed timeouts before committing. The standalone .NET launcher was blocked by Windows application control. Unity Mono ran the comparisons.
