using System.Collections.Generic;
using BaseGame.UI;
using NUnit.Framework;
using UnityEngine;

namespace BaseGame.Tests
{
    /// <summary>The interface fits every window: nothing on the table overlaps or leaves its space.</summary>
    public sealed class UiLayoutTests
    {
        private const float Tolerance = 0.5f;

        // Browser window sizes: phones both ways up (with and without the browser's bars), tablets, laptops, desktops, ultrawide.
        private static readonly Vector2[] Windows =
        {
            new Vector2(568, 320), new Vector2(667, 375), new Vector2(740, 340), new Vector2(844, 390), new Vector2(932, 430), new Vector2(900, 580),
            new Vector2(320, 568), new Vector2(360, 640), new Vector2(390, 664), new Vector2(390, 844), new Vector2(430, 932),
            new Vector2(768, 1024), new Vector2(820, 1180), new Vector2(1024, 768), new Vector2(1180, 820),
            new Vector2(1280, 720), new Vector2(1366, 650), new Vector2(1366, 768), new Vector2(1536, 730), new Vector2(1920, 950),
            new Vector2(1920, 1080), new Vector2(2338, 1080), new Vector2(2560, 1080), new Vector2(2560, 1440), new Vector2(3840, 2160), new Vector2(1000, 1000)
        };

        private static readonly float[] InterfaceSizes = { 0.9f, 1f, 1.15f };

        [Test]
        public void Fit_EveryWindow_KeepsTextReadable([ValueSource(nameof(Windows))] Vector2 window)
        {
            var fit = new ScreenFit(window, 1f);
            // The smallest text is 16: it stays 9 browser pixels or more, even on the smallest phone.
            Assert.GreaterOrEqual(fit.Scale * 16f, 9f);
            Assert.AreEqual(window.x, fit.Size.x * fit.Scale, 0.01f);
            Assert.AreEqual(window.y, fit.Size.y * fit.Scale, 0.01f);
        }

        [TestCase(844, 390, true, false)]
        [TestCase(390, 844, true, true)]
        [TestCase(768, 1024, false, true)]
        [TestCase(1366, 650, false, false)]
        [TestCase(2338, 1080, false, false)]
        public void Fit_Window_PicksArrangement(float width, float height, bool compact, bool upright)
        {
            var fit = new ScreenFit(new Vector2(width, height), 1f);
            Assert.AreEqual(compact, fit.IsCompact);
            Assert.AreEqual(upright, fit.IsUpright);
        }

        [Test]
        public void Table_EveryWindowAndPlayerCount_NothingOverlapsOrLeaves(
            [ValueSource(nameof(Windows))] Vector2 window, [ValueSource(nameof(InterfaceSizes))] float interfaceSize, [Values(0f, ScreenFit.ChatWidth)] float chat)
        {
            var fit = new ScreenFit(window, interfaceSize);
            // There, chat slides over the table and takes no room from it.
            if (chat > 0f && fit.IsDrawer) return;
            float around = (fit.Margin + fit.ClothEdge) * 2f;
            var room = new Vector2(fit.Size.x - around - chat, fit.Size.y - around - fit.BarHeight);

            var layout = new TableLayout();
            for (int opponents = 1; opponents <= TableLayout.MaxOpponents; opponents++)
            {
                layout.Compute(room, opponents, fit.IsCompact);
                CheckParts(layout, room, window + " with " + opponents + " opponents");
                for (int cards = 1; cards <= 20; cards++) CheckHand(layout, cards, window + " with " + cards + " cards");
            }
        }

        private static void CheckParts(TableLayout layout, Vector2 room, string at)
        {
            var parts = new List<(string name, Rect rect)>
            {
                ("deck", layout.Deck), ("direction", layout.Direction), ("pile", layout.Pile), ("turn", layout.Turn),
                ("you", layout.You), ("hand", layout.Hand), ("actions", layout.Actions)
            };
            for (int i = 0; i < layout.OpponentCount; i++) parts.Add(("opponent " + i, layout.Opponents[i]));
            if (layout.LeftProp.width > 0f)
            {
                parts.Add(("left prop", layout.LeftProp));
                parts.Add(("right prop", layout.RightProp));
            }

            for (int i = 0; i < parts.Count; i++)
            {
                Rect a = parts[i].rect;
                Assert.IsTrue(a.xMin >= -Tolerance && a.yMin >= -Tolerance && a.xMax <= room.x + Tolerance && a.yMax <= room.y + Tolerance,
                    parts[i].name + " " + a + " leaves " + room + ", " + at);
                for (int j = i + 1; j < parts.Count; j++)
                {
                    Rect b = parts[j].rect;
                    bool overlaps = a.xMin < b.xMax - Tolerance && b.xMin < a.xMax - Tolerance && a.yMin < b.yMax - Tolerance && b.yMin < a.yMax - Tolerance;
                    Assert.IsFalse(overlaps, parts[i].name + " " + a + " covers " + parts[j].name + " " + b + ", " + at);
                }
            }
            Assert.GreaterOrEqual(layout.PileCard, 70f, "pile, " + at);
            Assert.GreaterOrEqual(layout.YourAvatar, 50f, "your portrait, " + at);
            Assert.GreaterOrEqual(layout.Turn.width, 160f, "turn, " + at);
            for (int i = 0; i < layout.OpponentCount; i++) Assert.GreaterOrEqual(layout.Opponents[i].width, 90f, "opponent, " + at);
        }

        private static void CheckHand(TableLayout layout, int cards, string at)
        {
            float before = float.MinValue;
            for (int i = 0; i < cards; i++)
            {
                Vector2 corner = layout.HandCardAt(i, cards, out float lean);
                var size = new Vector2(layout.HandCard * 5f / 7f, layout.HandCard);
                float turn = Mathf.Abs(lean) * Mathf.Deg2Rad;
                var reach = new Vector2(size.x * Mathf.Cos(turn) + size.y * Mathf.Sin(turn), size.x * Mathf.Sin(turn) + size.y * Mathf.Cos(turn)) * 0.5f;
                Vector2 centre = corner + size * 0.5f;
                Assert.GreaterOrEqual(centre.x - reach.x, -Tolerance, at);
                Assert.LessOrEqual(centre.x + reach.x, layout.Hand.width + Tolerance, at);
                Assert.GreaterOrEqual(centre.y - reach.y - layout.Lift, -Tolerance, at);
                Assert.LessOrEqual(centre.y + reach.y, layout.Hand.height + Tolerance, at);
                if (i > 0) Assert.GreaterOrEqual(corner.x - before, 14f, "each card keeps a strip to tap, " + at);
                before = corner.x;
            }
        }
    }
}
