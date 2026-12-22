using System;
using System.Collections.Generic;

namespace BaseGame.Rules.LastCard
{
    /// <summary>
    /// The computer player and the safe moves (design doc: Last Card, Bots, and Timers and safe moves).
    /// A bot looks only at its own hand and at what everyone can see.
    /// </summary>
    public static class LastCardBot
    {
        private const int FewCards = 2;

        /// <summary>The move a bot makes when it has to decide.</summary>
        public static LastCardMove Choose(LastCardGame game, int seat)
        {
            LastCardState s = game.State;
            switch (s.Step)
            {
                case LastCardStep.PickColour:
                case LastCardStep.PickSwap:
                    return SafeMove(game, seat);
                case LastCardStep.Challenge:
                    return new LastCardMove(seat, IsSuspicious(s) ? LastCardAction.Challenge : LastCardAction.Draw);
                case LastCardStep.DrawnCard:
                    bool wouldBluff = s.Drawn.Kind == CardKind.WildDrawFour && game.WouldBluff(seat);
                    return wouldBluff ? new LastCardMove(seat, LastCardAction.Keep) : Play(seat, s.Drawn);
            }

            List<PlayingCard> hand = s.Hands[seat];
            bool canDrawFour = !game.WouldBluff(seat);
            bool nextIsClose = s.Hands[game.SeatAfter(seat)].Count <= FewCards;
            PlayingCard? best = null;
            int bestScore = int.MinValue;
            foreach (PlayingCard card in hand)
            {
                if (!game.Fits(card) || (card.Kind == CardKind.WildDrawFour && !canDrawFour)) continue;
                int score = Score(card, s, hand, nextIsClose, game);
                if (score <= bestScore) continue;
                best = card;
                bestScore = score;
            }
            return best.HasValue ? Play(seat, best.Value) : new LastCardMove(seat, LastCardAction.Draw);
        }

        /// <summary>What the game does for a player whose time is up.</summary>
        public static LastCardMove SafeMove(LastCardGame game, int seat)
        {
            LastCardState s = game.State;
            switch (s.Step)
            {
                case LastCardStep.DrawnCard:
                    return new LastCardMove(seat, LastCardAction.Keep);
                case LastCardStep.PickColour:
                    return new LastCardMove(seat, LastCardAction.PickColour, colour: FavouriteColour(s.Hands[seat]));
                case LastCardStep.PickSwap:
                    return new LastCardMove(seat, LastCardAction.PickSwap, target: FewestCards(game, seat));
                case LastCardStep.Turn when s.Pending == 0:
                    return new LastCardMove(seat, LastCardAction.DrawAndKeep);
                default:
                    return new LastCardMove(seat, LastCardAction.Draw);
            }
        }

        // Each priority of the design doc is a step of 1000, so a later one never beats an earlier one.
        private static int Score(PlayingCard card, LastCardState s, List<PlayingCard> hand, bool nextIsClose, LastCardGame game)
        {
            if (s.Pending > 0) return card.Kind == CardKind.DrawTwo ? 1 : 0;
            if (nextIsClose)
            {
                if (card.Kind == CardKind.DrawTwo) return 6000;
                if (card.Kind == CardKind.Skip) return 5900;
                if (card.Kind == CardKind.WildDrawFour) return 5800;
            }
            if (card.Kind == CardKind.WildDrawFour) return 1000;
            if (card.IsWild) return 2000;
            if (card.Colour == s.Colour) return 4000 + Points(card, game);
            return 3000 + hand.FindAll(other => other.Colour == card.Colour).Count;
        }

        private static int Points(PlayingCard card, LastCardGame game)
        {
            foreach (DeckLine line in game.Config.Deck)
            {
                if (line.Kind == card.Kind && line.Number == card.Number) return line.Points;
            }
            return 0;
        }

        // The player showed this colour a moment ago, so they may still hold it.
        private static bool IsSuspicious(LastCardState s)
        {
            // Newest first is the Wild Draw Four itself, so look at the turn before it too.
            CardColour? before = s.RecentColours[s.Accused, 1];
            return before.HasValue && before.Value == ColourBefore(s);
        }

        private static CardColour ColourBefore(LastCardState s)
        {
            for (int i = s.Discard.Count - 2; i >= 0; i--)
            {
                if (!s.Discard[i].IsWild) return s.Discard[i].Colour;
            }
            return CardColour.Wild;
        }

        private static CardColour FavouriteColour(List<PlayingCard> hand)
        {
            var counts = new int[4];
            foreach (PlayingCard card in hand)
            {
                if (!card.IsWild) counts[(int)card.Colour]++;
            }
            int best = 0;
            for (int colour = 1; colour < counts.Length; colour++)
            {
                if (counts[colour] > counts[best]) best = colour;
            }
            return (CardColour)best;
        }

        private static int FewestCards(LastCardGame game, int seat)
        {
            int best = game.SeatAfter(seat);
            for (int steps = 2; steps < game.Players; steps++)
            {
                int other = game.SeatAfter(seat, steps);
                if (game.State.Hands[other].Count < game.State.Hands[best].Count) best = other;
            }
            return best;
        }

        private static LastCardMove Play(int seat, PlayingCard card) => new LastCardMove(seat, LastCardAction.Play, card);
    }
}
