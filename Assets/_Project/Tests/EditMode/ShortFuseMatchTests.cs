using BaseGame.Data;
using BaseGame.Gameplay;
using BaseGame.Gameplay.Draft;
using BaseGame.Rules.ShortFuse;
using NUnit.Framework;
using UnityEngine;

namespace BaseGame.Tests
{
    /// <summary>Timers, bots and the No Way window of a running Short Fuse match.</summary>
    public class ShortFuseMatchTests
    {
        private const float Frame = 0.1f;
        private MatchTiming timing;

        [SetUp]
        public void SetUp() => timing = ScriptableObject.CreateInstance<MatchTiming>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(timing);

        private ShortFuseMatch Start(TurnSpeed speed, params bool[] bots)
        {
            var match = new ShortFuseMatch(new ShortFuseConfig(), bots, timing, speed, 3);
            match.Game.State.Turn = 0;
            return match;
        }

        private static void Run(BoardMatch match, float seconds)
        {
            for (float time = 0f; time < seconds; time += Frame) match.Tick(Frame);
        }

        private static void Give(ShortFuseMatch match, int seat, params FuseCard[] cards)
        {
            match.Game.State.Hands[seat].Clear();
            match.Game.State.Hands[seat].AddRange(cards);
        }

        [Test]
        public void RunningOutOfTime_DrawsForYou()
        {
            ShortFuseMatch match = Start(TurnSpeed.Normal, false, false);
            Run(match, 19.5f);
            Assert.AreEqual(0, match.Game.History.Count);
            Run(match, 1f);
            Assert.AreEqual(ShortFuseAction.Draw, match.Game.History[0].Action);
        }

        [Test]
        public void TheWindow_StaysOpenThreeSecondsAtEverySpeed([Values] TurnSpeed speed)
        {
            ShortFuseMatch match = Start(speed, false, false);
            Give(match, 0, FuseCard.Shake);
            Give(match, 1, FuseCard.Cookie);
            Assert.IsTrue(match.Submit(new ShortFuseMove(0, ShortFuseAction.Play, FuseCard.Shake)));
            Run(match, 2.7f);
            Assert.AreEqual(ShortFuseStep.Window, match.Game.State.Step);
            Run(match, 0.6f);
            Assert.AreEqual(ShortFuseStep.Turn, match.Game.State.Step);
        }

        [Test]
        public void ANoWay_OpensTheWindowAgain()
        {
            ShortFuseMatch match = Start(TurnSpeed.Normal, false, false);
            Give(match, 0, FuseCard.Shake);
            Give(match, 1, FuseCard.NoWay);
            match.Submit(new ShortFuseMove(0, ShortFuseAction.Play, FuseCard.Shake));
            Run(match, 2f);
            Assert.IsTrue(match.Submit(new ShortFuseMove(1, ShortFuseAction.NoWay)));
            Run(match, 2.7f);
            Assert.AreEqual(ShortFuseStep.Window, match.Game.State.Step);
            Assert.IsTrue(match.Game.State.IsCancelled);
        }

        [Test]
        public void ABotsNoWay_ComesAfterAMomentAndInsideTheWindow()
        {
            int said = 0;
            for (ulong seed = 0; seed < 60; seed++)
            {
                var match = new ShortFuseMatch(new ShortFuseConfig(), new[] { false, true }, timing, TurnSpeed.Normal, seed);
                match.Game.State.Turn = 0;
                Give(match, 0, FuseCard.PassTheBox);
                Give(match, 1, FuseCard.NoWay, FuseCard.NoWay);
                match.Submit(new ShortFuseMove(0, ShortFuseAction.Play, FuseCard.PassTheBox));
                Run(match, 0.6f);
                Assert.AreEqual(1, match.Game.History.Count, "Nobody answers at once.");
                Run(match, 1.9f);
                if (match.Game.History.Count > 1) said++;
            }
            Assert.Greater(said, 0);
        }

        [Test]
        public void PeopleWhoTouchNothing_FinishTheMatch([Values(2, 4, 6)] int players)
        {
            var bots = new bool[players];
            for (int seat = 1; seat < players; seat++) bots[seat] = true;
            ShortFuseMatch match = Start(TurnSpeed.Normal, bots);
            for (int i = 0; i < 100000 && !match.IsOver; i++) match.Tick(Frame);
            Assert.IsTrue(match.IsOver);
        }

        [Test]
        public void Room_SettingsReachTheRules()
        {
            var rules = ScriptableObject.CreateInstance<ShortFuseRules>();
            var room = new DraftRoom();
            room.Open("KTM482", "Lucky Fox", "fox");
            room.SetGame(BoardGame.ShortFuse);
            Assert.IsTrue(ShortFuseMatch.ConfigFor(rules, room).HasGhosts);
            foreach (DraftOption option in room.Options) room.SetSwitch(option, false);
            Assert.IsFalse(ShortFuseMatch.ConfigFor(rules, room).HasGhosts);
            Object.DestroyImmediate(rules);
        }
    }
}
