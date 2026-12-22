using System;
using System.Collections.Generic;

namespace BaseGame.Gameplay.Draft
{
    public enum CardColour { Red, Blue, Green, Yellow, Wild }

    public enum CardKind { Number, Skip, Reverse, DrawTwo, Wild, WildDrawFour }

    /// <summary>One Last Card card.</summary>
    public readonly struct DraftCard
    {
        public DraftCard(CardColour colour, CardKind kind, int number = 0) { Colour = colour; Kind = kind; Number = number; }
        public CardColour Colour { get; }
        public CardKind Kind { get; }
        public int Number { get; }
        public bool IsWild => Colour == CardColour.Wild;
    }

    /// <summary>
    /// UI DRAFT ONLY: just enough of Last Card to make the table move, so its layout can be judged.
    /// It is not the rules: no stacking, challenge, scoring or house rules. LastCardRules replaces it in 0.0.2.
    /// Same seed, same game.
    /// </summary>
    public sealed class DraftTable
    {
        private const float OtherTurnTime = 1.4f;

        private readonly List<DraftCard> hand = new List<DraftCard>();
        private readonly int handSize;
        private readonly float turnLength;
        private int[] counts = Array.Empty<int>();
        private Random random = new Random(0);
        private float otherTimer;

        public DraftTable(int handSize, float turnLength)
        {
            this.handSize = handSize;
            this.turnLength = turnLength;
        }

        /// <summary>A card went from a player's place to the pile. Place 0 is you.</summary>
        public event Action<int, DraftCard> OnPlayed;

        /// <summary>A player took cards from the deck: place and how many.</summary>
        public event Action<int, int> OnDrawn;

        public event Action OnTurnChanged;

        /// <summary>Someone has no cards left.</summary>
        public event Action<int> OnFinished;

        public IReadOnlyList<DraftCard> Hand => hand;
        public IReadOnlyList<int> Counts => counts;
        public DraftCard Top { get; private set; }
        public CardColour ColourInPlay { get; private set; }
        public int Turn { get; private set; }
        public int Direction { get; private set; } = 1;
        public int DeckCount { get; private set; }
        public bool IsFinished { get; private set; }

        /// <summary>True while your Wild waits for you to pick a colour.</summary>
        public bool IsPickingColour { get; private set; }
        public bool IsYourTurn => Turn == 0 && !IsFinished && !IsPickingColour;

        /// <summary>1 at the start of a turn, 0 when the time is up.</summary>
        public float TurnLeft { get; private set; }

        public void Deal(int players, int seed)
        {
            random = new Random(seed);
            counts = new int[players];
            for (int i = 0; i < players; i++) counts[i] = handSize;
            hand.Clear();
            for (int i = 0; i < handSize; i++) hand.Add(RandomCard());
            Top = new DraftCard((CardColour)random.Next(4), CardKind.Number, random.Next(10));
            // The draft always deals you something to play first.
            hand[0] = new DraftCard(Top.Colour, CardKind.Number, (Top.Number + 3) % 10);
            SortHand();
            ColourInPlay = Top.Colour;
            DeckCount = 108 - players * handSize - 1;
            Direction = 1;
            IsFinished = false;
            IsPickingColour = false;
            SetTurn(0);
        }

        public bool IsPlayable(DraftCard card) =>
            card.IsWild || card.Colour == ColourInPlay || (!Top.IsWild && card.Kind == Top.Kind && card.Number == Top.Number);

        /// <summary>Plays a card from your hand. False if it is not your turn or the card does not match.</summary>
        public bool Play(int index)
        {
            if (!IsYourTurn || index < 0 || index >= hand.Count || !IsPlayable(hand[index])) return false;
            DraftCard card = hand[index];
            hand.RemoveAt(index);
            counts[0] = hand.Count;
            Put(0, card);
            if (IsFinished) return true;
            if (card.IsWild) IsPickingColour = true;
            else Advance(card);
            return true;
        }

