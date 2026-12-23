using System.Collections.Generic;

namespace BaseGame.Rules.FiveInARow
{
    /// <summary>
    /// The paper with its marks, and everything the rules and the bots ask about lines. Mark 0 is X, mark 1 is O.
    /// A square is a number: column + row × size.
    /// </summary>
    public sealed class FiveInARowBoard
    {
        public const int Empty = -1;
        public const int Line = 5;
        private const int Edge = -2;

        // One square wider on every side, so looking past the edge needs no check.
        private readonly int[] marks;
        private readonly int[] places;
        private readonly int[] squares;
        private readonly int[] steps;
        private readonly List<(int Start, int Step)> fives = new List<(int, int)>();
        private readonly bool isBlockedRule;

        public FiveInARowBoard(int size, bool isBlockedRule)
        {
            Size = size;
            this.isBlockedRule = isBlockedRule;
            int wide = size + 2;
            steps = new[] { 1, wide, wide + 1, wide - 1 };
            marks = new int[wide * wide];
            squares = new int[wide * wide];
            places = new int[size * size];
            for (int i = 0; i < marks.Length; i++) marks[i] = Edge;
            for (int square = 0; square < places.Length; square++)
            {
                places[square] = (square / size + 1) * wide + square % size + 1;
                squares[places[square]] = square;
            }
            Clear();
            foreach (int step in steps)
            {
                foreach (int place in places)
                {
                    if (IsOnPaper(place, step)) fives.Add((place, step));
                }
            }
        }

        public int Size { get; }
        public int Squares => places.Length;

        /// <summary>How many marks are on the paper.</summary>
        public int Count { get; private set; }

        /// <summary>The mark on a square: 0, 1 or <see cref="Empty"/>.</summary>
        public int this[int square] => marks[places[square]];

        public void Clear()
        {
            foreach (int place in places) marks[place] = Empty;
            Count = 0;
        }

        public void Set(int square, int mark)
        {
            int was = marks[places[square]];
            if (was == Empty && mark != Empty) Count++;
            else if (was != Empty && mark == Empty) Count--;
            marks[places[square]] = mark;
        }

        /// <summary>True when this mark on this square makes a winning line.</summary>
        public bool WinsAt(int square, int mark) => WinsAt(square, mark, out _, out _);

        /// <param name="from">The first square of the winning line.</param>
        /// <param name="to">The last square of the winning line.</param>
        public bool WinsAt(int square, int mark, out int from, out int to)
        {
            int place = places[square];
            foreach (int step in steps)
            {
                int ahead = place;
                while (marks[ahead + step] == mark) ahead += step;
                int behind = place;
                while (marks[behind - step] == mark) behind -= step;
                int length = (ahead - behind) / step + 1;
                if (length < Line || (length == Line && IsBlocked(behind - step, ahead + step, mark))) continue;
                from = squares[behind];
                to = squares[ahead];
                return true;
            }
            from = to = -1;
            return false;
        }

        /// <summary>Lists every empty square where this mark wins at once.</summary>
        public void WinningSquares(int mark, List<int> found) => Find(mark, Line - 1, found, true);

        /// <summary>Lists every empty square that gives this mark four in one five.</summary>
        public void FourSquares(int mark, List<int> found) => Find(mark, Line - 2, found, false);

        /// <summary>Adds up what every empty square is worth for one mark: all the fives it could still be part of.</summary>
        public void Score(int mark, int[] worth, int[] scores)
        {
            foreach ((int start, int step) in fives)
            {
                int count = CountIn(start, step, mark);
                if (count < 0 || IsBlocked(start - step, start + Line * step, mark)) continue;
                for (int i = 0, place = start; i < Line; i++, place += step)
                {
                    if (marks[place] == Empty) scores[squares[place]] += worth[count];
                }
            }
        }

        /// <summary>False when no five is possible any more for either player, so the game is a draw before the paper is full.</summary>
        public bool CanAnyoneWin()
        {
            foreach ((int start, int step) in fives)
            {
                for (int mark = 0; mark < 2; mark++)
                {
                    if (CountIn(start, step, mark) >= 0 && !IsBlocked(start - step, start + Line * step, mark)) return true;
                }
            }
            return false;
        }

        /// <summary>What all the fives this mark can still make are worth together.</summary>
        public int Worth(int mark, int[] worth)
        {
            int total = 0;
            foreach ((int start, int step) in fives)
            {
                int count = CountIn(start, step, mark);
                if (count > 0 && count < Line && !IsBlocked(start - step, start + Line * step, mark)) total += worth[count];
            }
            return total;
        }

        private void Find(int mark, int count, List<int> found, bool mustWin)
        {
            found.Clear();
            foreach ((int start, int step) in fives)
            {
                if (CountIn(start, step, mark) != count) continue;
                for (int i = 0, place = start; i < Line; i++, place += step)
                {
                    int square = squares[place];
                    if (marks[place] == Empty && !found.Contains(square) && (!mustWin || WinsAt(square, mark))) found.Add(square);
                }
            }
        }

        // The marks of one kind in a five, or -1 when the other player is in it too.
        private int CountIn(int start, int step, int mark)
        {
            int count = 0;
            for (int i = 0, place = start; i < Line; i++, place += step)
            {
                int here = marks[place];
                if (here == mark) count++;
                else if (here != Empty) return -1;
            }
            return count;
        }

        private bool IsBlocked(int before, int after, int mark) => isBlockedRule && marks[before] == 1 - mark && marks[after] == 1 - mark;

        private bool IsOnPaper(int place, int step)
        {
            for (int i = 0; i < Line; i++, place += step)
            {
                if (place >= marks.Length || marks[place] == Edge) return false;
            }
            return true;
        }
    }
}
