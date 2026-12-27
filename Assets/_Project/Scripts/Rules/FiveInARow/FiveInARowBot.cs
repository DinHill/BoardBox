using System;
using System.Collections.Generic;

namespace BaseGame.Rules.FiveInARow
{
    /// <summary>
    /// The computer player at three levels (design doc: Next games, Five in a Row, Bots). It thinks in slices:
    /// call <see cref="Begin"/>, then <see cref="Think"/> once a frame until it is true, so the game never stutters.
    /// </summary>
    public sealed class FiveInARowBot
    {
        private const int Won = 100000000;
        private const int MostPlies = 12;

        private readonly FiveInARowConfig config;
        private readonly Pcg32 random;
        private readonly int[] mine;
        private readonly int[] theirs;
        private readonly List<int> best = new List<int>();
        private readonly List<int> found = new List<int>();
        private readonly List<int>[] plans;
        private readonly List<int>[] attacks;
        private readonly List<int>[] answers;
        private FiveInARowBoard board;
        private int mark;
        private int next;
        private int looked;
        private bool isAttacking;
        private int choice;
        private int choiceWorth;

        public FiveInARowBot(FiveInARowConfig config, ulong seed)
        {
            this.config = config;
            random = new Pcg32(seed);
            mine = new int[config.Size * config.Size];
            theirs = new int[mine.Length];
            plans = new List<int>[MostPlies];
            for (int i = 0; i < plans.Length; i++) plans[i] = new List<int>();
            attacks = new List<int>[config.SearchDepth + 1];
            answers = new List<int>[config.SearchDepth + 1];
            for (int i = 0; i < attacks.Length; i++)
            {
                attacks[i] = new List<int>();
                answers[i] = new List<int>();
            }
        }

        /// <summary>The square to play, once <see cref="Think"/> is true.</summary>
        public int Square { get; private set; }

        /// <summary>Starts on a new decision. The board is used for the search and is the same again after every slice.</summary>
        public void Begin(FiveInARowBoard paper, int playing, FiveInARowLevel level)
        {
            board = paper;
            mark = playing;
            next = 0;
            isAttacking = false;
            Square = -1;
            if (board.Count == 0)
            {
                Square = Middle();
                return;
            }
            // Vary Hard's second X instead of repeating the same central forcing line.
            // This is a bot opening preference, never a restriction on a player's moves.
            if (level == FiveInARowLevel.Hard && playing == 0 && board.Count == 2 && SpreadOpening()) return;
            Rank(level == FiveInARowLevel.Easy ? config.EasyBlurPercent : config.BlurPercent);
            if (level == FiveInARowLevel.Easy && random.Next(100) < config.EasyMistakePercent)
            {
                Square = best[random.Next(Math.Min(config.EasyMistakeChoices, best.Count))];
                return;
            }
            // A win is never missed, and the other player's win is always blocked.
            board.WinningSquares(mark, found);
            if (found.Count == 0) board.WinningSquares(1 - mark, found);
            if (found.Count > 0) Square = best.Find(found.Contains);
            else if (level != FiveInARowLevel.Hard) Square = best[0];
            else
            {
                isAttacking = true;
                board.FourSquares(mark, attacks[config.SearchDepth]);
            }
        }

        /// <summary>One slice of thinking. True when <see cref="Square"/> is decided.</summary>
        public bool Think()
        {
            if (Square >= 0) return true;
            looked = 0;
            if (isAttacking)
            {
                // Is there a win where every move makes a four, so the other player can only answer?
                List<int> tries = attacks[config.SearchDepth];
                if (next < tries.Count)
                {
                    int attack = tries[next++];
                    if (Forces(mark, attack, config.SearchDepth)) Square = attack;
                    return Square >= 0;
                }
                isAttacking = false;
                next = 0;
                return false;
            }
            // One of the best squares a slice: what is it worth after the best answers of both players?
            int square = best[next];
            board.Set(square, mark);
            int worth = CanForce(1 - mark, config.SearchDepth - 1) ? -Won / 2 : -Search(1 - mark, config.LookAhead - 1, -Won, next == 0 ? Won : -choiceWorth, 1);
            board.Set(square, FiveInARowBoard.Empty);
            if (next == 0 || worth > choiceWorth)
            {
                choice = square;
                choiceWorth = worth;
            }
            if (++next < Math.Min(config.SearchChoices, best.Count)) return false;
            Square = choice;
            return true;
        }

        /// <summary>Thinks until the move is decided.</summary>
        public int Choose(FiveInARowBoard paper, int playing, FiveInARowLevel level)
        {
            Begin(paper, playing, level);
            while (!Think()) { }
            return Square;
        }

