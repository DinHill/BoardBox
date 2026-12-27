using System.Collections.Generic;

namespace BaseGame.Rules.FiveInARow
{
    public enum FiveInARowStep { Play, BetweenGames, MatchOver }

    public enum FiveInARowEventKind { Placed, Won, Drawn, NextGame, MatchOver }

    /// <summary>One thing that happened, for the table to show.</summary>
    public readonly struct FiveInARowEvent
    {
        public FiveInARowEvent(FiveInARowEventKind kind, int seat, int square = -1)
        {
            Kind = kind;
            Seat = seat;
            Square = square;
        }

        public FiveInARowEventKind Kind { get; }
        public int Seat { get; }
        public int Square { get; }
    }

    /// <summary>Everything about one match, in plain data. Only <see cref="FiveInARowGame"/> changes it; tests set it up.</summary>
    public sealed class FiveInARowState
    {
        public const int None = -1;

        /// <summary>The two seats at the paper: X, then O. X starts.</summary>
        public readonly int[] Playing = new int[2];

        /// <summary>Everyone else, the next one first.</summary>
        public readonly List<int> Queue = new List<int>();

        public int[] Wins;
        public FiveInARowBoard Board;
        public FiveInARowStep Step;

        /// <summary>The mark that plays now: 0 for X, 1 for O.</summary>
        public int Turn;
        public int LastSquare = None;

        /// <summary>The winner of the game that just ended, or none after a draw.</summary>
        public int GameWinner = None;

        /// <summary>The ends of the winning line.</summary>
        public int LineFrom = None;
        public int LineTo = None;
        public int GameNumber = 1;
        public int Draws;

        /// <summary>Counts every decision of the match, so timers know when a new one starts.</summary>
        public int MoveNumber;
    }

    /// <summary>
    /// The rules of Five in a Row, or cờ caro (design doc: Next games). With two players it is a match of several games.
    /// With more, the winner stays on and the others queue. The first player with enough games wins the match.
    /// </summary>
    public sealed class FiveInARowGame
    {
        private readonly List<FiveInARowEvent> events = new List<FiveInARowEvent>();
        private readonly List<int> history = new List<int>();

        public FiveInARowGame(FiveInARowConfig config, int players, ulong seed, bool soloPractice = false)
        {
            Config = config;
            Players = players;
            State = new FiveInARowState { Wins = new int[players], Board = new FiveInARowBoard(config.Size, config.IsBlockedRule) };
            var random = new Pcg32(seed);
            int first = random.Next(2);
            var order = new int[players];
            for (int seat = 0; seat < players; seat++) order[seat] = seat;
            // Never derive this order from connection status. Rejoining clients must replay the same queue.
            if (players > 2 && !soloPractice) random.Shuffle(order);
            State.Playing[0] = order[first];
            State.Playing[1] = order[1 - first];
            for (int i = 2; i < players; i++) State.Queue.Add(order[i]);
        }

        public FiveInARowConfig Config { get; }
        public FiveInARowState State { get; }
        public int Players { get; }
        public bool IsOver => State.Step == FiveInARowStep.MatchOver;

        /// <summary>The seat that places the next mark.</summary>
        public int Decider => State.Playing[State.Turn];

        /// <summary>What the last move did.</summary>
        public IReadOnlyList<FiveInARowEvent> Events => events;

        /// <summary>Every square that was marked, over all games.</summary>
        public IReadOnlyList<int> History => history;

        /// <summary>The mark a seat plays with now: 0 for X, 1 for O, or none while it waits.</summary>
        public int MarkOf(int seat) => State.Playing[0] == seat ? 0 : State.Playing[1] == seat ? 1 : FiveInARowState.None;

        /// <summary>Places a mark. False when it is not this seat's turn or the square is taken.</summary>
        public bool Place(int seat, int square)
        {
            FiveInARowState s = State;
            if (s.Step != FiveInARowStep.Play || seat != Decider || square < 0 || square >= s.Board.Squares || s.Board[square] != FiveInARowBoard.Empty) return false;
            events.Clear();
            history.Add(square);
            s.Board.Set(square, s.Turn);
            s.LastSquare = square;
            s.MoveNumber++;
            events.Add(new FiveInARowEvent(FiveInARowEventKind.Placed, seat, square));
            if (s.Board.WinsAt(square, s.Turn, out s.LineFrom, out s.LineTo))
            {
                s.Wins[seat]++;
                s.GameWinner = seat;
                events.Add(new FiveInARowEvent(FiveInARowEventKind.Won, seat));
                EndGame(s.Wins[seat] >= Config.WinsNeeded);
            }
            else if (!s.Board.CanAnyoneWin())
            {
                s.Draws++;
                events.Add(new FiveInARowEvent(FiveInARowEventKind.Drawn, FiveInARowState.None));
                // With more players the queue brings somebody new after every draw.
                EndGame(Players == 2 && s.Draws >= Config.DrawLimit);
            }
            else s.Turn = 1 - s.Turn;
            return true;
        }

        /// <summary>Clears the paper and seats the next two players. False while a game runs.</summary>
        public bool StartNext()
        {
            FiveInARowState s = State;
            if (s.Step != FiveInARowStep.BetweenGames) return false;
            events.Clear();
            int starts, stays;
            if (s.Queue.Count > 0)
            {
                // The loser leaves the table. After a draw it is O, who has been there longer.
                int leaves = s.GameWinner == s.Playing[1] ? s.Playing[0] : s.Playing[1];
                stays = s.Playing[0] == leaves ? s.Playing[1] : s.Playing[0];
                starts = s.Queue[0];
                s.Queue.RemoveAt(0);
                s.Queue.Add(leaves);
            }
            else
            {
                // The loser starts. After a draw it is O, who did not start the last one.
                starts = s.GameWinner == s.Playing[1] ? s.Playing[0] : s.Playing[1];
                stays = s.Playing[0] == starts ? s.Playing[1] : s.Playing[0];
            }
            s.Playing[0] = starts;
            s.Playing[1] = stays;
            s.Board.Clear();
            s.Turn = 0;
            s.LastSquare = s.LineFrom = s.LineTo = s.GameWinner = FiveInARowState.None;
            s.GameNumber++;
            s.MoveNumber++;
            s.Step = FiveInARowStep.Play;
            events.Add(new FiveInARowEvent(FiveInARowEventKind.NextGame, starts));
            return true;
        }

        /// <summary>The place of a seat by games won: 1 for the best, and the same for equal scores.</summary>
        public int PlaceOf(int seat)
        {
            int place = 1;
            foreach (int wins in State.Wins)
            {
                if (wins > State.Wins[seat]) place++;
            }
            return place;
        }

        private void EndGame(bool isMatchOver)
        {
            State.Step = isMatchOver ? FiveInARowStep.MatchOver : FiveInARowStep.BetweenGames;
            if (isMatchOver) events.Add(new FiveInARowEvent(FiveInARowEventKind.MatchOver, State.GameWinner));
        }
    }
}
