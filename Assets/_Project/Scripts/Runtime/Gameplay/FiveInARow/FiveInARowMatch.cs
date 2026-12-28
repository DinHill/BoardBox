using System.Collections.Generic;
using BaseGame.Data;
using BaseGame.Gameplay.Draft;
using BaseGame.Rules.FiveInARow;

namespace BaseGame.Gameplay
{
    /// <summary>A mark on a square, or from seat -1 the next sheet of paper.</summary>
    public readonly struct FiveInARowMove
    {
        public FiveInARowMove(int seat, int square = FiveInARowState.None)
        {
            Seat = seat;
            Square = square;
        }

        public int Seat { get; }
        public int Square { get; }
    }

    /// <summary>
    /// One match of Five in a Row with timers and bots (design doc: Next games). After every game it
    /// waits a moment, then seats the next two players by itself.
    /// </summary>
    public sealed class FiveInARowMatch : BoardMatch<FiveInARowMove>
    {
        private readonly FiveInARowBot bot;
        private long thinkingAbout = -1;
        private float paused;

        public FiveInARowMatch(FiveInARowConfig config, IReadOnlyList<bool> isBot, MatchTiming timing, TurnSpeed speed, ulong seed, bool soloPractice = false)
            : base(isBot, timing, speed, seed)
        {
            Game = new FiveInARowGame(config, isBot.Count, seed, soloPractice);
            // Its own generator, so the bots never change who starts.
            bot = new FiveInARowBot(config, seed ^ 0x2545F4914F6CDD1DUL);
        }

        public FiveInARowGame Game { get; }
        public override bool IsOver => Game.IsOver;
        public override int Decider => Game.Decider;

        /// <summary>The room's settings on top of the rules' numbers.</summary>
        public static FiveInARowConfig ConfigFor(FiveInARowRules rules, DraftRoom room)
        {
            FiveInARowConfig config = rules.ToConfig();
            config.Swap2 = room.IsOn(RoomOptions.Swap2);
            config.IsBlockedRule = room.IsOn(RoomOptions.BlockedEnds);
            config.WinsNeeded = room.Choice(RoomOptions.WinsNeeded) + 1;
            config.Level = (FiveInARowLevel)room.Choice(RoomOptions.BotLevel);
            return config;
        }

        /// <summary>Places a mark for a player. False when the rules do not allow it.</summary>
        public bool Submit(int seat, int square) => Submit(new FiveInARowMove(seat, square));

        protected override bool Play(FiveInARowMove move)
        {
            if (!(move.Seat < 0 ? Game.StartNext() : Game.Play(move.Seat, move.Square))) return false;
            paused = 0f;
            AfterMove();
            return true;
        }

        protected override bool IsLegal(FiveInARowMove move) => move.Seat < 0
            ? Game.State.Step == FiveInARowStep.BetweenGames
            : Game.CanPlay(move.Seat, move.Square);

        protected override int SeatOf(FiveInARowMove move) => move.Seat;
        protected override bool IsClock(FiveInARowMove move) => move.Seat < 0;
        protected override int[] Write(FiveInARowMove move) => new[] { move.Seat, move.Square };

        protected override bool TryRead(int[] numbers, out FiveInARowMove move)
        {
            move = numbers.Length == 2 ? new FiveInARowMove(numbers[0], numbers[1]) : default;
            return numbers.Length == 2;
        }

        protected override long Decision => Game.State.MoveNumber;
        protected override float Limit => Speed * Timing.RowTurn;

        // Nobody has to wait long for two bots.
        protected override float BotPace => IsBot(Game.State.Playing[0]) && IsBot(Game.State.Playing[1]) ? Timing.RowWatch : 1f;

        protected override bool TickExtra(float deltaTime)
        {
            if (Game.State.Step != FiveInARowStep.BetweenGames) return false;
            paused += deltaTime;
            if (paused >= Timing.RowPause) Submit(new FiveInARowMove(FiveInARowState.None));
            return true;
        }

        // One slice of thinking a frame.
        protected override void MoveBot(int seat)
        {
            if (Game.Choosing) { Submit(seat, FiveInARowGame.TakeX); return; }
            if (thinkingAbout != Decision)
            {
                thinkingAbout = Decision;
                bot.Begin(Game.State.Board, Game.State.Turn, Game.Config.Level);
            }
            if (bot.Think()) Submit(seat, bot.Square);
        }

        public System.Func<int, int> AimedSquare { get; set; }

        protected override void MoveSafely(int seat)
        {
            if (Game.Choosing) { Submit(seat, FiveInARowGame.TakeX); return; }
            int square = AimedSquare?.Invoke(seat) ?? -1;
            if (square >= 0 && IsLegal(new FiveInARowMove(seat, square))) Submit(seat, square);
            else Submit(seat, bot.Choose(Game.State.Board, Game.State.Turn, FiveInARowLevel.Easy));
        }
    }
}
