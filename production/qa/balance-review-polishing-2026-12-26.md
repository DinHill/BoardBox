# Balance decisions · 26 December 2026

This pass keeps the current game rules and defaults. It uses the [GDD v1.15](https://docs.google.com/document/d/1S3MKhQxtOp_n55mNr_bdKeu5d_J9O2YHNnrVCoNXj1o/edit) and the [balance workbook](https://docs.google.com/spreadsheets/d/1WwGUAcp9YXZxveqWNv1slYzMantNIJMNrO9zrcPTyQQ/edit), especially Auto test rows 68–80. The results below come from the recorded simulations. They predate the new human trade and bidding controls.

## Recommended decisions

| Game | Evidence | Recommendation for the owner |
|---|---|---|
| Home Stretch | Three-player Vietnamese seat wins were 41/34/25% with four horses and 34/34/32% with two. The gap falls from 16 to 2 percentage points. | Prefer two horses by default for that combination, with the four-horse option retained. Leave other races alone. |
| Last Card | Default rounds in the study never hit 400 turns. At eight seats, 6.5% of Draw until play rounds and 8.3% with every house rule hit it. | Keep 400 globally. Consider an optional shorter round for Draw until play before imposing 250 on all tables. |
| Billion Street | In four-seat Quick, +100 per later seat gave 27/25/24/24%. +150 evened Quick out but gave the last seat 35% in three-seat Classic. The first side costs only 650 of 2,000 starting coins. Classic eliminations can leave about 11 rounds to watch. | Keep +100. Compare the existing side-win switch on and off before changing city prices. Prefer Quick for groups worried about waiting. Classic trades and opt-in auctions can change acquisition rates. Bots decline offers and skip bidding, so existing simulations cannot estimate that effect. |
| Five in a Row | At eight Normal seats playing to two wins, early seats took 17–20% each and the last two took 7% each. Hard mirrors favored the opener every time. | Prefer a seeded shuffle of the initial queue for large tables. It distributes early seats fairly across matches but cannot guarantee everyone plays in a short match. Keep Swap2 as a separate decision for strong players. |
| Short Fuse | Five players open with 4 Firecrackers in 16 cards, or 25%. One extra spare Bucket changes that to 4/17, about 23.5%. At six seats the first elimination leaves 52% of turns to watch. | Compare using the larger deck at five seats. A second spare alone barely changes first-draw risk. Consider the extra duration and time spent watching before switching. |
| Full Moon | Bot villages won 53% at five seats and 25–31% at six to eight. The design's 40–60% goal concerns people who can discuss and deduce. | Keep the existing roles and first-night rules. Use human win rates to decide adjustments. |

## Changes that preserve balance

- The timer guide displays 23 and 8 seconds for Relaxed and Fast Home Stretch, consistent with General C11 and E11. The game still uses 22.5 and 7.5 seconds internally.
- Billion Street keeps Quick trading off and Classic trading on by default. Auctions start off and buyouts start on. The host can disable Classic trades, opt into auctions, or disable buyouts. The existing rules still validate ownership, building levels, available cash and bid increments.
- The notes about missing trade and auction screens in Street Presets and Auto test describe the earlier build. The screens now exist on polishing.

For an approved balance change, update the workbook first, record it in Changelog, then change the asset or rule and preserve a comparable seeded result.
