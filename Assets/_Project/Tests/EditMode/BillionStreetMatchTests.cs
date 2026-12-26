using BaseGame.Data;
using BaseGame.Gameplay;
using BaseGame.Gameplay.Draft;
using BaseGame.Rules.BillionStreet;
using NUnit.Framework;
using UnityEngine;

namespace BaseGame.Tests
{
    /// <summary>Timers, the time reserve, bots and safe moves of a running Billion Street game.</summary>
    public class BillionStreetMatchTests
    {
        private const float Frame = 0.1f;
        private const int DaLat = 23;
        private MatchTiming timing;

        [SetUp]
        public void SetUp() => timing = ScriptableObject.CreateInstance<MatchTiming>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(timing);

        private BillionStreetMatch Start(bool[] bots, BillionStreetConfig config = null, TurnSpeed speed = TurnSpeed.Normal)
        {
            var match = new BillionStreetMatch(config ?? new BillionStreetConfig(), bots, timing, speed, 3);
            match.Game.State.Turn = 0;
            return match;
        }

        private static void Run(BoardMatch match, float seconds)
        {
            for (float time = 0f; time < seconds; time += Frame) match.Tick(Frame);
        }

        private static void Do(BillionStreetMatch match, int seat, StreetAction action, int value = 0, StreetTrade trade = null) =>
            Assert.IsTrue(match.Submit(new BillionStreetMove(seat, action, value, trade)));

        [Test]
        public void Turn_UsesTheReserveOnceAndThenMovesSafely()
        {
            BillionStreetMatch match = Start(new[] { false, false });
            Run(match, 29f);
            Assert.IsFalse(match.IsOnReserve);
            Assert.AreEqual(61f, match.SecondsLeft, 2f * Frame, "the reserve counts as time left");
            Assert.Less(match.TimeLeft, 0.1f);
            Run(match, 2f);
            Assert.IsTrue(match.IsOnReserve);
            Assert.Greater(match.TimeLeft, 0.9f);
            Run(match, 57f);
            Assert.AreEqual(0, match.Game.History.Count);
            Run(match, 3f);
            Assert.GreaterOrEqual(match.Game.History.Count, 1);

            // Next turn: no reserve is left.
            match.Game.State.Turn = 0;
            match.Game.State.Step = StreetStep.Roll;
            match.Game.State.TurnNumber += 10;
            int moves = match.Game.History.Count;
            match.Submit(new BillionStreetMove(-1, StreetAction.TimeUp));
            Run(match, 29f);
            Assert.AreEqual(moves + 1, match.Game.History.Count);
            Run(match, 2f);
            Assert.Greater(match.Game.History.Count, moves + 1);
        }

        [Test]
        public void Turn_OneTimerCoversTheRollAndTheDecision()
        {
            BillionStreetMatch match = Start(new[] { false, false });
            BillionStreetState s = match.Game.State;
            Run(match, 20f);
            s.Position[0] = DaLat;
            s.Step = StreetStep.Buy;
            Run(match, 5f);
            Assert.Less(match.TimeLeft, 0.2f);
        }

        private sealed class Wire : IMatchLine
        {
            public int YourSeat => 0;
            public bool Drives => true;
            public string Move;
            public void Send(int at, bool isOwn, string move, int late) => Move = move;
            public void Finish(int moves) { }
        }

        [Test]
        public void Trade_TransfersBothEndsOfTheBoardThroughTheRoomProtocol()
        {
            BillionStreetMatch Create()
            {
                var match = Start(new[] { false, false }, new BillionStreetConfig { HasTrading = true });
                match.Game.State.Owner[1] = match.Game.State.Owner[31] = 0;
                match.Game.State.Owner[DaLat] = 1;
                return match;
            }
            var sender = Create();
            var wire = new Wire();
            sender.Connect(wire, new string[0]);
            Do(sender, 0, StreetAction.OfferTrade, trade: new StreetTrade
            {
                To = 1, Gives = new[] { 31, 1 }, Wants = new[] { DaLat }, GivesCash = 12, WantsCash = 9
            });
            StringAssert.IsMatch(@"^-?\d{1,18}( -?\d{1,9}){2,25}$", wire.Move);
            var guest = Create();
            int cash = guest.Game.State.Cash[0];
            guest.Connect(wire, new[] { wire.Move });
            Assert.AreEqual(StreetStep.Trade, guest.Game.State.Step);
            Do(guest, 1, StreetAction.AcceptTrade);
            guest.Arrive(wire.Move);
            guest.Tick(Frame);
            Assert.AreEqual(1, guest.Game.State.Owner[1]);
            Assert.AreEqual(1, guest.Game.State.Owner[31]);
            Assert.AreEqual(0, guest.Game.State.Owner[DaLat]);
            Assert.AreEqual(cash - 3, guest.Game.State.Cash[0]);
        }

