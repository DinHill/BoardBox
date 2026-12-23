using System.Collections.Generic;
using System.Linq;
using BaseGame.Data;
using BaseGame.Gameplay;
using BaseGame.Gameplay.Draft;
using BaseGame.Rules.FullMoon;
using NUnit.Framework;
using UnityEngine;

namespace BaseGame.Tests
{
    /// <summary>The clock and the bots of a practice game of Full Moon.</summary>
    public class PracticeVillageTests
    {
        private const float Frame = 0.1f;
        private const float Talk = 90f;
        private const float GameLimit = 3600f;
        private MatchTiming timing;

        [SetUp]
        public void SetUp() => timing = ScriptableObject.CreateInstance<MatchTiming>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(timing);

        private PracticeVillage Start(ulong seed, params MoonRole[] roles)
        {
            List<DraftPlayer> players = Enumerable.Range(0, roles.Length).Select(i => new DraftPlayer { Id = "p" + i, Name = "P" + i, Avatar = "fox", IsBot = i > 0 }).ToList();
            return new PracticeVillage(players, timing, Talk, seed, roles);
        }

        private static void RunTo(PracticeVillage village, MoonPhase phase)
        {
            for (float time = 0f; village.Game.Phase != phase; time += Frame)
            {
                Assert.Less(time, GameLimit, "never got to " + phase);
                village.Tick(Frame);
            }
        }

        [Test]
        public void Night_EndsSoonAfterYourPick()
        {
            PracticeVillage village = Start(1, MoonRole.Seer, MoonRole.Wolf, MoonRole.Guard, MoonRole.Villager, MoonRole.Villager);
            RunTo(village, MoonPhase.Night);
            Assert.AreEqual(timing.MoonNight, village.TimeLeft, Frame);
            village.Pick(1);
            Assert.AreEqual("wolf", village.View.players[1].found);
            Assert.LessOrEqual(village.TimeLeft, timing.MoonAfterPick);
        }

        [Test]
        public void Night_TheWolfAttacksHoweverQuickYouAre()
        {
            for (ulong seed = 1; seed <= 20; seed++)
            {
                PracticeVillage village = Start(seed, MoonRole.Seer, MoonRole.Wolf, MoonRole.Villager, MoonRole.Villager, MoonRole.Villager);
                RunTo(village, MoonPhase.Night);
                village.Pick(2);
                RunTo(village, MoonPhase.Morning);
                Assert.GreaterOrEqual(village.View.@out, 0, "nobody protects here, so somebody is out");
            }
        }

        [Test]
        public void Night_IsShortWithNothingToDo()
        {
            PracticeVillage village = Start(1, MoonRole.Villager, MoonRole.Wolf, MoonRole.Guard, MoonRole.Seer, MoonRole.Villager);
            RunTo(village, MoonPhase.Night);
            Assert.AreEqual(timing.MoonShortNight, village.TimeLeft, Frame);
            Assert.Greater(timing.MoonShortNight, timing.MoonBotLongest, "the bots need time to act");
        }

        [Test]
        public void Talk_EndsEarlyWhenEveryoneWantsToVote()
        {
            PracticeVillage village = Start(2, MoonRole.Wolf, MoonRole.Seer, MoonRole.Guard, MoonRole.Villager, MoonRole.Villager);
            RunTo(village, MoonPhase.Talk);
            village.WantVote();
            float time = 0f;
            for (; village.Game.Phase == MoonPhase.Talk; time += Frame) village.Tick(Frame);
            Assert.Less(time, timing.MoonBotLongest + timing.MoonAllIn + 1f);
        }

        [Test]
        public void Talk_LastsTheChosenTimeWhenYouAreNotReady()
        {
            PracticeVillage village = Start(2, MoonRole.Wolf, MoonRole.Seer, MoonRole.Guard, MoonRole.Villager, MoonRole.Villager);
            RunTo(village, MoonPhase.Talk);
            float time = 0f;
            for (; village.Game.Phase == MoonPhase.Talk; time += Frame) village.Tick(Frame);
            Assert.AreEqual(Talk, time, 1f);
        }

        [Test]
        public void Games_EndWithoutYouDoingAnything([Values(5, 6, 7, 8)] int players)
        {
            for (ulong seed = 1; seed <= 5; seed++)
            {
                PracticeVillage village = Start(seed, MoonGame.RolesFor(players).ToArray());
                RunTo(village, MoonPhase.Over);
                Assert.IsTrue(village.View.winner is "village" or "wolves");
                Assert.IsTrue(village.View.players.All(player => player.Role != MoonRole.Unknown), "every role is shown at the end");
            }
        }
    }
}
