using System.Collections.Generic;
using BaseGame.Data;
using BaseGame.Gameplay.Draft;
using BaseGame.Rules.FiveInARow;

namespace BaseGame.Gameplay
{
    /// <summary>
    /// One match of Five in a Row with timers and bots (design doc: Next games). Seat 0 is you. After every game it
    /// waits a moment, then seats the next two players by itself.
    /// </summary>
    public sealed class FiveInARowMatch : BoardMatch
    {
        private readonly FiveInARowBot bot;
        private long thinkingAbout = -1;
        private float paused;

        public FiveInARowMatch(FiveInARowConfig config, IReadOnlyList<bool> isBot, MatchTiming timing, TurnSpeed speed, ulong seed)
            : base(isBot, timing, speed, seed)
        {
            Game = new FiveInARowGame(config, isBot.Count, seed);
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
            config.IsBlockedRule = room.IsOn(RoomOptions.BlockedEnds);
            config.WinsNeeded = room.Choice(RoomOptions.WinsNeeded) + 1;
            config.Level = (FiveInARowLevel)room.Choice(RoomOptions.BotLevel);
            return config;
        }

        /// <summary>Places a mark for a player. False when the rules do not allow it.</summary>
        public bool Submit(int seat, int square)
        {
            if (!Game.Place(seat, square)) return false;
            paused = 0f;
            AfterMove();
            return true;
        }

        protected override long Decision => Game.State.MoveNumber;
        protected override float Limit => Speed * Timing.RowTurn;

        // Nobody has to wait long for two bots.
        protected override float BotPace => IsBot(Game.State.Playing[0]) && IsBot(Game.State.Playing[1]) ? Timing.RowWatch : 1f;

        protected override bool TickExtra(float deltaTime)
        {
            if (Game.State.Step != FiveInARowStep.BetweenGames) return false;
            paused += deltaTime;
            if (paused >= Timing.RowPause && Game.StartNext()) AfterMove();
            return true;
        }

        // One slice of thinking a frame.
        protected override void MoveBot(int seat)
        {
            if (thinkingAbout != Decision)
            {
                thinkingAbout = Decision;
                bot.Begin(Game.State.Board, Game.State.Turn, Game.Config.Level);
            }
            if (bot.Think()) Submit(seat, bot.Square);
        }

        protected override void MoveSafely(int seat) => Submit(seat, bot.Choose(Game.State.Board, Game.State.Turn, FiveInARowLevel.Easy));
    }
}