        /// <summary>Finishes your Wild with the colour you picked.</summary>
        public void PickColour(CardColour colour)
        {
            if (!IsPickingColour || colour == CardColour.Wild) return;
            IsPickingColour = false;
            ColourInPlay = colour;
            Advance(Top);
        }

        /// <summary>Draws one card and ends your turn.</summary>
        public bool Draw()
        {
            if (!IsYourTurn) return false;
            Give(0, 1);
            Advance(null);
            return true;
        }

        public void Tick(float deltaTime)
        {
            if (IsFinished || counts.Length == 0) return;

            TurnLeft = Math.Max(0f, TurnLeft - deltaTime / turnLength);
            if (Turn == 0)
            {
                if (TurnLeft > 0f) return;
                if (IsPickingColour) PickColour(CardColour.Red);
                else Draw();
                return;
            }

            otherTimer -= deltaTime;
            if (otherTimer <= 0f) MoveOther();
        }

        private void MoveOther()
        {
            int place = Turn;
            if (random.NextDouble() < 0.25)
            {
                Give(place, 1);
                Advance(null);
                return;
            }

            counts[place]--;
            double kind = random.NextDouble();
            var card = new DraftCard(ColourInPlay,
                kind < 0.08 ? CardKind.Skip : kind < 0.16 ? CardKind.Reverse : kind < 0.24 ? CardKind.DrawTwo : CardKind.Number,
                kind < 0.24 ? 0 : random.Next(10));
            if (kind > 0.7) card = new DraftCard((CardColour)random.Next(4), Top.IsWild ? CardKind.Number : Top.Kind, Top.Number);
            Put(place, card);
            if (!IsFinished) Advance(card);
        }

        private void Put(int place, DraftCard card)
        {
            Top = card;
            if (!card.IsWild) ColourInPlay = card.Colour;
            OnPlayed?.Invoke(place, card);
            if (counts[place] > 0) return;
            IsFinished = true;
            OnFinished?.Invoke(place);
        }

        private void Advance(DraftCard? played)
        {
            if (played?.Kind == CardKind.Reverse) Direction = -Direction;
            int next = Step(Turn);
            if (played?.Kind == CardKind.DrawTwo) Give(next, 2);
            if (played?.Kind == CardKind.WildDrawFour) Give(next, 4);
            bool skips = played?.Kind is CardKind.Skip or CardKind.DrawTwo or CardKind.WildDrawFour
                || (played?.Kind == CardKind.Reverse && counts.Length == 2);
            SetTurn(skips ? Step(next) : next);
        }

        private int Step(int place) => (place + Direction + counts.Length) % counts.Length;

        private void Give(int place, int cards)
        {
            DeckCount = Math.Max(1, DeckCount - cards);
            counts[place] += cards;
            if (place == 0)
            {
                for (int i = 0; i < cards; i++) hand.Add(RandomCard());
                SortHand();
            }
            OnDrawn?.Invoke(place, cards);
        }

        private void SetTurn(int place)
        {
            Turn = place;
            TurnLeft = 1f;
            otherTimer = OtherTurnTime;
            OnTurnChanged?.Invoke();
        }

        private void SortHand() =>
            hand.Sort((a, b) => a.Colour != b.Colour ? a.Colour.CompareTo(b.Colour)
                : a.Kind != b.Kind ? a.Kind.CompareTo(b.Kind) : a.Number.CompareTo(b.Number));

        private DraftCard RandomCard()
        {
            int roll = random.Next(108);
            var colour = (CardColour)random.Next(4);
            if (roll < 76) return new DraftCard(colour, CardKind.Number, random.Next(10));
            if (roll < 84) return new DraftCard(colour, CardKind.Skip);
            if (roll < 92) return new DraftCard(colour, CardKind.Reverse);
            if (roll < 100) return new DraftCard(colour, CardKind.DrawTwo);
            return new DraftCard(CardColour.Wild, roll < 104 ? CardKind.Wild : CardKind.WildDrawFour);
        }
    }
}
