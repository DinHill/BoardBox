using System.Collections.Generic;
using BaseGame.Data;
using BaseGame.Gameplay.Draft;
using BaseGame.Rules.HomeStretch;

namespace BaseGame.Gameplay
{
    /// <summary>One game of Home Stretch with timers and bots. The seats follow each other in turn order.</summary>
    public sealed class HomeStretchMatch : BoardMatch<HomeStretchMove>
    {
        private readonly List<int> choices = new List<int>();
        private readonly List<int>[] rolls = new List<int>[HomeStretchBoard.Colours];

        // Recorded on Apply so a reconnect rebuilds the same history without replaying animations.
        public IReadOnlyList<int> Rolls(int seat) => rolls[seat] ??= new List<int>(10);

        public HomeStretchMatch(HomeStretchConfig config, IReadOnlyList<bool> isBot, MatchTiming timing, TurnSpeed speed, ulong seed)
            : base(isBot, timing, speed, seed) => Game = new HomeStretchGame(config, isBot.Count, seed);

        public HomeStretchGame Game { get; }
        public override bool IsOver => Game.IsOver;
        public override int Decider => Game.State.Turn;

        /// <summary>The horses that can use the roll now, with equal moves counted once. Empty before the roll.</summary>
        public IReadOnlyList<int> Choices
        {
            get
            {
                choices.Clear();
                if (Game.State.Step == HomeStretchStep.Move) Game.Choices(Game.State.Turn, Game.State.Face(Game.UseSecond), choices);
                return choices;
            }
        }

        /// <summary>The room's settings on top of the rules' numbers.</summary>
        public static HomeStretchConfig ConfigFor(HomeStretchRules rules, DraftRoom room)
        {
            HomeStretchConfig config = rules.ToConfig(room.Choice(RoomOptions.Horses) == 1);
            config.TwoDice = room.Choice(RoomOptions.Dice) == 1;
            config.IsVietnamese = room.Choice(RoomOptions.RuleSet) == 1;
            config.ExtraAfterCapture = room.IsOn(RoomOptions.ExtraAfterCapture);
            config.ExtraAfterHome = room.IsOn(RoomOptions.ExtraAfterHome);
            config.AutoMove = room.IsOn(RoomOptions.AutoMove);
            return config;
        }

        protected override bool Play(HomeStretchMove move)
        {
            if (!Game.Apply(move)) return false;
            foreach (HomeStretchEvent happened in Game.Events)
            {
                if (happened.Kind != HomeStretchEventKind.Rolled) continue;
                List<int> history = rolls[happened.Seat] ??= new List<int>(10);
                if (history.Count == 10) history.RemoveAt(0);
                history.Add(Game.Config.TwoDice ? happened.To * 10 + happened.From : happened.To);
            }
            AfterMove();
            return true;
        }

        protected override bool IsLegal(HomeStretchMove move) => Game.IsLegal(move);
        protected override int SeatOf(HomeStretchMove move) => move.Seat;
        protected override int[] Write(HomeStretchMove move) => new[] { move.Seat, (int)move.Action, move.Horse };

        protected override bool TryRead(int[] numbers, out HomeStretchMove move)
        {
            move = numbers.Length == 3 ? new HomeStretchMove(numbers[0], (HomeStretchAction)numbers[1], numbers[2]) : default;
            return numbers.Length == 3;
        }

        // One timer for the roll and its move. Every extra roll starts it again.
        protected override long Decision => Game.State.RollNumber;

        protected override float Limit => Speed * Timing.HorseTurn;

        protected override bool TickExtra(float deltaTime)
        {
            if (Game.State.Step != HomeStretchStep.Move || !Game.Config.AutoMove || Thought < Timing.HorseAuto || Game.HasDieChoice || Choices.Count != 1) return false;
            return Submit(new HomeStretchMove(Decider, Game.UseSecond ? HomeStretchAction.MoveSecond : HomeStretchAction.Move, choices[0]));
        }

        protected override void MoveBot(int seat) => Submit(HomeStretchBot.Choose(Game, seat));

        protected override void MoveSafely(int seat) => Submit(HomeStretchBot.SafeMove(Game, seat));
    }
}
