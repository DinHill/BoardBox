using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BaseGame.Rules;
using BaseGame.Rules.FullMoon;
using NUnit.Framework;
using UnityEngine;

namespace BaseGame.Tests
{
    /// <summary>The rules of Full Moon, checked with the same cases as the room server's.</summary>
    public class FullMoonRulesTests
    {
        private const int StepLimit = 400;

        // JsonUtility fills these in.
#pragma warning disable CS0649
        [Serializable]
        private sealed class CaseFile { public Case[] cases; }

        [Serializable]
        private sealed class Case
        {
            public string name;
            public string[] roles;
            public Step[] steps;
        }

        [Serializable]
        private sealed class Step
        {
            public bool next;
            public int[] random;
            public int seat;
            public int target;
            public bool ok;
            public bool check;
            public string phase;
            public string alive;
            public int @out;
            public string winner;
        }
#pragma warning restore CS0649

        private static string CasePath => Path.Combine(Application.dataPath, "../web/test/moon-cases.json");
        private static Case[] Cases => JsonUtility.FromJson<CaseFile>(File.ReadAllText(CasePath)).cases;
        private static IEnumerable<string> CaseNames => Cases.Select(one => one.name);

        [TestCaseSource(nameof(CaseNames))]
        public void SharedCase_GoesAsOnTheServer(string name)
        {
            Case one = Cases.First(other => other.name == name);
            var picks = new Queue<int>();
            var game = new MoonGame(one.roles.Select(MoonNames.Read<MoonRole>).ToList(), _ => picks.Dequeue());
            for (int i = 0; i < one.steps.Length; i++)
            {
                Step step = one.steps[i];
                if (step.next)
                {
                    foreach (int pick in step.random ?? Array.Empty<int>()) picks.Enqueue(pick);
                    game.Next();
                }
                else Assert.AreEqual(step.ok, game.Pick(step.seat, step.target), "step " + i);
                if (!step.check) continue;
                Assert.AreEqual(step.phase, MoonNames.Of(game.Phase), "phase, step " + i);
                Assert.AreEqual(step.alive, string.Concat(game.Alive.Select(alive => alive ? "1" : "0")), "alive, step " + i);
                Assert.AreEqual(step.@out, game.Out, "out, step " + i);
                string winner = game.Outcome;
                Assert.AreEqual(step.winner, winner, "winner, step " + i);
            }
        }

        [TestCase(5, 1)]
        [TestCase(6, 2)]
        [TestCase(7, 2)]
        [TestCase(8, 2)]
        public void Deal_GivesTheRolesOfTheTable(int players, int wolves)
        {
            List<MoonRole> roles = MoonGame.Deal(players, new Pcg32(5).Next);
            Assert.AreEqual(players, roles.Count);
            Assert.AreEqual(wolves, roles.Count(role => role == MoonRole.Wolf));
            Assert.AreEqual(1, roles.Count(role => role == MoonRole.Seer));
            Assert.AreEqual(1, roles.Count(role => role == MoonRole.Guard));
        }

        [Test]
        public void BotGames_EndAndShowNobodyASecret([Values(5, 6, 7, 8)] int players, [Values] bool seer, [Values] bool guard)
        {
            for (ulong seed = 1; seed <= 30; seed++)
            {
                var random = new Pcg32(seed);
                var game = new MoonGame(MoonGame.Deal(players, random.Next, new MoonDeck(seer, guard)), random.Next);
                Assert.AreEqual(players >= 6 && seer ? 2 : 1, game.Roles.Count(role => role == MoonRole.Wolf));
                Assert.AreEqual(seer, game.Roles.Contains(MoonRole.Seer));
                Assert.AreEqual(guard, game.Roles.Contains(MoonRole.Guard));
                int steps = 0;
                while (game.Phase != MoonPhase.Over)
                {
                    Assert.Less(steps++, StepLimit, "the game ends");
                    for (int seat = 0; seat < players; seat++)
                    {
                        MoonSaid? said = MoonBot.Say(game, seat, random.Next);
                        if (said.HasValue) Assert.IsTrue(game.Say(said.Value));
                        int target = MoonBot.Pick(game, seat, random.Next);
                        if (target != MoonGame.None) Assert.IsTrue(game.Pick(seat, target));
                        if (target >= 0 && game.Roles[seat] == MoonRole.Wolf) Assert.AreNotEqual(MoonRole.Wolf, game.Roles[target], "a wolf bot never goes against its pack");
                        CheckViews(game);
                    }
                    game.Next();
                    CheckViews(game);
                }
            }
        }

        [Test]
        public void ExpandedDeck_PlaysToTheEndAndKeepsPrivateChoicesPrivate()
        {
            var deck = new MoonDeck(true, true, true, true, true);
            Assert.Throws<ArgumentOutOfRangeException>(() => MoonGame.RolesFor(7, deck));
            for (ulong seed = 1; seed <= 40; seed++)
            {
                var random = new Pcg32(seed);
                var game = new MoonGame(MoonGame.Deal(8, random.Next, deck), random.Next);
                for (int step = 0; step < StepLimit && game.Phase != MoonPhase.Over; step++)
                {
                    for (int seat = 0; seat < game.Players; seat++)
                    {
                        int target = MoonBot.Pick(game, seat, random.Next);
                        if (target != MoonGame.None) Assert.IsTrue(game.Pick(seat, target));
                    }
                    CheckViews(game);
                    game.Next();
                }
                Assert.AreEqual(MoonPhase.Over, game.Phase, "seed " + seed);
            }
        }

        // Every seat, and somebody who only watches.
        private static void CheckViews(MoonGame game)
        {
            for (int you = MoonGame.None; you < game.Players; you++)
            {
                var view = new MoonView { players = Enumerable.Range(0, game.Players).Select(_ => new MoonSeatView()).ToArray() };
                game.Show(view, you);
                MoonRole yours = you >= 0 ? game.Roles[you] : MoonRole.Unknown;
                if (yours != MoonRole.Witch)
                {
                    Assert.IsFalse(view.canHeal || view.canPoison);
                    Assert.AreEqual(MoonGame.None, view.victim);
                }
                if (yours != MoonRole.Cupid && game.Phase != MoonPhase.Over) Assert.IsEmpty(view.lovers);
                for (int seat = 0; seat < game.Players; seat++)
                {
                    MoonSeatView shown = view.players[seat];
                    bool isPack = yours == MoonRole.Wolf && game.Roles[seat] == MoonRole.Wolf;
                    if (seat != you && !isPack && game.Alive[seat] && game.Phase != MoonPhase.Over)
                        Assert.AreEqual(MoonRole.Unknown, shown.Role, "a living player's role");
                    if (seat != you && ((game.Phase == MoonPhase.Night && !isPack) || game.Phase == MoonPhase.Vote))
                        Assert.AreEqual(MoonGame.None, shown.pick, "somebody else's choice");
                    if (yours != MoonRole.Seer) Assert.IsEmpty(shown.found);
                    if (game.Phase == MoonPhase.Night) Assert.IsFalse(shown.done, "who is awake");
                    if (you >= 0) Assert.AreEqual(game.CanPick(you, seat), view.CanPick(seat), "the screen offers what the rules allow");
                }
            }
        }
    }
}
