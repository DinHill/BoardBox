using System.Collections.Generic;

namespace BaseGame.Rules.ShortFuse
{
    /// <summary>
    /// The computer player (design doc: Next games, Short Fuse, Bots). It plays by the chance of drawing a Firecracker and
    /// by what it has peeked at itself. It never looks at hidden cards.
    /// </summary>
    public static class ShortFuseBot
    {
        // In percent: how risky the next card has to be before a bot does something about it.
        private const int WorryWithBucket = 45;
        private const int WorryWithoutBucket = 12;
        private const int PeekFrom = 8;
        private const int ProtectPercent = 70;
        private const int InsistPercent = 55;
        private const int MeddlePercent = 4;
        private const int GrabPercent = 55;
        private const int HideOnTopPercent = 40;

        // What a bot would rather keep, by card: the bucket most of all.
        private static readonly int[] Value = { 0, 100, 60, 60, 35, 40, 30, 50, 5, 5, 5, 5, 5 };

        /// <summary>The move a bot makes when it has to decide.</summary>
        public static ShortFuseMove Choose(ShortFuseGame game, int seat, Pcg32 random)
        {
            ShortFuseState s = game.State;
            switch (s.Step)
            {
                case ShortFuseStep.Give: return new ShortFuseMove(seat, ShortFuseAction.Give, LeastWanted(s.Hands[seat]));
                case ShortFuseStep.Hide: return new ShortFuseMove(seat, ShortFuseAction.Hide, target: Hide(game, random));
            }
            List<FuseCard> hand = s.Hands[seat];
            int risk = RiskFor(game, seat);
            bool isKnown = s.Known[seat].Count > 0;
            bool hasBucket = hand.Contains(FuseCard.WaterBucket);
            if (risk >= (hasBucket ? WorryWithBucket : WorryWithoutBucket) || (s.TurnsLeft > 1 && risk > 0))
            {
                if (!isKnown && Has(game, seat, FuseCard.Peek)) return Play(seat, FuseCard.Peek);
                if (Has(game, seat, FuseCard.PassTheBox)) return Play(seat, FuseCard.PassTheBox);
                if (Has(game, seat, FuseCard.Tiptoe)) return Play(seat, FuseCard.Tiptoe);
                if (isKnown && Has(game, seat, FuseCard.Shake)) return Play(seat, FuseCard.Shake);
                if (TryGrab(game, seat, out ShortFuseMove grab)) return grab;
            }
            else if (!isKnown && risk >= PeekFrom && Has(game, seat, FuseCard.Peek) && random.Next(100) < GrabPercent) return Play(seat, FuseCard.Peek);
            // Taking cards is worth it early too, but not every turn, so a bot keeps something for later.
            if (random.Next(100) < GrabPercent && TryGrab(game, seat, out ShortFuseMove early)) return early;
            return new ShortFuseMove(seat, ShortFuseAction.Draw);
        }

        /// <summary>What the game does for a player whose time is up: draw, hide at random, or give the card they need least.</summary>
        public static ShortFuseMove SafeMove(ShortFuseGame game, int seat, Pcg32 random) => game.State.Step switch
        {
            ShortFuseStep.Give => new ShortFuseMove(seat, ShortFuseAction.Give, LeastWanted(game.State.Hands[seat])),
            ShortFuseStep.Hide => new ShortFuseMove(seat, ShortFuseAction.Hide, target: random.Next(game.State.Deck.Count + 1)),
            _ => new ShortFuseMove(seat, ShortFuseAction.Draw)
        };

        /// <summary>True when a bot wants to stop the card in the window. Ask once for every card that is played.</summary>
        public static bool WantsNoWay(ShortFuseGame game, int seat, Pcg32 random)
        {
            ShortFuseState s = game.State;
            if (!game.IsLegal(new ShortFuseMove(seat, ShortFuseAction.NoWay))) return false;
            int chance;
            if (s.IsCancelled) chance = seat == s.Turn ? InsistPercent : 0;
            else
            {
                bool hurts = s.PendingTarget == seat || (s.Pending == FuseCard.PassTheBox && game.NextSeat(s.Turn) == seat);
                chance = hurts ? ProtectPercent : MeddlePercent;
            }
            return random.Next(100) < chance;
        }

        /// <summary>Who a bot that is out votes for: one of the living, at random.</summary>
        public static int VoteFor(ShortFuseGame game, Pcg32 random)
        {
            int seat = random.Next(game.Players);
            return game.IsOut(seat) ? game.NextSeat(seat) : seat;
        }

        /// <summary>The chance in percent that the next card is a Firecracker, as far as this player can know.</summary>
        public static int RiskFor(ShortFuseGame game, int seat)
        {
            List<FuseCard> known = game.State.Known[seat];
            if (known.Count > 0) return known[0] == FuseCard.Firecracker ? 100 : 0;
            return game.State.Deck.Count == 0 ? 0 : game.Firecrackers * 100 / game.State.Deck.Count;
        }

        private static ShortFuseMove Play(int seat, FuseCard card, int target = ShortFuseState.None) => new ShortFuseMove(seat, ShortFuseAction.Play, card, target);

        private static bool Has(ShortFuseGame game, int seat, FuseCard card) => game.CanPlay(seat, card);

        // From the player with the most cards, which everyone can count.
        private static bool TryGrab(ShortFuseGame game, int seat, out ShortFuseMove move)
        {
            move = default;
            int target = ShortFuseState.None;
            for (int other = 0; other < game.Players; other++)
            {
                if (game.CanTarget(seat, other) && (target < 0 || game.State.Hands[other].Count > game.State.Hands[target].Count)) target = other;
            }
            if (target < 0) return false;
            for (FuseCard card = FuseCard.Burger; card >= FuseCard.Gimme; card--)
            {
                if (!game.CanPlay(seat, card)) continue;
                move = Play(seat, card, target);
                return true;
            }
            return false;
        }

        // Often on top for the next player, but never when the bot itself draws again.
        private static int Hide(ShortFuseGame game, Pcg32 random)
        {
            int count = game.State.Deck.Count;
            if (game.State.TurnsLeft > 1) return count - random.Next(count / 2 + 1);
            return random.Next(100) < HideOnTopPercent ? 0 : random.Next(count + 1);
        }

        private static FuseCard LeastWanted(List<FuseCard> hand)
        {
            FuseCard least = hand[0];
            foreach (FuseCard card in hand)
            {
                if (WorthIn(hand, card) < WorthIn(hand, least)) least = card;
            }
            return least;
        }

        private static int WorthIn(List<FuseCard> hand, FuseCard card) =>
            Value[(int)card] + (ShortFuseGame.IsSnack(card) && hand.FindAll(held => held == card).Count == 2 ? 25 : 0);
    }
}
