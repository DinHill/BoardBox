using System.Collections.Generic;
using BaseGame.Data;
using BaseGame.Gameplay;
using BaseGame.Gameplay.Draft;
using BaseGame.Rules.LastCard;
using NUnit.Framework;
using UnityEngine;

namespace BaseGame.Tests
{
    /// <summary>Timers, bots and safe moves of a running Last Card game.</summary>
    public class LastCardMatchTests
    {
        private const float Frame = 0.1f;
        private static readonly PlayingCard RedFive = new PlayingCard(CardColour.Red, CardKind.Number, 5);
        private static readonly PlayingCard RedOne = new PlayingCard(CardColour.Red, CardKind.Number, 1);
        private static readonly PlayingCard BlueNine = new PlayingCard(CardColour.Blue, CardKind.Number, 9);
        private MatchTiming timing;

        [SetUp]
        public void SetUp() => timing = ScriptableObject.CreateInstance<MatchTiming>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(timing);

        private LastCardMatch Start(bool[] bots, TurnSpeed speed = TurnSpeed.Normal, LastCardConfig config = null)
        {
            var match = new LastCardMatch(config ?? new LastCardConfig(), bots, timing, speed, 3);
            LastCardState s = match.Game.State;
            s.Turn = 0;
            s.Discard.Add(RedFive);
            s.Colour = CardColour.Red;
            foreach (List<PlayingCard> hand in s.Hands)
            {
                hand.Clear();
                hand.AddRange(new[] { BlueNine, BlueNine, BlueNine });
            }
            return match;
        }

        private static void Run(BoardMatch match, float seconds)
        {
            for (float time = 0f; time < seconds; time += Frame) match.Tick(Frame);
        }

        [TestCase(TurnSpeed.Fast, 10f)]
        [TestCase(TurnSpeed.Normal, 20f)]
        [TestCase(TurnSpeed.Relaxed, 30f)]
        public void Turn_RunningOutOfTimeDrawsOneAndKeepsIt(TurnSpeed speed, float seconds)
        {
            LastCardMatch match = Start(new[] { false, false }, speed);
            Run(match, seconds - 1f);
            Assert.AreEqual(0, match.Game.State.Turn);
            Assert.Less(match.TimeLeft, 0.15f);
            Assert.AreEqual(1f, match.SecondsLeft, 0.2f);
            Run(match, 1.5f);
            Assert.AreEqual(1, match.Game.State.Turn);
            Assert.AreEqual(4, match.Game.State.Hands[0].Count);
            Assert.Greater(match.TimeLeft, 0.9f);
        }

        [Test]
        public void Turn_WithTimersOffWaits()
        {
            LastCardMatch match = Start(new[] { false, false }, TurnSpeed.Off);
            Run(match, 200f);
            Assert.AreEqual(0, match.Game.State.Turn);
            Assert.AreEqual(1f, match.TimeLeft);
            Assert.AreEqual(-1f, match.SecondsLeft);
        }

        [Test]
        public void DrawnCard_UsesTheTimeLeftInTheTurn()
        {
            LastCardMatch match = Start(new[] { false, false });
            match.Game.State.Deck.Add(RedOne);
            Run(match, 15f);
            Assert.IsTrue(match.Submit(new LastCardMove(0, LastCardAction.Draw)));
            Assert.Less(match.TimeLeft, 0.3f);
            Run(match, 6f);
            Assert.AreEqual(1, match.Game.State.Turn);
            Assert.AreEqual(4, match.Game.State.Hands[0].Count);
        }

        [Test]
        public void Bot_ThinksForOneToTwoSeconds()
        {
            LastCardMatch match = Start(new[] { true, false });
            match.Game.State.Hands[0].Add(RedOne);
            Run(match, 0.9f);
            Assert.AreEqual(0, match.Game.State.Turn);
            Run(match, 1.5f);
            Assert.AreEqual(1, match.Game.State.Turn);
        }

        [Test]
        public void Bot_AlwaysCallsAndCatchesAfterTwoSeconds()
        {
            LastCardMatch match = Start(new[] { false, true, true });
            List<PlayingCard> yours = match.Game.State.Hands[0];
            yours.Clear();
            yours.AddRange(new[] { RedOne, BlueNine });
            match.Submit(new LastCardMove(0, LastCardAction.Play, RedOne));
            Run(match, 1.8f);
            Assert.AreEqual(1, yours.Count, "People get two seconds first.");
            Run(match, 0.5f);
            Assert.AreEqual(3, yours.Count);

            LastCardMatch other = Start(new[] { true, false });
            other.Game.State.Hands[0].Clear();
            other.Game.State.Hands[0].AddRange(new[] { RedOne, BlueNine });
            Run(other, 2.5f);
            Assert.AreEqual(1, other.Game.State.Hands[0].Count);
            Assert.AreEqual(LastCardState.None, other.Game.State.Exposed);
        }

        [Test]
        public void Penalty_WithNoAnswerIsDrawnForYou()
        {
            LastCardMatch match = Start(new[] { false, false });
            match.Game.State.Pending = 4;
            match.Game.State.Discard.Add(new PlayingCard(CardColour.Red, CardKind.DrawTwo));
            Run(match, 1.5f);
            Assert.AreEqual(7, match.Game.State.Hands[0].Count);
        }

        [Test]
        public void Hold_StopsTheTimerWhileTheTableIsMoving()
        {
            LastCardMatch match = Start(new[] { false, false });
            match.Hold(5f);
            Run(match, 5f);
            Assert.Greater(match.TimeLeft, 0.98f);
        }

        [Test]
        public void Race_GoesOnToTheNextRoundByItself()
        {
            LastCardMatch match = Start(new[] { false, false }, config: new LastCardConfig { IsRace = true });
            match.Game.State.Hands[0].Clear();
            match.Game.State.Hands[0].Add(RedOne);
            match.Submit(new LastCardMove(0, LastCardAction.Play, RedOne));
            Assert.AreEqual(LastCardStep.RoundOver, match.Game.State.Step);
            Run(match, 5.5f);
            Assert.AreEqual(2, match.Game.State.Round);
        }

        [Test]
        public void AGameWhereNobodyTouchesAnythingEnds()
        {
            LastCardMatch match = Start(new[] { false, true, true });
            for (int i = 0; i < 400000 && !match.IsOver; i++) match.Tick(Frame);
            Assert.IsTrue(match.IsOver);
        }

        [Test]
        public void Config_TakesTheRoomsSettings()
        {
            var rules = ScriptableObject.CreateInstance<LastCardRules>();
            var room = new DraftRoom();
            room.Open("KTM482", "Lucky Fox", "fox");
            LastCardConfig config = LastCardMatch.ConfigFor(rules, room);
            Assert.IsTrue(config.Stacking);
            Assert.IsFalse(config.IsRace || config.Mix || config.JumpIn);
            Assert.AreEqual(TurnSpeed.Normal, room.Speed);
            foreach (DraftOption option in room.Options)
            {
                if (option.Choices == null) room.SetSwitch(option, true);
                else room.SetChoice(option, option.Choices.Length - 1);
            }
            config = LastCardMatch.ConfigFor(rules, room);
            Assert.IsTrue(config.IsRace && config.Mix && config.DoublePlay && config.DrawUntilPlay && config.SevenZero && config.JumpIn && config.NoChallenge);
            Assert.AreEqual(TurnSpeed.Off, room.Speed);
            Object.DestroyImmediate(rules);
        }
    }
}