        // What the board is worth to the player whose move it is, after the best moves of both. Blocking a five costs no depth.
        private int Search(int player, int depth, int low, int high, int ply)
        {
            List<int> tries = plans[ply];
            board.WinningSquares(player, tries);
            if (tries.Count > 0) return Won - ply;
            board.WinningSquares(1 - player, tries);
            if (tries.Count > 1) return ply + 1 - Won;
            bool mustBlock = tries.Count == 1;
            if (ply + 1 >= MostPlies || (depth <= 0 && !mustBlock)) return board.Worth(player, config.LineWorth) - board.Worth(1 - player, config.LineWorth);
            if (!mustBlock) Best(player, config.LookAheadChoices, tries);
            for (int i = 0; i < tries.Count; i++)
            {
                board.Set(tries[i], player);
                int worth = -Search(1 - player, mustBlock ? depth : depth - 1, -high, -low, ply + 1);
                board.Set(tries[i], FiveInARowBoard.Empty);
                if (worth > low) low = worth;
                if (low >= high) break;
            }
            return low;
        }

        // The squares with the highest scores for this player, the best first.
        private void Best(int player, int count, List<int> into)
        {
            Array.Clear(mine, 0, mine.Length);
            board.Score(player, config.LineWorth, mine);
            board.Score(1 - player, config.LineWorth, mine);
            into.Clear();
            for (int square = 0; square < mine.Length; square++)
            {
                if (mine[square] == 0 || (into.Count == count && mine[square] <= mine[into[count - 1]])) continue;
                if (into.Count == count) into.RemoveAt(count - 1);
                int at = into.Count;
                while (at > 0 && mine[into[at - 1]] < mine[square]) at--;
                into.Insert(at, square);
            }
        }

        // True when this player, to move, wins by making a four every time.
        private bool CanForce(int player, int depth)
        {
            if (++looked > config.SearchSlice) return false;
            List<int> tries = attacks[depth];
            board.WinningSquares(player, tries);
            if (tries.Count > 0) return true;
            if (depth == 0) return false;
            // A win the other player is about to make has to be blocked, with a four of our own.
            board.WinningSquares(1 - player, tries);
            if (tries.Count > 1) return false;
            int must = tries.Count == 1 ? tries[0] : -1;
            board.FourSquares(player, tries);
            for (int i = 0; i < tries.Count; i++)
            {
                if (must >= 0 && tries[i] != must) continue;
                if (Forces(player, tries[i], depth)) return true;
            }
            return false;
        }

        // True when this four wins against every way to block it.
        private bool Forces(int player, int attack, int depth)
        {
            board.Set(attack, player);
            List<int> blocks = answers[depth];
            board.WinningSquares(player, blocks);
            bool wins = blocks.Count > 0;
            for (int i = 0; i < blocks.Count && wins; i++)
            {
                wins = !board.WinsAt(blocks[i], 1 - player);
                if (!wins) break;
                board.Set(blocks[i], 1 - player);
                wins = CanForce(player, depth - 1);
                board.Set(blocks[i], FiveInARowBoard.Empty);
            }
            board.Set(attack, FiveInARowBoard.Empty);
            return wins;
        }

        // Every empty square, the best first.
        private void Rank(int blur)
        {
            Array.Clear(mine, 0, mine.Length);
            Array.Clear(theirs, 0, theirs.Length);
            board.Score(mark, config.LineWorth, mine);
            board.Score(1 - mark, config.LineWorth, theirs);
            best.Clear();
            for (int square = 0; square < mine.Length; square++)
            {
                if (board[square] != FiveInARowBoard.Empty) continue;
                long worth = (long)mine[square] * config.OwnPercent / 100 + theirs[square];
                mine[square] = (int)(worth * (100 + random.Next(blur + 1) - blur / 2));
                best.Add(square);
            }
            best.Sort((a, b) => mine[a] != mine[b] ? mine[b].CompareTo(mine[a]) : a.CompareTo(b));
        }

        // The first mark: one of the nine squares in the middle.
        private bool SpreadOpening()
        {
            int first = 0;
            while (first < board.Squares && board[first] != mark) first++;
            if (first == board.Squares) return false;
            best.Clear();
            int x = first % board.Size, y = first / board.Size;
            for (int i = 0; i < board.Squares; i++)
            {
                int distance = Math.Max(Math.Abs(i % board.Size - x), Math.Abs(i / board.Size - y));
                if (distance == 3 && board[i] == FiveInARowBoard.Empty) best.Add(i);
            }
            if (best.Count == 0) return false;
            Square = best[random.Next(best.Count)];
            return true;
        }

        private int Middle()
        {
            int from = config.Size / 2 - 1;
            return (from + random.Next(3)) * config.Size + from + random.Next(3);
        }
    }
}
