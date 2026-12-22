namespace BaseGame.Rules.LastCard
{
    public enum LastCardAction
    {
        Play,
        /// <summary>Double play: two identical cards together.</summary>
        PlayTwo,
        /// <summary>Draw a card, the whole penalty, or the 4 of a Wild Draw Four.</summary>
        Draw,
        /// <summary>Draw one card and end the turn: what the game does when the time is up.</summary>
        DrawAndKeep,
        Keep,
        PickColour,
        PickSwap,
        Challenge,
        CallLastCard,
        Catch,
        JumpIn,
        NextRound
    }

    /// <summary>What one player wants to do. A game's moves, in order, replay it.</summary>
    public readonly struct LastCardMove
    {
        public LastCardMove(int seat, LastCardAction action, PlayingCard card = default, CardColour colour = default, int target = LastCardState.None)
        {
            Seat = seat;
            Action = action;
            Card = card;
            Colour = colour;
            Target = target;
        }

        public int Seat { get; }
        public LastCardAction Action { get; }
        public PlayingCard Card { get; }
        public CardColour Colour { get; }
        public int Target { get; }

        public override string ToString() => Seat + " " + Action + " " + Card + " " + Colour + " " + Target;
    }

    public enum LastCardEventKind
    {
        RoundStarted, Played, ColourPicked, Drew, Passed, Skipped, Reversed, HandsSwapped, HandsPassed,
        Called, Caught, ChallengeWon, ChallengeLost, Reshuffled, RoundWon, RoundTied
    }

    /// <summary>One thing that happened, for the table to show. <see cref="Count"/> is a number of cards or points.</summary>
    public readonly struct LastCardEvent
    {
        public LastCardEvent(LastCardEventKind kind, int seat, int target = LastCardState.None, int count = 0, PlayingCard card = default)
        {
            Kind = kind;
            Seat = seat;
            Target = target;
            Count = count;
            Card = card;
        }

        public LastCardEventKind Kind { get; }
        public int Seat { get; }
        public int Target { get; }
        public int Count { get; }
        public PlayingCard Card { get; }
    }
}
