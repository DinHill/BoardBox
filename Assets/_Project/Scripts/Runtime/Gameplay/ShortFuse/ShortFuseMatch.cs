using System.Collections.Generic;
using BaseGame.Data;
using BaseGame.Gameplay.Draft;
using BaseGame.Rules;
using BaseGame.Rules.ShortFuse;
using UnityEngine;

namespace BaseGame.Gameplay
{
    /// <summary>
    /// One game of Short Fuse with timers and bots (design doc: Next games). It also keeps the No Way window open for its
    /// full time, whether or not anyone holds the card, so the window gives nothing away.
    /// </summary>
    public sealed class ShortFuseMatch : BoardMatch<ShortFuseMove>
    {
        // When a bot says No Way, as a part of the window.
        private const float SoonestAnswer = 0.25f;
        private const float LatestAnswer = 0.75f;
        private const float QuickPace = 0.4f;

        private readonly Pcg32 mind;
        private long asked = -1;
        private int speaker = ShortFuseState.None;
        private float speaksAt;

        public ShortFuseMatch(ShortFuseConfig config, IReadOnlyList<bool> isBot, MatchTiming timing, TurnSpeed speed, ulong seed)
            : base(isBot, timing, speed, seed)
        {
            Game = new ShortFuseGame(config, isBot.Count, seed);
            // Its own generator: what bots think never changes the cards.
            mind = new Pcg32(seed ^ 0x9E3779B97F4A7C15UL);
        }

        public ShortFuseGame Game { get; }
        public override bool IsOver => Game.IsOver;
        public override int Decider => Game.Decider;

        /// <summary>The room's settings on top of the rules' numbers.</summary>
        public static ShortFuseConfig ConfigFor(ShortFuseRules rules, DraftRoom room)
        {
            ShortFuseConfig config = rules.ToConfig();
            config.HasGhosts = room.IsOn(RoomOptions.Ghosts);
            return config;
        }

        protected override bool Play(ShortFuseMove move)
        {
            if (!Game.Apply(move)) return false;
            AfterMove();
            return true;
        }

        protected override bool IsLegal(ShortFuseMove move) => Game.IsLegal(move);
        protected override int SeatOf(ShortFuseMove move) => move.Seat;
        protected override bool IsClock(ShortFuseMove move) => move.Action == ShortFuseAction.CloseWindow;

        // A No Way is meant for one card on the pile, so it is none: too late, it would stop something else.
        protected override bool IsReaction(ShortFuseMove move) => move.Action == ShortFuseAction.Vote;
        protected override int[] Write(ShortFuseMove move) => new[] { move.Seat, (int)move.Action, (int)move.Card, move.Target };

        protected override bool TryRead(int[] numbers, out ShortFuseMove move)
        {
            move = numbers.Length == 4 ? new ShortFuseMove(numbers[0], (ShortFuseAction)numbers[1], (FuseCard)numbers[2], numbers[3]) : default;
            return numbers.Length == 4 && move.Action is >= ShortFuseAction.Play and <= ShortFuseAction.Vote;
        }

        protected override long Decision => Game.State.DecisionNumber;

        protected override float Limit => Game.State.Step switch
        {
            // Reading a card takes as long at every speed.
            ShortFuseStep.Window => Window,
            ShortFuseStep.Give or ShortFuseStep.Hide => Speed * Timing.FuseChoice,
            _ => Speed * Timing.FuseTurn
        };

        // Once every person is out, the bots finish quickly.
        protected override float BotPace
        {
            get
            {
                for (int seat = 0; seat < Players; seat++)
                {
                    if (!IsBot(seat) && !Game.IsOut(seat)) return 1f;
                }
                return QuickPace;
            }
        }

        private float Window => Timing.FuseWindow * BotPace;

        protected override bool TickExtra(float deltaTime)
        {
            foreach (int seat in Game.State.Out)
            {
                if (!IsBot(seat) || Game.State.Votes[seat] >= 0 || !Game.Config.HasGhosts) continue;
                var vote = new ShortFuseMove(seat, ShortFuseAction.Vote, target: ShortFuseBot.VoteFor(Game, mind));
                if (!IsOnline) Game.Apply(vote);
                // One at a time: each has to come back first.
                else if (Drives) return Submit(vote);
            }
            if (Game.State.Step != ShortFuseStep.Window) return false;
            if (asked != Decision) AskBots();
            if (speaker >= 0 && Spent >= speaksAt) Submit(new ShortFuseMove(speaker, ShortFuseAction.NoWay));
            else if (Spent >= Window) Submit(new ShortFuseMove(ShortFuseState.None, ShortFuseAction.CloseWindow));
            return true;
        }

        protected override void MoveBot(int seat) => Submit(ShortFuseBot.Choose(Game, seat, mind));

        protected override void MoveSafely(int seat) => Submit(ShortFuseBot.SafeMove(Game, seat, mind));

        // Every bot thinks about a card once. The first one that minds speaks up after a moment.
        private void AskBots()
        {
            asked = Decision;
            speaker = ShortFuseState.None;
            for (int steps = 1; steps <= Players && speaker < 0; steps++)
            {
                int seat = (Game.State.Turn + steps) % Players;
                if (IsBot(seat) && ShortFuseBot.WantsNoWay(Game, seat, mind)) speaker = seat;
            }
            speaksAt = Window * Mathf.Lerp(SoonestAnswer, LatestAnswer, mind.Next(101) / 100f);
        }
    }
}
