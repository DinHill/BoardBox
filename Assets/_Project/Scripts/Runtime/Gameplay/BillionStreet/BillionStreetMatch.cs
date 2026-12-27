using System.Collections.Generic;
using BaseGame.Data;
using BaseGame.Gameplay.Draft;
using BaseGame.Rules.BillionStreet;
using UnityEngine;

namespace BaseGame.Gameplay
{
    /// <summary>
    /// One game of Billion Street with timers and bots. One timer covers a whole turn, then the player's time
    /// reserve is used. Somebody who has to decide outside their own turn gets a timer of their own.
    /// </summary>
    public sealed class BillionStreetMatch : BoardMatch<BillionStreetMove>
    {
        private const float QuickPace = 0.4f;

        // Keeps the two counters apart in one number.
        private const long SideDecision = 1L << 32;

        private readonly float[] reserves;
        private readonly bool hasPerson;
        private float turnSpent;
        private float clock;
        private float lastDelta;

        public BillionStreetMatch(BillionStreetConfig config, IReadOnlyList<bool> isBot, MatchTiming timing, TurnSpeed speed, ulong seed)
            : base(isBot, timing, speed, seed)
        {
            Game = new BillionStreetGame(config, isBot.Count, seed);
            reserves = new float[isBot.Count];
            for (int seat = 0; seat < reserves.Length; seat++)
            {
                reserves[seat] = FullReserve;
                hasPerson |= !isBot[seat];
            }
        }

        public BillionStreetGame Game { get; }
        public override bool IsOver => Game.IsOver;
        public override int Decider => Game.Decider;

        /// <summary>The turn timer, and then the time reserve.</summary>
        public override float TimeLeft
        {
            get
            {
                if (Game.State.Step == StreetStep.Auction) return Mathf.Clamp01(1f - Thought / AuctionTime);
                return IsOnReserve ? Mathf.Clamp01(reserves[Decider] / FullReserve) : base.TimeLeft;
            }
        }

        /// <summary>The turn timer and the time reserve together.</summary>
        public override float SecondsLeft => Game.State.Step == StreetStep.Auction ? Mathf.Max(0f, AuctionTime - Thought)
            : Limit > 0f && UsesReserve ? base.SecondsLeft + Mathf.Max(0f, reserves[Decider]) : base.SecondsLeft;

        /// <summary>True when the turn timer is over and the player's reserve is running.</summary>
        public bool IsOnReserve => Limit > 0f && Spent >= Limit && UsesReserve && reserves[Decider] > 0f;

        /// <summary>The seconds until the time cap, or -1 without one.</summary>
        public float ClockLeft => Game.Config.TimeCap > 0f ? Mathf.Max(0f, Game.Config.TimeCap - clock) : -1f;

        /// <summary>The room's settings on top of the rules' numbers.</summary>
        public static BillionStreetConfig ConfigFor(BillionStreetRules rules, DraftRoom room)
        {
            BillionStreetConfig config = rules.ToConfig(room.Choice(RoomOptions.Match) == 1);
            config.WinBySide = room.IsOn(RoomOptions.WinBySide);
            config.WinByGroups = room.IsOn(RoomOptions.WinByGroups);
            config.WinByResorts = room.IsOn(RoomOptions.WinByResorts);
            config.HasTrading &= room.IsOn(RoomOptions.Trading);
            config.HasAuctions = room.IsOn(RoomOptions.Auctions);
            config.HasBuyout &= room.IsOn(RoomOptions.Buyouts);
            return config;
        }

        /// <summary>Counts real time for the time cap, also while the table shows a motion.</summary>
        public void CountTime(float seconds) => clock += seconds;

        protected override bool IsLegal(BillionStreetMove move) => Game.IsLegal(move);
        protected override int SeatOf(BillionStreetMove move) => move.Seat;
        protected override bool IsClock(BillionStreetMove move) => move.Action is StreetAction.TimeUp or StreetAction.CloseAuction;
        protected override bool IsReaction(BillionStreetMove move) => move.Action is StreetAction.TimeUp or StreetAction.Bid;

        // A trade can cover the whole 32-tile board. Each 16-bit half fits the
        // room protocol's nine-digit limit, even for the last tile.
        private static int Mask(int[] tiles, int first)
        {
            int bits = 0;
            foreach (int tile in tiles)
                if (tile >= first && tile < first + 16) bits |= 1 << (tile - first);
            return bits;
        }

