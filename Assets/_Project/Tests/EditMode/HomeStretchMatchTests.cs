using BaseGame.Data;
using BaseGame.Gameplay;
using BaseGame.Gameplay.Draft;
using BaseGame.Rules.HomeStretch;
using NUnit.Framework;
using UnityEngine;

namespace BaseGame.Tests
{
    /// <summary>Timers, bots and safe moves of a running Home Stretch game.</summary>
    public class HomeStretchMatchTests
    {
        private const float Frame = 0.1f;
        private MatchTiming timing;

        [SetUp]
        public void SetUp() => timing = ScriptableObject.CreateInstance<MatchTiming>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(timing);

        private HomeStretchMatch Start(bool[] bots, HomeStretchConfig config = null)
        {
            var match = new HomeStretchMatch(config ?? new HomeStretchConfig(), bots, timing, TurnSpeed.Normal, 3);
            match.Game.State.Turn = 0;
            return match;
        }

        [Test]
        public void Rolls_ShowTheLastTenPerSeatInOrder()
        {
            var match = Start(new[] { false, false });
            var expected = new[] { new System.Collections.Generic.Queue<int>(), new System.Collections.Generic.Queue<int>() };
            for (int i = 0; i < 100 && !match.IsOver; i++)
            {
                Assert.IsTrue(match.Submit(HomeStretchBot.Choose(match.Game, match.Decider)));
                foreach (var item in match.Game.Events)
                {
                    if (item.Kind != HomeStretchEventKind.Rolled) continue;
                    var rolls = expected[item.Seat];
                    rolls.Enqueue(item.To);
                    if (rolls.Count > 10) rolls.Dequeue();
                }
            }
            for (int seat = 0; seat < 2; seat++)
            {
                Assert.AreEqual(10, expected[seat].Count);
                CollectionAssert.AreEqual(expected[seat], match.Rolls(seat));
            }
        }

        private static void Run(BoardMatch match, float seconds)
        {
            for (float time = 0f; time < seconds; time += Frame) match.Tick(Frame);
        }

        // Two horses on the track and a roll of 3: a real choice.
        private static void ShowChoice(HomeStretchMatch match)
        {
            HomeStretchState s = match.Game.State;
            s.Steps[0, 0] = 10;
            s.Steps[0, 1] = 20;
            s.Roll = 3;
            s.Step = HomeStretchStep.Move;
        }

        [Test]
        public void Turn_RunningOutOfTimeRollsAndMoves()
        {
            HomeStretchMatch match = Start(new[] { false, false });
            Run(match, 14.5f);
            Assert.AreEqual(0, match.Game.History.Count);
            Run(match, 1f);
            Assert.GreaterOrEqual(match.Game.History.Count, 1);
        }

        [Test]
        public void Turn_RunningOutOfTimeMovesTheFurthestHorse()
        {
            HomeStretchMatch match = Start(new[] { false, false });
            ShowChoice(match);
            Run(match, 15.5f);
            Assert.AreEqual(23, match.Game.State.Steps[0, 1]);
            Assert.AreEqual(1, match.Game.State.Turn);
        }

        [Test]
        public void TwoDice_AutoWaitsForDieChoiceThenMovesTheRemainingDie()
        {
            var match = Start(new[] { false, false }, new HomeStretchConfig { TwoDice = true });
            ShowChoice(match);
            var state = match.Game.State;
            state.SecondRoll = 5;
            state.Steps[0, 1] = HomeStretchBoard.Stable;
            Run(match, 1f);
            Assert.AreEqual(10, state.Steps[0, 0]);
            Assert.IsTrue(match.Submit(new HomeStretchMove(0, HomeStretchAction.MoveSecond, 0)));
            Run(match, 1f);
            Assert.AreEqual(18, state.Steps[0, 0]);
            Assert.AreEqual(1, state.Turn);
        }

