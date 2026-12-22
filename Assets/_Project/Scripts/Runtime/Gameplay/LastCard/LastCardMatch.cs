using System.Collections.Generic;
using BaseGame.Data;
using BaseGame.Gameplay.Draft;
using BaseGame.Rules.LastCard;

namespace BaseGame.Gameplay
{
    /// <summary>One game of Last Card with timers and bots. Seat 0 of the game is you, and the others follow in turn order.</summary>
    public sealed class LastCardMatch : BoardMatch
    {
        private float exposedFor;

        public LastCardMatch(LastCardConfig config, IReadOnlyList<bool> isBot, MatchTiming timing, TurnSpeed speed, ulong seed)
            : base(isBot, timing, speed, seed) => Game = new LastCardGame(config, isBot.Count, seed);

        public LastCardGame Game { get; }
        public override bool IsOver => Game.IsGameOver;
        public override int Decider => Game.State.Turn;

        /// <summary>The room's settings on top of the rules' numbers.</summary>
        public static LastCardConfig ConfigFor(LastCardRules rules, DraftRoom room)
        {
            LastCardConfig config = rules.ToConfig();
            config.IsRace = room.Choice(RoomOptions.GameLength) == 1;
            config.Stacking = room.IsOn(RoomOptions.Stacking);
            config.Mix = config.Stacking && room.IsOn(RoomOptions.Mix);
            config.DoublePlay = room.IsOn(RoomOptions.DoublePlay);
            config.DrawUntilPlay = room.IsOn(RoomOptions.DrawUntilPlay);
            config.SevenZero = room.IsOn(RoomOptions.SevenZero);
            config.JumpIn = room.IsOn(RoomOptions.JumpIn);
            config.NoChallenge = room.IsOn(RoomOptions.NoChallenge);
            return config;
        }

        /// <summary>Makes a move for a player. False when the rules do not allow it.</summary>
        public bool Submit(LastCardMove move)
        {
            if (!Game.Apply(move)) return false;
            exposedFor = 0f;
            AfterMove();
            // Bots never forget to call.
            int exposed = Game.State.Exposed;
            if (exposed >= 0 && IsBot(exposed)) Submit(new LastCardMove(exposed, LastCardAction.CallLastCard));
            return true;
        }

        // A drawn card uses the time that is left in the turn, so it does not start a new timer.
        protected override long Decision
        {
            get
            {
                LastCardState s = Game.State;
                LastCardStep step = s.Step == LastCardStep.DrawnCard ? LastCardStep.Turn : s.Step;
                return ((long)s.Round * 10000 + s.TurnsPlayed) * 10 + (int)step;
            }
        }

        protected override float Limit => Speed * Game.State.Step switch
        {
            LastCardStep.PickColour => Timing.CardColour,
            LastCardStep.PickSwap => Timing.CardColour,
            LastCardStep.Challenge => Timing.CardChallenge,
            _ => Timing.CardTurn
        };

        protected override float BotWait => Game.State.Exposed >= 0 ? Timing.CardCatchWindow : 0f;

        protected override bool TickExtra(float deltaTime)
        {
            LastCardState s = Game.State;
            if (s.Step == LastCardStep.RoundOver)
            {
                if (Thought >= Timing.CardScores) Submit(new LastCardMove(LastCardState.None, LastCardAction.NextRound));
                return true;
            }

            if (s.Exposed >= 0 && (exposedFor += deltaTime) >= Timing.CardCatch)
            {
                for (int steps = 1; steps < Players; steps++)
                {
                    int seat = (s.Exposed + steps) % Players;
                    if (IsBot(seat)) return Submit(new LastCardMove(seat, LastCardAction.Catch, target: s.Exposed));
                }
            }

            // Nothing to choose: the penalty is drawn for them.
            if (s.Step == LastCardStep.Turn && s.Pending > 0 && !IsBot(s.Turn) && Thought >= Timing.CardForced && !s.Hands[s.Turn].Exists(Game.Fits))
                return Submit(new LastCardMove(s.Turn, LastCardAction.Draw));
            return false;
        }

        protected override void MoveBot(int seat) => Submit(LastCardBot.Choose(Game, seat));

        protected override void MoveSafely(int seat) => Submit(LastCardBot.SafeMove(Game, seat));
    }
}
