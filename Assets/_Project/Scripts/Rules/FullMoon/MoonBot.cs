using System;
using System.Collections.Generic;

namespace BaseGame.Rules.FullMoon
{
    /// <summary>
    /// What bots do in Full Moon: vote for whoever the seer names, and otherwise at random (design doc: Next games). The
    /// room server has the same in web/src/moon.ts. A bot only uses what its own seat may know.
    /// </summary>
    public static class MoonBot
    {
        // One in this many.
        private const int SaysSomething = 3;
        private const int SaysTrust = 4;

        /// <summary>Who a bot chooses at night or votes for now, or -1.</summary>
        public static int Pick(MoonGame game, int seat, Func<int, int> random)
        {
            var legal = new List<int>();
            for (int target = 0; target < game.Players; target++)
            {
                if (game.CanPick(seat, target)) legal.Add(target);
            }
            MoonDeck deck = game.Deck;
            if (game.CanPick(seat, MoonGame.Heal))
            {
                bool urgent = game.Victim == seat || game.Victim == game.Partner(seat) || Array.FindAll(game.Alive, alive => alive).Length <= 3;
                if (urgent || random(deck.Seer ? 2 : 3) == 0) return MoonGame.Heal;
            }
            if (game.Phase == MoonPhase.Potions)
            {
                legal.RemoveAll(i => i == seat || i == game.Partner(seat) || i == game.Victim);
                return legal.Count > 0 && random(3) == 0 ? legal[random(legal.Count)] : MoonGame.None;
            }
            if (game.Phase == MoonPhase.Night && game.Roles[seat] == MoonRole.Wolf) legal.Remove(game.Partner(seat));
            if (legal.Count == 0) return MoonGame.None;
            if (game.Phase is MoonPhase.Match or MoonPhase.Shot) return legal[random(legal.Count)];
            bool isWolf = game.Roles[seat] == MoonRole.Wolf;
            if (game.Phase == MoonPhase.Night)
            {
                for (int other = 0; isWolf && other < game.Players; other++)
                {
                    if (other != seat && game.Roles[other] == MoonRole.Wolf && game.Alive[other] && legal.Contains(game.Picks[other])) return game.Picks[other];
                }
                // The seer is worth killing, and worth protecting.
                for (int i = game.Said.Count - 1; i >= 0 && game.Roles[seat] != MoonRole.Seer; i--)
                {
                    MoonSaid said = game.Said[i];
                    if (said.Seat == seat || !legal.Contains(said.Seat) || said.Line is not (MoonLine.Seer or MoonLine.Wolf or MoonLine.Clear)) continue;
                    // Without a protector, a public claim may be bait.
                    if (!deck.Witch && !deck.Guard && (game.Players <= 6 || random(4) != 0)) break;
                    if (game.Players >= 6 && isWolf && said.Line == MoonLine.Clear && random(3) != 0) break;
                    return said.Seat;
                }
                return legal[random(legal.Count)];
            }
            if (game.Roles[seat] == MoonRole.Seer)
            {
                foreach (int target in game.Found)
                {
                    if (game.Roles[target] == MoonRole.Wolf && legal.Contains(target)) return target;
                }
            }
            for (int i = game.Said.Count - 1; i >= 0; i--)
            {
                MoonSaid said = game.Said[i];
                if (said.Seat == seat || said.Line != MoonLine.Wolf || !game.Alive[said.About]) continue;
                // Whoever the seer named, unless that is me or my pack.
                int target = said.About == seat || (isWolf && game.Roles[said.About] == MoonRole.Wolf) ? said.Seat : said.About;
                if (legal.Contains(target)) return target;
                break;
            }
            // Not my own pack, and nobody the seer has cleared.
            legal.RemoveAll(target => (isWolf && game.Roles[target] == MoonRole.Wolf) || (game.Roles[seat] == MoonRole.Seer && HasFound(game, target)));
            bool village = game.Players >= 6 && !isWolf;
            if (village)
            {
                // Follow only the most recent living public claim, never the server's private role list.
                for (int i = game.Said.Count - 1; i >= 0; i--)
                {
                    MoonSaid said = game.Said[i];
                    if (said.Line != MoonLine.Clear || said.Seat == seat || !game.Alive[said.Seat] || !game.Alive[said.About]) continue;
                    legal.Remove(said.About);
                    legal.Remove(said.Seat);
                    break;
                }
            }
            int armed = (deck.Witch ? 1 : 0) + (deck.Hunter ? 1 : 0);
            if ((isWolf && armed > 0) || (!isWolf && armed == 0 && !deck.Seer && random(2) == 0))
            {
                for (int i = game.Said.Count - 1; i >= 0; i--)
                {
                    MoonSaid claim = game.Said[i];
                    if (claim.Seat != seat && claim.Line == MoonLine.Suspect && legal.Contains(claim.About)) return claim.About;
                }
            }
            bool skip = isWolf ? armed == 0 && random(deck.Seer ? 4 : 3) == 0
                : !deck.Seer && armed > 0 && random(armed == 2 ? 3 : 10) == 0;
            return legal.Count == 0 || skip ? MoonGame.Skip : legal[random(legal.Count)];
        }

        private static bool HasFound(MoonGame game, int target)
        {
            foreach (int found in game.Found)
            {
                if (found == target) return true;
            }
            return false;
        }

        /// <summary>What a bot says today, or null.</summary>
        public static MoonSaid? Say(MoonGame game, int seat, Func<int, int> random)
        {
            if (game.Phase != MoonPhase.Talk || !game.Alive[seat]) return null;
            bool isWolf = game.Roles[seat] == MoonRole.Wolf;
            if (game.Roles[seat] == MoonRole.Seer)
            {
                foreach (int target in game.Found)
                {
                    if (game.Roles[target] == MoonRole.Wolf && game.Alive[target]) return new MoonSaid(seat, MoonLine.Wolf, target);
                }
                if (game.Players >= 6)
                    foreach (int target in game.Found)
                        if (game.Alive[target]) return new MoonSaid(seat, MoonLine.Clear, target);
            }
            bool bluff = isWolf && game.Deck.Seer && game.Deck.Witch && game.Players == 5 && random(3) == 0;
            if (!bluff && random(SaysSomething) > 0) return null;
            var others = new List<int>();
            for (int target = 0; target < game.Players; target++)
            {
                if (target != seat && game.Alive[target] && !(isWolf && game.Roles[target] == MoonRole.Wolf)) others.Add(target);
            }
            return new MoonSaid(seat, bluff ? MoonLine.Wolf : random(SaysTrust) == 0 ? MoonLine.Trust : MoonLine.Suspect, others[random(others.Count)]);
        }
    }
}
