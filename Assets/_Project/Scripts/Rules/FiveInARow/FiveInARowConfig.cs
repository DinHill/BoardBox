namespace BaseGame.Rules.FiveInARow
{
    /// <summary>How well a bot plays Five in a Row. The host picks it in the room.</summary>
    public enum FiveInARowLevel { Easy, Normal, Hard }

    /// <summary>The options and numbers of one match (design doc: Next games, Five in a Row).</summary>
    public sealed class FiveInARowConfig
    {
        /// <summary>Squares along one side of the paper.</summary>
        public int Size = 15;
        public bool Swap2;

        /// <summary>Exactly five does not win with the other player's marks at both ends. The edge is not a block.</summary>
        public bool IsBlockedRule = true;

        /// <summary>The first player with this many games wins the match.</summary>
        public int WinsNeeded = 2;

        /// <summary>After this many drawn games the match ends, and most games won wins.</summary>
        public int DrawLimit = 3;

        public FiveInARowLevel Level = FiveInARowLevel.Normal;

        /// <summary>What a possible five is worth with 0 to 4 marks already in it.</summary>
        public int[] LineWorth = { 1, 12, 120, 1500, 100000 };

        /// <summary>A bot's own lines count this much more than the lines it takes away, in percent.</summary>
        public int OwnPercent = 120;

        /// <summary>How often the Easy bot plays one of its next best squares on purpose, in percent.</summary>
        public int EasyMistakePercent = 30;

        /// <summary>How many squares the Easy bot's mistakes come from.</summary>
        public int EasyMistakeChoices = 8;

        /// <summary>How far each square's score is blurred, in percent, so no two games are the same.</summary>
        public int EasyBlurPercent = 60;
        public int BlurPercent = 5;

        /// <summary>How many fours in a row the Hard bot follows to find a forced win.</summary>
        public int SearchDepth = 7;

        /// <summary>The most positions one slice of the Hard bot's search looks at.</summary>
        public int SearchSlice = 300;

        /// <summary>How many squares the Hard bot looks at closely, one a slice.</summary>
        public int SearchChoices = 10;

        /// <summary>How many moves ahead it looks for each of them, and how many answers it tries every time.</summary>
        public int LookAhead = 4;
        public int LookAheadChoices = 6;
    }
}
