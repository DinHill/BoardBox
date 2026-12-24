using System.Collections.Generic;
using BaseGame.UI;
using NUnit.Framework;
using UnityEngine;

namespace BaseGame.Tests
{
    /// <summary>Taps on the Five in a Row paper forgive small slips, and speech bubbles stay in the window.</summary>
    public sealed class TouchAndTalkTests
    {
        private const int Squares = 15;
        private const int Chosen = 7 * Squares + 7;
        private const float Small = 26f;
        private const float Quick = 0.2f;
        private const float Slow = 0.8f;

        private static readonly Vector2[] Windows =
        {
            new Vector2(540, 900), new Vector2(540, 1168), new Vector2(960, 540), new Vector2(800, 1080), new Vector2(1280, 760), new Vector2(1920, 1080), new Vector2(2560, 1080)
        };

        [TestCase(Chosen, Small, Slow, true, TestName = "Confirms_SameSquareSlowly_Yes")]
        [TestCase(Chosen + 1, Small, Quick, true, TestName = "Confirms_NeighbourQuickly_Yes")]
        [TestCase(Chosen - Squares - 1, Small, Quick, true, TestName = "Confirms_CornerNeighbourQuickly_Yes")]
        [TestCase(Chosen + 1, Small, Slow, false, TestName = "Confirms_NeighbourSlowly_MovesTheChoice")]
        [TestCase(Chosen + 2, Small, Quick, false, TestName = "Confirms_TwoSquaresAway_No")]
        [TestCase(Chosen + 1, 80f, Quick, false, TestName = "Confirms_NeighbourOnBigSquares_No")]
        [TestCase(-1, Small, Quick, false, TestName = "Confirms_NextToThePaper_No")]
        public void Confirms(int tapped, float squareSize, float sinceLast, bool expected) =>
            Assert.AreEqual(expected, RowTouch.Confirms(Chosen, tapped, Squares, squareSize, sinceLast));

        [Test]
        public void Confirms_NothingChosen_No() => Assert.IsFalse(RowTouch.Confirms(-1, 0, Squares, Small, Quick));

        [Test]
        public void Confirms_OtherEndOfNextRow_IsNoNeighbour() =>
            Assert.IsFalse(RowTouch.Confirms(Squares - 1, Squares, Squares, Small, Quick));

        [Test]
        public void Wheel_WithoutKey_NeverZooms([Values(-3f, -0.1f, 0.1f, 1f, 120f)] float delta) => Assert.AreEqual(1f, RowTouch.WheelFactor(delta, false));

        [Test]
        public void Wheel_WithKey_ZoomsInAndOutByTheSame()
        {
            Assert.Greater(RowTouch.WheelFactor(-1f, true), 1f);
            Assert.AreEqual(1f, RowTouch.WheelFactor(1f, true) * RowTouch.WheelFactor(-1f, true), 0.0001f);
            Assert.AreEqual(RowTouch.WheelFactor(1f, true), RowTouch.WheelFactor(120f, true));
        }

        [TestCase(100f, 110f, false)]
        [TestCase(100f, 140f, true)]
        [TestCase(100f, 60f, true)]
        public void Pinch_OnlyWhenFingersReallyMove(float before, float now, bool expected) => Assert.AreEqual(expected, RowTouch.IsPinch(before, now));

        [Test]
        public void Bubble_EveryPlaceInEveryWindow_StaysInsideAndOffThePortrait([ValueSource(nameof(Windows))] Vector2 room)
        {
            var bubble = new Vector2(300f, 90f);
            var portrait = new Vector2(80f, 80f);
            for (float x = 0f; x <= 1f; x += 0.1f)
            {
                for (float y = 0f; y <= 1f; y += 0.1f)
                {
                    var beside = new Rect((room - portrait) * new Vector2(x, y), portrait);
                    Vector2 at = TalkBubbles.PlaceFor(beside, bubble, room);
                    var place = new Rect(at, bubble);
                    Assert.IsTrue(place.xMin >= 0f && place.yMin >= 0f && place.xMax <= room.x && place.yMax <= room.y, $"{place} in {room}");
                    Assert.IsFalse(place.Overlaps(beside), $"{place} covers {beside} in {room}");
                }
            }
        }

        [Test]
        public void Message_PlayersUnderTheBar_GoesBelowAllTheirRows()
        {
            var twoRows = new List<Vector2> { new Vector2(200f, 300f), new Vector2(80f, 190f), new Vector2(700f, 800f) };
            float top = GameScreen.FreeRow(twoRows, 68f, 44f);
            Assert.Greater(top, 300f);
            Assert.Less(top + 44f, 700f);
        }

        [Test]
        public void Message_NobodyUnderTheBar_StaysThere() =>
            Assert.AreEqual(68f, GameScreen.FreeRow(new List<Vector2> { new Vector2(240f, 320f) }, 68f, 44f));

        [Test]
        public void Bubble_LongerLines_StayLonger()
        {
            Assert.Less(TalkBubbles.TimeFor("Hi"), TalkBubbles.TimeFor("Wait for me, I have to answer the door"));
            Assert.AreEqual(TalkBubbles.TimeFor(new string('a', 100)), TalkBubbles.TimeFor(new string('a', 200)));
        }

        [Test]
        public void Bubble_LongLine_IsCut()
        {
            Assert.AreEqual("Hi", TalkBubbles.Shorten("Hi"));
            string cut = TalkBubbles.Shorten(new string('a', 200));
            Assert.LessOrEqual(cut.Length, 90);
            StringAssert.EndsWith("...", cut);
        }
    }
}
