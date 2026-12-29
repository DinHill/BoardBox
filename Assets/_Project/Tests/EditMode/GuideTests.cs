using System.Collections.Generic;
using System.Linq;
using BaseGame.Data;
using BaseGame.Gameplay.Draft;
using BaseGame.UI;
using NUnit.Framework;
using UnityEditor;

namespace BaseGame.Tests
{
    /// <summary>Every game has a short guide and every room setting a line, with the numbers the games really use.</summary>
    public sealed class GuideTests
    {
        private const string Folder = "Assets/_Project/ScriptableObjects/";

        // More than this does not fit on one phone screen.
        private const int MostSteps = 6;
        private const int LongestStep = 130;
        private const int LongestLine = 80;

        private GameNumbers numbers;

        [SetUp]
        public void ReadRules() => numbers = new GameNumbers(Load<MatchTiming>(), Load<LastCardRules>(), Load<HomeStretchRules>(), Load<BillionStreetRules>(), Load<ShortFuseRules>());

        private static T Load<T>() where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(Folder + typeof(T).Name + ".asset");
            Assert.IsNotNull(asset, typeof(T).Name);
            return asset;
        }

        private static DraftRoom RoomFor(BoardGame game)
        {
            var room = new DraftRoom();
            room.Open("KTM482", "Lucky Fox", "fox");
            room.SetGame(game);
            return room;
        }

        private string AllSteps(DraftRoom room) => string.Join(" ", GuideText.Steps(room.Game, numbers, room).Select(step => step.Title + ": " + step.Text));

        [TestCaseSource(typeof(DraftRoom), nameof(DraftRoom.Games))]
        public void Guide_EveryGame_FitsOnOneScreen(BoardGame game)
        {
            Assert.IsNotEmpty(GuideText.Goal(game));
            List<GuideStep> steps = GuideText.Steps(game, numbers);
            Assert.That(steps.Count, Is.InRange(5, MostSteps));
            foreach (GuideStep step in steps)
            {
                Assert.IsNotEmpty(step.Title);
                Assert.That(step.Text.Length, Is.InRange(1, LongestStep), step.Title);
            }
        }

        [TestCaseSource(typeof(DraftRoom), nameof(DraftRoom.Games))]
        public void Settings_EveryChoice_HasAShortLine(BoardGame game)
        {
            foreach (DraftOption option in RoomFor(game).Options)
            {
                int choices = option.Choices?.Length ?? 1;
                for (int i = 0; i < choices; i++)
                {
                    option.Selected = i;
                    Assert.That(GuideText.About(option, game, numbers).Length, Is.InRange(1, LongestLine), option.Label + " " + i);
                }
            }
        }

        [Test]
        public void FullMoon_RoleSwitchesRefreshTheMinimumBeforeAnyoneJoins()
        {
            var host = RoomFor(BoardGame.FullMoon);
            for (int i = 0; i < 4; i++) Assert.IsTrue(host.AddBot());
            int minimum = 0;
            host.OnChanged += () => minimum = host.Deck.Minimum;
            foreach (string label in new[] { RoomOptions.Witch, RoomOptions.Hunter, RoomOptions.Cupid })
            {
                host.SetSwitch(host.Options.Single(option => option.Label == label), true);
                Assert.AreEqual(host.Players.Count + 1, minimum);
                Assert.IsFalse(host.CanStartWithoutThem);
                Assert.IsNotEmpty(host.WaitingFor());
                Assert.IsTrue(host.AddBot());
                Assert.IsEmpty(host.WaitingFor());
                StringAssert.Contains(label, AllSteps(host));
            }
        }

        [Test]
        public void FullMoon_DeckFollowsHostAndDefaultsForOlderRooms()
        {
            var host = RoomFor(BoardGame.FullMoon);
            var guest = RoomFor(BoardGame.FullMoon);
            host.SetSwitch(host.Options.Single(option => option.Label == RoomOptions.Seer), false);
            var setup = host.ToSetup();
            CollectionAssert.AreEqual(new[] { 1, 0, 1, 0, 0, 0 }, setup.options);
            guest.Follow(setup);
            Assert.IsFalse(guest.IsOn(RoomOptions.Seer));
            StringAssert.DoesNotContain("Seer", AllSteps(guest));
            StringAssert.Contains("Guard", AllSteps(guest));
            setup.options = new[] { 1 };
            guest.Follow(setup);
            Assert.IsTrue(guest.IsOn(RoomOptions.Seer));
            Assert.IsTrue(guest.IsOn(RoomOptions.Guard));
        }

