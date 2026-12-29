namespace BaseGame.Rules.HomeStretch
{
    /// <summary>The rule set and options of one game (design doc: Home Stretch, balance sheet: Home Stretch).</summary>
    public sealed class HomeStretchConfig
    {
        public bool IsVietnamese;
        public bool TwoDice;
        public int Horses = 4;
        public bool ExtraAfterCapture;
        public bool ExtraAfterHome;

        /// <summary>The only possible move is made for the player. The match does it, not the rules.</summary>
        public bool AutoMove = true;

        /// <summary>This many bonus numbers in a row: the last one is not played and the turn ends.</summary>
        public int BonusLimit = 3;

        /// <summary>True when this number brings a horse out of the stable. The same numbers give another roll.</summary>
        public bool IsBonus(int roll) => roll == 6 || (IsVietnamese && roll == 1);
    }

    public enum HomeStretchStep { Roll, Move, GameOver }

    /// <summary>Why a horse cannot use a roll.</summary>
    public enum HomeStretchBlock
    {
        None,
        NeedsBonus,
        /// <summary>One of the player's own horses stands on the start square.</summary>
        StartTaken,
        /// <summary>A horse stands on the way, or one of the player's own on the last square.</summary>
        InTheWay,
        TooFar,
        /// <summary>The Vietnamese column is climbed one number at a time.</summary>
        NeedsNextNumber,
        AlreadyHome
    }

    /// <summary>Everything about one game, in plain data. Only <see cref="HomeStretchGame"/> changes it; tests set it up.</summary>
    public sealed class HomeStretchState
    {
        public const int None = -1;

        public HomeStretchState(int players, int horses, Pcg32 random)
        {
            Random = random;
            Steps = new int[players, horses];
            Captures = new int[players];
            for (int seat = 0; seat < players; seat++)
            {
                for (int horse = 0; horse < horses; horse++) Steps[seat, horse] = HomeStretchBoard.Stable;
            }
        }

        public Pcg32 Random { get; }

        /// <summary>How far each horse is from its own start square, or <see cref="HomeStretchBoard.Stable"/>.</summary>
        public int[,] Steps { get; }

        /// <summary>Opponent horses each player has sent back.</summary>
        public int[] Captures { get; }

        public HomeStretchStep Step;
        public int Turn;

        /// <summary>The number on the die, or 0 before the first roll.</summary>
        public int Roll;
        public int SecondRoll;
        public bool FirstUsed, SecondUsed;
        internal bool ExtraRoll;
        public int Face(bool second) => second ? SecondRoll : Roll;

        /// <summary>Bonus numbers in a row in this turn.</summary>
        public int BonusInARow;

        /// <summary>Counts every chance to roll, so timers know when a new one starts.</summary>
        public int RollNumber;
        public int Winner = None;
    }

    public enum HomeStretchAction { Roll, Move, MoveSecond }

    /// <summary>What one player wants to do. A game's moves, in order, replay it.</summary>
    public readonly struct HomeStretchMove
    {
        public HomeStretchMove(int seat, HomeStretchAction action, int horse = 0)
        {
            Seat = seat;
            Action = action;
            Horse = horse;
        }

        public int Seat { get; }
        public HomeStretchAction Action { get; }
        public int Horse { get; }

        public override string ToString() => Seat + " " + Action + " " + Horse;
    }

    public enum HomeStretchEventKind { Rolled, TooManyBonus, NoMove, Moved, Captured, ReachedHome, RollAgain, Won }

    /// <summary>One thing that happened, for the table to show.</summary>
    public readonly struct HomeStretchEvent
    {
        public HomeStretchEvent(HomeStretchEventKind kind, int seat, int horse = 0, int from = 0, int to = 0)
        {
            Kind = kind;
            Seat = seat;
            Horse = horse;
            From = from;
            To = to;
        }

        public HomeStretchEventKind Kind { get; }
        public int Seat { get; }
        public int Horse { get; }

        /// <summary>The step a horse moved from.</summary>
        public int From { get; }

        /// <summary>The step a horse moved to, or the first die on a roll.</summary>
        public int To { get; }
    }
}