        private static int[] Tiles(int low, int high)
        {
            var tiles = new List<int>();
            for (int tile = 0; tile < 32; tile++)
                if (((tile < 16 ? low : high) & (1 << (tile % 16))) != 0) tiles.Add(tile);
            return tiles.ToArray();
        }

        protected override int[] Write(BillionStreetMove move)
        {
            if (move.Action == StreetAction.Bid)
                return new[] { move.Seat, (int)move.Action, move.Value, Game.State.TurnNumber, Game.CurrentTile };
            if (move.Action != StreetAction.OfferTrade) return new[] { move.Seat, (int)move.Action, move.Value };
            StreetTrade t = move.Trade;
            return new[] { move.Seat, (int)move.Action, t.To, t.GivesCash, t.WantsCash,
                Mask(t.Gives, 0), Mask(t.Gives, 16), Mask(t.Wants, 0), Mask(t.Wants, 16) };
        }

        protected override bool TryRead(int[] numbers, out BillionStreetMove move)
        {
            move = default;
            if (numbers.Length < 3) return false;
            var action = (StreetAction)numbers[1];
            if (action == StreetAction.OfferTrade)
            {
                if (numbers.Length != 9) return false;
                for (int i = 5; i < 9; i++) if ((uint)numbers[i] > ushort.MaxValue) return false;
                move = new BillionStreetMove(numbers[0], action, trade: new StreetTrade
                {
                    To = numbers[2], GivesCash = numbers[3], WantsCash = numbers[4],
                    Gives = Tiles(numbers[5], numbers[6]), Wants = Tiles(numbers[7], numbers[8])
                });
                return true;
            }
            // A higher bid may arrive after a competing bid but never in a later auction.
            if (action == StreetAction.Bid)
            {
                if (numbers.Length != 5 || numbers[3] != Game.State.TurnNumber || numbers[4] != Game.CurrentTile) return false;
            }
            else if (numbers.Length != 3) return false;
            move = new BillionStreetMove(numbers[0], action, numbers[2]);
            return true;
        }

        protected override bool Play(BillionStreetMove move)
        {
            bool wasAside = IsAside;
            int turn = Game.State.TurnNumber;
            float spent = Spent;
            if (!Game.Apply(move)) return false;
            if (!wasAside) turnSpent = spent;
            AfterMove();
            // Back to the active player, whose timer has waited.
            if (wasAside && !IsAside && turn == Game.State.TurnNumber) Spent = turnSpent;
            return true;
        }

        // Once every person is out, the bots finish quickly.
        protected override float BotPace
        {
            get
            {
                for (int seat = 0; seat < Players; seat++)
                {
                    if (!IsBot(seat) && !Game.State.IsOut[seat]) return 1f;
                }
                return QuickPace;
            }
        }

        private bool IsAside => Game.State.Step == StreetStep.Auction || Game.Decider != Game.State.Turn;
        private bool UsesReserve => Game.State.Step != StreetStep.Trade;
        private float FullReserve => Speed * Timing.StreetReserve;

        // An auction always has a clock, also with timers off: nothing else ends it.
        private float AuctionTime => (Speed > 0f ? Speed : 1f) * Timing.StreetAuction;

        protected override long Decision => IsAside ? SideDecision + Game.State.SideNumber : Game.State.TurnNumber;

        protected override float Limit => Game.State.Step switch
        {
            StreetStep.Auction => 0f,
            StreetStep.Trade => Speed * Timing.StreetTrade,
            _ => Speed * Timing.StreetTurn
        };

        protected override bool TickExtra(float deltaTime)
        {
            lastDelta = deltaTime;
            BillionStreetState s = Game.State;
            if (ClockLeft == 0f && !s.IsTimeUp) return Submit(new BillionStreetMove(BillionStreetState.None, StreetAction.TimeUp));
            return s.Step == StreetStep.Auction && Thought >= (hasPerson ? AuctionTime : 0f)
                && Submit(new BillionStreetMove(BillionStreetState.None, StreetAction.CloseAuction));
        }

        protected override void MoveBot(int seat)
        {
            if (Game.State.Step != StreetStep.Auction) Submit(BillionStreetBot.Choose(Game, seat));
        }

        protected override void MoveSafely(int seat) => Submit(BillionStreetBot.SafeMove(Game, seat));

        // Called every tick once the timer is over.
        protected override void OnTimeUp()
        {
            int seat = Decider;
            if (UsesReserve && reserves[seat] > 0f)
            {
                reserves[seat] -= lastDelta;
                if (reserves[seat] > 0f) return;
            }
            MoveForAbsent(seat);
        }
    }
}
