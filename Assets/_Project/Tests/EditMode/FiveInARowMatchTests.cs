using BaseGame.Data;
using BaseGame.Gameplay;
using BaseGame.Gameplay.Draft;
using BaseGame.Rules.FiveInARow;
using NUnit.Framework;
using UnityEngine;

namespace BaseGame.Tests
{
    /// <summary>Timers, bots and the queue of a running Five in a Row match.</summary>
    public class FiveInARowMatchTests
    {
        private const float Frame = 0.1f;
        private MatchTiming timing;

        [SetUp]
        public void SetUp() => timing = ScriptableObject.CreateInstance<MatchTiming>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(timing);

        private FiveInARowMatch Start(params bool[] bots) => new FiveInARowMatch(new FiveInARowConfig(), bots, timing, TurnSpeed.Normal, 3);

        private static void Run(BoardMatch match, float seconds)
        {
            for (float time = 0f; time < seconds; time += Frame) match.Tick(Frame);
        }

        [Test]
        public void RunningOutOfTime_PlacesAMarkForYou()
        {
            FiveInARowMatch match = Start(false, false);
            match.AimedSquare = _ => 42;
            Run(match, 19.5f);
            Assert.AreEqual(0, match.Game.History.Count);
            Run(match, 1f);
            Assert.AreEqual(1, match.Game.History.Count);
            Assert.AreEqual(42, match.Game.History[0]);
        }

        [Test]
        public void ABot_WaitsAMomentAndPlays()
        {
            FiveInARowMatch match = Start(true, false);
            if (match.Decider == 1) match.Submit(1, 0);
            int before = match.Game.History.Count;
            Run(match, 0.5f);
            Assert.AreEqual(before, match.Game.History.Count);
            Run(match, 2f);
            Assert.AreEqual(before + 1, match.Game.History.Count);
        }

        [Test]
        public void TheNextGame_StartsByItselfAfterAPause()
        {
            FiveInARowMatch match = Start(false, false, false);
            int next = match.Game.State.Queue[0];
            for (int i = 0; i < 4; i++) match.Game.State.Board.Set(i, match.Game.State.Turn);
            Assert.IsTrue(match.Submit(match.Decider, 4));
            Run(match, 2.5f);
            Assert.AreEqual(FiveInARowStep.BetweenGames, match.Game.State.Step);
            Run(match, 1f);
            Assert.AreEqual(2, match.Game.State.GameNumber);
            Assert.AreEqual(next, match.Decider, "The newcomer starts.");
        }

        [Test]
        public void FourPeopleWhoTouchNothing_FinishTheMatch()
        {
            FiveInARowMatch match = Start(false, true, true, true);
            for (int i = 0; i < 100000 && !match.IsOver; i++) match.Tick(Frame);
            Assert.IsTrue(match.IsOver);
        }

        [Test]
        public void Room_SettingsReachTheRules()
        {
            var rules = ScriptableObject.CreateInstance<FiveInARowRules>();
            var room = new DraftRoom();
            room.Open("KTM482", "Lucky Fox", "fox");
            room.SetGame(BoardGame.FiveInARow);
            FiveInARowConfig config = FiveInARowMatch.ConfigFor(rules, room);
            Assert.IsTrue(config.IsBlockedRule && config.WinsNeeded == 2 && config.Level == FiveInARowLevel.Normal && config.Size == 15);
            foreach (DraftOption option in room.Options)
            {
                room.SetChoice(option, 2);
                room.SetSwitch(option, false);
            }
            config = FiveInARowMatch.ConfigFor(rules, room);
            Assert.IsTrue(!config.IsBlockedRule && config.WinsNeeded == 3 && config.Level == FiveInARowLevel.Hard);
            Object.DestroyImmediate(rules);
        }
    }
}