        [TestCase(true, 13)]
        [TestCase(false, 10)]
        public void OnlyMove_IsMadeForYouWhenTheOptionIsOn(bool autoMove, int expected)
        {
            HomeStretchMatch match = Start(new[] { false, false }, new HomeStretchConfig { AutoMove = autoMove });
            ShowChoice(match);
            match.Game.State.Steps[0, 1] = HomeStretchBoard.Stable;
            Run(match, 1f);
            Assert.AreEqual(expected, match.Game.State.Steps[0, 0]);
        }

        [Test]
        public void AGameWhereNobodyTouchesAnythingEnds()
        {
            HomeStretchMatch match = Start(new[] { false, true, true, true }, new HomeStretchConfig { Horses = 2 });
            for (int i = 0; i < 400000 && !match.IsOver; i++) match.Tick(Frame);
            Assert.IsTrue(match.IsOver);
        }

        [Test]
        public void Room_VietnameseWithFourPlayersTurnsQuickOn()
        {
            var rules = ScriptableObject.CreateInstance<HomeStretchRules>();
            var room = new DraftRoom();
            room.Open("KTM482", "Lucky Fox", "fox");
            room.SetGame(BoardGame.HomeStretch);
            HomeStretchConfig config = HomeStretchMatch.ConfigFor(rules, room);
            Assert.IsTrue(config.AutoMove && !config.IsVietnamese && config.Horses == 4);
            Assert.IsFalse(config.TwoDice);
            room.SetChoice(room.Options[room.Options.Count - 1], 1);
            var guest = new DraftRoom();
            guest.Open("KTM482", "Blue", "fox");
            guest.Follow(room.ToSetup());
            Assert.IsTrue(HomeStretchMatch.ConfigFor(rules, guest).TwoDice);
            while (room.AddBot()) { }
            room.SetChoice(room.Options[0], 1);
            config = HomeStretchMatch.ConfigFor(rules, room);
            Assert.IsTrue(config.IsVietnamese);
            Assert.AreEqual(2, config.Horses);
            Object.DestroyImmediate(rules);
        }

        [Test]
        public void Room_ManualHorseChoiceSurvivesAFullTable()
        {
            var room = new DraftRoom();
            room.Open("KTM482", "Rose", "fox");
            room.SetGame(BoardGame.HomeStretch);
            room.SetChoice(room.Options[0], 1);
            room.AddBot();
            room.AddBot();
            Assert.AreEqual(1, room.Choice(RoomOptions.Horses));
            room.SetChoice(room.Options[2], 0);
            room.AddBot();
            Assert.AreEqual(0, room.Choice(RoomOptions.Horses));
        }

        [Test]
        public void Room_VietnameseFirstAndThenAFourthPlayerTurnsQuickOnToo()
        {
            var rules = ScriptableObject.CreateInstance<HomeStretchRules>();
            var room = new DraftRoom();
            room.Open("KTM482", "Lucky Fox", "fox");
            room.SetGame(BoardGame.HomeStretch);
            room.SetChoice(room.Options[0], 1);
            Assert.AreEqual(4, HomeStretchMatch.ConfigFor(rules, room).Horses);
            room.AddBot();
            room.AddBot();
            Assert.AreEqual(2, HomeStretchMatch.ConfigFor(rules, room).Horses);
            while (room.AddBot()) { }
            Assert.AreEqual(2, HomeStretchMatch.ConfigFor(rules, room).Horses);
            Object.DestroyImmediate(rules);
        }

        [Test]
        public void RunningOutOfTime_IsToldOnceForThePersonAndNeverForBots()
        {
            HomeStretchMatch match = Start(new[] { false, true, true, true }, new HomeStretchConfig { Horses = 2 });
            var seats = new System.Collections.Generic.HashSet<int>();
            match.OnTimeOver += seat => seats.Add(seat);
            for (int i = 0; i < 6000; i++) match.Tick(Frame);
            CollectionAssert.AreEqual(new[] { 0 }, seats);
        }
    }
}
