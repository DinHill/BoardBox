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
