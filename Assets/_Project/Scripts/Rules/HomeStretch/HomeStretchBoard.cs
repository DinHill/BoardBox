namespace BaseGame.Rules.HomeStretch
{
    /// <summary>
    /// The 15 by 15 board: which cell every step of every colour is on. Colours are 0 red, 1 blue, 2 green
    /// and 3 yellow, clockwise from the top left corner. Cells count from the top left, column then row.
    /// </summary>
    public static class HomeStretchBoard
    {
        /// <summary>The step of a horse that is still in its stable.</summary>
        public const int Stable = -1;
        public const int TrackLength = 52;

        /// <summary>The last track step, in the middle of the player's own arm.</summary>
        public const int Gate = 50;

        /// <summary>The centre, the sixth square of the home column.</summary>
        public const int Home = 56;
        public const int ColumnLength = Home - Gate;
        public const int Size = 15;
        public const int Colours = 4;
        private const int SquaresPerSide = 13;
        private const int StarStep = 8;

        private static readonly (int X, int Y)[] Track =
        {
            (1, 6), (2, 6), (3, 6), (4, 6), (5, 6), (6, 5), (6, 4), (6, 3), (6, 2), (6, 1), (6, 0), (7, 0), (8, 0),
            (8, 1), (8, 2), (8, 3), (8, 4), (8, 5), (9, 6), (10, 6), (11, 6), (12, 6), (13, 6), (14, 6), (14, 7), (14, 8),
            (13, 8), (12, 8), (11, 8), (10, 8), (9, 8), (8, 9), (8, 10), (8, 11), (8, 12), (8, 13), (8, 14), (7, 14), (6, 14),
            (6, 13), (6, 12), (6, 11), (6, 10), (6, 9), (5, 8), (4, 8), (3, 8), (2, 8), (1, 8), (0, 8), (0, 7), (0, 6)
        };

        /// <summary>The colours that play, by number of players: two sit opposite each other.</summary>
        public static int ColourOf(int seat, int players) => players == 2 ? seat * 2 : seat;

        public static int StartIndex(int colour) => colour * SquaresPerSide;

        /// <summary>The track square of a step from 0 to the gate.</summary>
        public static int IndexOf(int colour, int step) => (StartIndex(colour) + step) % TrackLength;

        /// <summary>True for the four start squares and the four stars.</summary>
        public static bool IsSafe(int index) => index % SquaresPerSide == 0 || IsStar(index);

        public static bool IsStar(int index) => index % SquaresPerSide == StarStep;

        /// <summary>The cell of a track square, 0 to 51.</summary>
        public static (int X, int Y) TrackCell(int index) => Track[index];

        /// <summary>The cell of any step from 0 to <see cref="Home"/>.</summary>
        public static (int X, int Y) CellOf(int colour, int step)
        {
            if (step <= Gate) return Track[IndexOf(colour, step)];
            int along = step - Gate;
            return colour switch
            {
                0 => (along, 7),
                1 => (7, along),
                2 => (Size - 1 - along, 7),
                _ => (7, Size - 1 - along)
            };
        }
    }
}
