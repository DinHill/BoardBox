using System.Collections.Generic;
using BaseGame.Data;
using BaseGame.Gameplay.Draft;
using BaseGame.Rules.HomeStretch;

namespace BaseGame.Gameplay
{
    /// <summary>One game of Home Stretch with timers and bots. Seat 0 of the game is you, and the others follow in turn order.</summary>
    public sealed class HomeStretchMatch : BoardMatch
    {
        private readonly List<int> choices = new List<int>();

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
                if (Game.State.Step == HomeStretchStep.Move) Game.Choices(Game.State.Turn, Game.State.Roll, choices);
                return choices;
            }
        }

        /// <summary>The room's settings on top of the rules' numbers.</summary>
        public static HomeStretchConfig ConfigFor(HomeStretchRules rules, DraftRoom room)
        {
            HomeStretchConfig config = rules.ToConfig(room.Choice(RoomOptions.Horses) == 1);
            config.IsVietnamese = room.Choice(RoomOptions.RuleSet) == 1;
            config.ExtraAfterCapture = room.IsOn(RoomOptions.ExtraAfterCapture);
            config.ExtraAfterHome = room.IsOn(RoomOptions.ExtraAfterHome);
            config.AutoMove = room.IsOn(RoomOptions.AutoMove);
            return config;
        }

        /// <summary>Makes a move for a player. False when the rules do not allow it.</summary>
        public bool Submit(HomeStretchMove move)
        {
            if (!Game.Apply(move)) return false;
            AfterMove();
            return true;
        }

        // One timer for the roll and its move. Every extra roll starts it again.
        protected override long Decision => Game.State.RollNumber;

        protected override float Limit => Speed * Timing.HorseTurn;

        protected override bool TickExtra(float deltaTime)
        {
            if (Game.State.Step != HomeStretchStep.Move || !Game.Config.AutoMove || Thought < Timing.HorseAuto || Choices.Count != 1) return false;
            return Submit(new HomeStretchMove(Decider, HomeStretchAction.Move, choices[0]));
        }

        protected override void MoveBot(int seat) => Submit(HomeStretchBot.Choose(Game, seat));

        protected override void MoveSafely(int seat) => Submit(HomeStretchBot.SafeMove(Game, seat));
    }
}
