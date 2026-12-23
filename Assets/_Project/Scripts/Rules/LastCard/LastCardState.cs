using System.Collections.Generic;

namespace BaseGame.Rules.LastCard
{
    /// <summary>What the game is waiting for.</summary>
    public enum LastCardStep
    {
        /// <summary>The player plays or draws. With a pending penalty: stacks or draws it.</summary>
        Turn,
        /// <summary>The player keeps or plays the card they drew.</summary>
        DrawnCard,
        PickColour,
        /// <summary>The player picks who to swap hands with after a 7.</summary>
        PickSwap,
        /// <summary>The player draws 4 or challenges the Wild Draw Four.</summary>
        Challenge,
        RoundOver,
        GameOver
    }

    /// <summary>Everything about one game, in plain data. Only <see cref="LastCardGame"/> changes it; tests set it up.</summary>
    public sealed class LastCardState
    {
        /// <summary>Stands for "nobody".</summary>
        public const int None = -1;

        public LastCardState(int players, Pcg32 random)
        {
            Random = random;
            Hands = new List<PlayingCard>[players];
            for (int seat = 0; seat < players; seat++) Hands[seat] = new List<PlayingCard>();
            Scores = new int[players];
            RecentColours = new CardColour?[players, 2];
        }

        public Pcg32 Random { get; }
        public List<PlayingCard>[] Hands { get; }

        /// <summary>The top of the deck is the last card of the list.</summary>
        public List<PlayingCard> Deck { get; } = new List<PlayingCard>();

        /// <summary>The top of the pile is the last card of the list.</summary>
        public List<PlayingCard> Discard { get; } = new List<PlayingCard>();

        /// <summary>Points race totals.</summary>
        public int[] Scores { get; }

        /// <summary>The colours each player played in their last two turns, newest first. Null: they did not play a colour.</summary>
        public CardColour?[,] RecentColours { get; }

        public LastCardStep Step;
        public int Turn;
        public int Direction = 1;
        public CardColour Colour;

        /// <summary>The colour in play before the last card: what a challenge is about.</summary>
        public CardColour ColourBefore;

        /// <summary>Cards the player whose turn it is has to draw, while a stack is building.</summary>
        public int Pending;
        public PlayingCard Drawn;

        /// <summary>How many copies the last play put down: 1, or 2 with Double play.</summary>
        public int Copies = 1;

        /// <summary>Who has one card and did not call, and can be caught.</summary>
        public int Exposed = None;

        /// <summary>Who called before playing.</summary>
        public int Called = None;

        /// <summary>Who played the Wild Draw Four that can be challenged, and whether it was a bluff.</summary>
        public int Accused = None;
        public bool IsBluff;

        public int Dealer;
        public int Round;
        public int TurnsPlayed;
        public int PassesInARow;

        /// <summary>The round's winner, or <see cref="None"/> when it stopped with a tie.</summary>
        public int Winner = None;
    }
}
