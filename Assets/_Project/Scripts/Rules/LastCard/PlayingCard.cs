using System;

namespace BaseGame.Rules.LastCard
{
    public enum CardColour { Red, Blue, Green, Yellow, Wild }

    public enum CardKind { Number, Skip, Reverse, DrawTwo, Wild, WildDrawFour }

    /// <summary>One Last Card card. Two cards with the same colour and value are equal.</summary>
    public readonly struct PlayingCard : IEquatable<PlayingCard>
    {
        public PlayingCard(CardColour colour, CardKind kind, int number = 0)
        {
            Colour = colour;
            Kind = kind;
            Number = number;
        }

        public CardColour Colour { get; }
        public CardKind Kind { get; }
        public int Number { get; }

        /// <summary>True for Wild and Wild Draw Four, which have no colour of their own.</summary>
        public bool IsWild => Colour == CardColour.Wild;

        /// <summary>True when both show the same number or symbol, whatever their colours.</summary>
        public bool SameValue(PlayingCard other) => Kind == other.Kind && Number == other.Number;

        public bool Equals(PlayingCard other) => Colour == other.Colour && SameValue(other);
        public override bool Equals(object other) => other is PlayingCard card && Equals(card);
        public override int GetHashCode() => ((int)Colour * 6 + (int)Kind) * 10 + Number;
        public override string ToString() => Kind == CardKind.Number ? Colour + " " + Number : IsWild ? Kind.ToString() : Colour + " " + Kind;
    }
}
