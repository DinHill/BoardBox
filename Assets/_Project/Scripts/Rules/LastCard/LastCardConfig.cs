using System;
using System.Collections.Generic;

namespace BaseGame.Rules.LastCard
{
    /// <summary>One line of the deck: a card, how many of it, and its points.</summary>
    [Serializable]
    public struct DeckLine
    {
        public CardKind Kind;
        public int Number;

        /// <summary>Copies of each colour, or of the one card when it is a Wild.</summary>
        public int Copies;
        public int Points;

        public DeckLine(CardKind kind, int number, int copies, int points)
        {
            Kind = kind;
            Number = number;
            Copies = copies;
            Points = points;
        }
    }

    /// <summary>The numbers and house rules of one Last Card game (design doc: Last Card, balance sheet: Last Card).</summary>
    public sealed class LastCardConfig
    {
        public int HandSize = 7;
        public int DrawTwo = 2;
        public int WildDrawFour = 4;
        public int LostChallengeExtra = 2;
        public int MissedCall = 2;
        public int RaceTarget = 500;
        public int MaxTurns = 400;
        public IReadOnlyList<DeckLine> Deck = StandardDeck();

        /// <summary>True: rounds repeat until someone has <see cref="RaceTarget"/> points.</summary>
        public bool IsRace;
        public bool Stacking = true;
        public bool Mix;
        public bool DoublePlay;
        public bool DrawUntilPlay;
        public bool SevenZero;
        public bool JumpIn;
        public bool NoChallenge;

        /// <summary>True when a Wild Draw Four has its colour limit and can be challenged.</summary>
        public bool HasChallenge => !Stacking && !NoChallenge;

        /// <summary>The classic 108 cards.</summary>
        public static DeckLine[] StandardDeck()
        {
            var deck = new DeckLine[15];
            for (int number = 0; number < 10; number++) deck[number] = new DeckLine(CardKind.Number, number, number == 0 ? 1 : 2, number);
            deck[10] = new DeckLine(CardKind.Skip, 0, 2, 20);
            deck[11] = new DeckLine(CardKind.Reverse, 0, 2, 20);
            deck[12] = new DeckLine(CardKind.DrawTwo, 0, 2, 20);
            deck[13] = new DeckLine(CardKind.Wild, 0, 4, 50);
            deck[14] = new DeckLine(CardKind.WildDrawFour, 0, 4, 50);
            return deck;
        }
    }
}