        [Test]
        public void Auction_AStaleBidCannotBuyAnotherProperty()
        {
            var match = Start(new[] { false, false }, new BillionStreetConfig { HasAuctions = true });
            var wire = new Wire();
            match.Game.State.Position[0] = DaLat;
            match.Game.State.Step = StreetStep.Auction;
            match.Connect(wire, new string[0]);
            Do(match, 1, StreetAction.Bid, 50);
            match.Game.State.Position[0] = 1;
            match.Arrive(wire.Move);
            match.Tick(Frame);
            Assert.AreEqual(0, match.Game.State.HighBid);
            match.Game.State.Position[0] = DaLat;
            match.Arrive(wire.Move);
            match.Tick(Frame);
            Assert.AreEqual(50, match.Game.State.HighBid);
        }

        [Test]
        public void Trade_HasItsOwnTimerAndTheTurnGoesOnWhereItWas()
        {
            BillionStreetMatch match = Start(new[] { false, false }, new BillionStreetConfig { HasTrading = true });
            match.Game.State.Owner[DaLat] = 0;
            Run(match, 15f);
            Do(match, 0, StreetAction.OfferTrade, 0, new StreetTrade { To = 1, Gives = new[] { DaLat } });
            Assert.AreEqual(1, match.Decider);
            Assert.AreEqual(1f, match.TimeLeft, 0.01f);
            Run(match, 31f);
            Assert.AreEqual(0, match.Game.State.Owner[DaLat]);
            Assert.AreEqual(0, match.Decider);
            Assert.AreEqual(0.5f, match.TimeLeft, 0.06f);
        }

        [Test]
        public void Auction_EndsByItselfAndBotsDoNotStopIt()
        {
            BillionStreetMatch match = Start(new[] { true, false }, new BillionStreetConfig { HasAuctions = true }, TurnSpeed.Off);
            BillionStreetState s = match.Game.State;
            s.Position[0] = DaLat;
            s.Step = StreetStep.Buy;
            Do(match, 0, StreetAction.Skip);
            Run(match, 6f);
            Do(match, 1, StreetAction.Bid, 50);
            Run(match, 8f);
            Assert.AreEqual(StreetStep.Auction, s.Step);
            Run(match, 3f);
            Assert.AreEqual(1, s.Owner[DaLat]);
        }

        [Test]
        public void TimeCap_EndsTheGameAfterItsRound()
        {
            BillionStreetMatch match = Start(new[] { true, true }, new BillionStreetConfig { RoundCap = 1000, TimeCap = 60f });
            match.CountTime(61f);
            match.Tick(Frame);
            Assert.IsTrue(match.Game.State.IsTimeUp);
            Run(match, 60f);
            Assert.IsTrue(match.IsOver);
        }

        [Test]
        public void AGameWhereNobodyTouchesAnythingEnds()
        {
            BillionStreetMatch match = Start(new[] { false, true, true, true });
            for (int i = 0; i < 100000 && !match.IsOver; i++) match.Tick(Frame);
            Assert.IsTrue(match.IsOver);
        }

        [Test]
        public void OnceEveryPersonIsOut_TheBotsHurry()
        {
            float[] times = new float[2];
            for (int round = 0; round < 2; round++)
            {
                BillionStreetMatch match = Start(new[] { false, true, true });
                match.Game.State.IsOut[0] = round == 1;
                match.Game.State.Turn = 1;
                match.Submit(new BillionStreetMove(-1, StreetAction.TimeUp));
                while (match.Game.History.Count < 2) { match.Tick(Frame); times[round] += Frame; }
            }
            Assert.Less(times[1], times[0] * 0.7f);
        }

        [Test]
        public void Room_PresetAndInstantWinsReachTheRules()
        {
            var rules = ScriptableObject.CreateInstance<BillionStreetRules>();
            var room = new DraftRoom();
            room.Open("KTM482", "Lucky Fox", "fox");
            room.SetGame(BoardGame.BillionStreet);
            BillionStreetConfig config = BillionStreetMatch.ConfigFor(rules, room);
            Assert.AreEqual(20, config.RoundCap);
            Assert.AreEqual(0f, config.TimeCap);
            Assert.IsTrue(config.WinBySide && config.WinByGroups && config.WinByResorts);
            Assert.IsFalse(config.HasAuctions || config.HasTrading);
            room.SetChoice(room.Options[0], 1);
            room.SetSwitch(room.Options[3], false);
            config = BillionStreetMatch.ConfigFor(rules, room);
            Assert.AreEqual(30, config.RoundCap);
            Assert.AreEqual(1500f, config.TimeCap);
            Assert.IsTrue(config.WinBySide);
            Assert.IsFalse(config.WinByGroups);
            Assert.IsTrue(config.HasTrading);
            room.SetSwitch(room.Options[6], true);
            room.SetSwitch(room.Options[7], false);
            config = BillionStreetMatch.ConfigFor(rules, room);
            Assert.IsTrue(config.HasAuctions);
            Assert.IsFalse(config.HasBuyout);
            Object.DestroyImmediate(rules);
        }
    }
}