        [Test]
        public void Guide_HomeStretch_FollowsTheRuleSetOfTheRoom()
        {
            DraftRoom room = RoomFor(BoardGame.HomeStretch);
            StringAssert.Contains("Safe squares", AllSteps(room));
            room.SetChoice(room.Options.First(option => option.Label == RoomOptions.RuleSet), 1);
            StringAssert.Contains("a 1 or a 6", AllSteps(room));
            StringAssert.DoesNotContain("Safe squares", AllSteps(room));
        }

        [Test]
        public void Guide_StreetOptionsFitTogetherAndRaceShowsWholeSeconds()
        {
            var room = RoomFor(BoardGame.BillionStreet);
            room.SetChoice(room.Options.First(option => option.Label == RoomOptions.Match), 1);
            room.SetSwitch(room.Options.First(option => option.Label == RoomOptions.Auctions), true);
            var steps = GuideText.Steps(room.Game, numbers, room);
            Assert.LessOrEqual(steps.Count, MostSteps);
            Assert.IsTrue(steps.All(step => step.Text.Length <= LongestStep));
            StringAssert.Contains("trade", AllSteps(room));
            StringAssert.Contains("highest bid", AllSteps(room));
            Assert.AreEqual(23, numbers.TurnSeconds(BoardGame.HomeStretch, TurnSpeed.Relaxed));
            Assert.AreEqual(8, numbers.TurnSeconds(BoardGame.HomeStretch, TurnSpeed.Fast));
        }

        [Test]
        public void Guide_BillionStreet_NamesOnlyTheWaysToWinThatAreOn()
        {
            DraftRoom room = RoomFor(BoardGame.BillionStreet);
            StringAssert.Contains("4 resorts", AllSteps(room));
            foreach (DraftOption option in room.Options) room.SetSwitch(option, false);
            StringAssert.DoesNotContain("Win at once", AllSteps(room));
            StringAssert.Contains("20 rounds", AllSteps(room));
        }

        [Test]
        public void Guide_FiveInARow_LeavesOutTheBlockedRuleWhenItIsOff()
        {
            DraftRoom room = RoomFor(BoardGame.FiveInARow);
            StringAssert.Contains("Blocked", AllSteps(room));
            room.SetSwitch(room.Options.First(option => option.Label == RoomOptions.BlockedEnds), false);
            StringAssert.DoesNotContain("Blocked", AllSteps(room));
        }

        [Test]
        public void Settings_TurnSpeed_SaysTheRealSeconds()
        {
            DraftOption speed = RoomFor(BoardGame.LastCard).Options.First(option => option.Label == RoomOptions.TurnSpeed);
            StringAssert.StartsWith("20 seconds", GuideText.About(speed, BoardGame.LastCard, numbers));
            StringAssert.StartsWith("15 seconds", GuideText.About(speed, BoardGame.HomeStretch, numbers));
            speed.Selected = (int)TurnSpeed.Fast;
            StringAssert.StartsWith("10 seconds", GuideText.About(speed, BoardGame.LastCard, numbers));
            speed.Selected = (int)TurnSpeed.Off;
            StringAssert.StartsWith("No timer", GuideText.About(speed, BoardGame.LastCard, numbers));
        }

        [Test]
        public void RoomLines_LeaveOutSwitchesThatAreOff()
        {
            DraftRoom room = RoomFor(BoardGame.LastCard);
            List<string> lines = GuideText.RoomLines(room, numbers);
            Assert.IsTrue(lines.Any(line => line.StartsWith(RoomOptions.Stacking)));
            Assert.IsFalse(lines.Any(line => line.StartsWith(RoomOptions.JumpIn)));
        }
    }
}
