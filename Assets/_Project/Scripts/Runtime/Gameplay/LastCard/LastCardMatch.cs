using System.Collections.Generic;
using BaseGame.Data;
using BaseGame.Gameplay.Draft;
using BaseGame.Rules.LastCard;

namespace BaseGame.Gameplay
{
    /// <summary>One game of Last Card with timers and bots. The seats follow each other in turn order.</summary>
    public sealed class LastCardMatch : BoardMatch<LastCardMove>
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

        protected override bool Play(LastCardMove move)
        {
            if (!Game.Apply(move)) return false;
            exposedFor = 0f;
            AfterMove();
            if (!IsOnline) CallForBots(Bots);
            return true;
        }

        // Bots never forget to call. Online the move itself says who is a bot: somebody can leave at any moment.
        protected override void AfterMake(int[] numbers) => CallForBots(numbers[7]);

        private void CallForBots(int whoIsBot)
        {
            int exposed = Game.State.Exposed;
            if (exposed >= 0 && (whoIsBot >> exposed & 1) != 0) Play(new LastCardMove(exposed, LastCardAction.CallLastCard));
        }

        // One bit for each seat.
        private int Bots
        {
            get
            {
                int bots = 0;
                for (int seat = 0; seat < Players; seat++) bots |= IsBot(seat) ? 1 << seat : 0;
                return bots;
            }
        }

        protected override bool IsLegal(LastCardMove move) => Game.IsLegal(move);
        protected override int SeatOf(LastCardMove move) => move.Seat;
        protected override bool IsClock(LastCardMove move) => move.Action == LastCardAction.NextRound;
        protected override bool IsReaction(LastCardMove move) => move.Action is LastCardAction.CallLastCard or LastCardAction.Catch or LastCardAction.JumpIn;

        protected override int[] Write(LastCardMove move) =>
            new[] { move.Seat, (int)move.Action, (int)move.Card.Colour, (int)move.Card.Kind, move.Card.Number, (int)move.Colour, move.Target, Bots };

        protected override bool TryRead(int[] numbers, out LastCardMove move)
        {
            move = default;
            if (numbers.Length != 8 || numbers[5] < 0 || numbers[5] > (int)CardColour.Wild) return false;
            var card = new PlayingCard((CardColour)numbers[2], (CardKind)numbers[3], numbers[4]);
            move = new LastCardMove(numbers[0], (LastCardAction)numbers[1], card, (CardColour)numbers[5], numbers[6]);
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
