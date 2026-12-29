using BaseGame.Rules.LastCard;
using BaseGame.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.Tests
{
    public sealed class MotionTests
    {
        private bool previous;

        [SetUp]
        public void Start()
        {
            previous = UiMotion.Reduced;
            UiMotion.Reduced = false;
        }

        [TearDown]
        public void Restore() => UiMotion.Reduced = previous;

        [Test]
        public void ReduceDuringMove_FinishesMovesAndKeepsReadingPause()
        {
            var timeline = new Timeline();
            int landed = 0;
            timeline.Add(1f, t => { if (t == 1f) landed++; });
            timeline.Add(1f, t => { if (t == 1f) landed++; });
            timeline.Wait(0.5f);
            timeline.Then(() => landed++);
            timeline.Tick(0.75f);
            UiMotion.Reduced = true;
            timeline.Tick(0.25f);
            Assert.AreEqual(2, landed);
            timeline.Tick(0.25f);
            Assert.AreEqual(3, landed);
            Assert.IsFalse(timeline.IsBusy);
        }

        [Test]
        public void ReduceDuringDeal_LandsVisibleAndQueuedCardsOnceInOrder()
        {
            var layer = new VisualElement();
            var cards = new CardFlights<PlayingCard, CardView>(layer);
            var spot = new CardSpot(Vector2.zero, 100f);
            string order = "";
            cards.Fly(spot, spot, null, false, 0f, () => order += "A");
            cards.Fly(spot, spot, null, false, 1f, () => order += "B");
            cards.Tick(0.1f);
            Assert.IsEmpty(order);
            UiMotion.Reduced = true;
            cards.Tick(0f);
            cards.Tick(2f);
            Assert.AreEqual("AB", order);
            Assert.IsFalse(cards.IsBusy);
            foreach (VisualElement view in layer.Children())
                Assert.AreEqual(DisplayStyle.None, view.style.display.value);
        }

        [Test]
        public void Flight_KeepsTimeLeftOverAfterDealDelay()
        {
            var cards = new CardFlights<PlayingCard, CardView>(new VisualElement());
            var spot = new CardSpot(Vector2.zero, 100f);
            int landed = 0;
            cards.Fly(spot, spot, null, false, 0.04f, () => landed++);
            cards.Tick(0.10f);
            cards.Tick(0.159f);
            Assert.AreEqual(0, landed);
            cards.Tick(0.002f);
            Assert.AreEqual(1, landed);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Pair_PlaysOneCueAndLandsOnBothResults(bool reduced)
        {
            UiMotion.Reduced = reduced;
            var timeline = new Timeline();
            var first = new DieView();
            var second = new DieView();
            int rolls = 0, taps = 0;
            first.QueueRoll(timeline, 2, () => rolls++, () => taps++, second, 4);
            timeline.Tick(0.25f);
            Assert.AreEqual(reduced ? 0 : 1, rolls);
            Assert.AreEqual(0, taps);
            if (reduced) Assert.AreEqual(6, first.Value);
            else Assert.Less(second.style.rotate.value.angle.value, 0f);
            timeline.Tick(reduced ? 0.06f : 0.66f);
            Assert.AreEqual(2, first.Value);
            Assert.AreEqual(4, second.Value);
            Assert.AreEqual(reduced, timeline.IsBusy);
            timeline.Tick(1f);
            Assert.AreEqual(reduced ? 1 : 0, taps);
            Assert.AreEqual(1, taps + rolls);
            Assert.IsFalse(timeline.IsBusy);
        }

        [Test]
        public void Roll_LandsUprightOnTheRequestedFace()
        {
            var die = new DieView();
            die.ShowRoll(0.5f, 3);
            Assert.Greater(die.style.scale.value.value.x, die.style.scale.value.value.y);
            die.ShowRoll(1f, 3);
            Assert.AreEqual(3, die.Value);
            Assert.AreEqual(1f, die.style.scale.value.value.x);
            Assert.AreEqual(1f, die.style.scale.value.value.y);
            Assert.AreEqual(0f, die.style.rotate.value.angle.value);
        }
    }
}
