using System.Collections.Generic;
using BaseGame.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.Tests
{
    /// <summary>The interface fits every window: nothing on the table overlaps or leaves its space.</summary>
    public sealed class UiLayoutTests
    {
        private const float Tolerance = 0.5f;

        [TestCase("dialog")]
        [TestCase("prompt")]
        public void Dialog_CloseIsOnlyAvailableForSafeDismissal(string layer)
        {
            var shell = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/_Project/UI/Screens/Shell.uxml").Instantiate();
            var veil = shell.Q(layer);
            var dialog = new DialogView(veil);
            var header = veil.Q(className: "dialog__header");
            var close = header.Q<Button>(className: "dialog__close");
            dialog.Show("Leave?", "", "Leave", () => { }, "Stay", danger: true);
            Assert.AreEqual("Leave?", header.Q<Label>(className: "dialog__title").text);
            Assert.AreEqual(DisplayStyle.Flex, close.style.display.value);
            dialog.Show("Trade", "", "Accept", () => { }, "Decline", onSecondary: Assert.Fail, secondaryCommits: true);
            Assert.IsFalse(dialog.CanDismiss);
            Assert.AreEqual(DisplayStyle.None, close.style.display.value);
            dialog.Show("Pick a colour", "", null, null, null);
            Assert.IsFalse(dialog.CanDismiss);
            var list = new ScrollView();
            list.AddToClassList("room-list");
            dialog.Show("Browse rooms", "", "Create", () => { }, null, content: list, extraAction: new Button(), closeOnly: true);
            Assert.IsTrue(header.parent.ClassListContains("dialog--rooms"));
            Assert.IsTrue(dialog.CanDismiss);
            Assert.AreEqual(DisplayStyle.Flex, close.style.display.value);
            dialog.Show("Join", "", "Join", () => { }, "Cancel");
            Assert.IsFalse(header.parent.ClassListContains("dialog--rooms"));
            Assert.AreEqual(2, veil.Q(className: "dialog__buttons").childCount);
        }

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
        public void PopupFrames_KeepTheirShapeInsideSafeArea(
            [ValueSource(nameof(Windows))] Vector2 window, [ValueSource(nameof(InterfaceSizes))] float interfaceSize)
        {
            var fit = new ScreenFit(window, interfaceSize);
            Vector2 available = fit.Size - Vector2.one * (2f * fit.Margin);
            Vector2 guide = fit.GuideSize(available);
            Vector2 settings = fit.SettingsSize(available);
            float guideRatio = fit.IsUpright ? 2f / 3f : fit.IsCompact ? 1.92f : 1.5f;
            float settingsRatio = !fit.IsCompact ? 1f : fit.IsUpright ? 5f / 7f : 1.44f;
            Assert.AreEqual(guideRatio, guide.x / guide.y, 0.001f);
            Assert.AreEqual(settingsRatio, settings.x / settings.y, 0.001f);
            Assert.That(guide.x, Is.InRange(410f, Mathf.Min(1080f, available.x) + 0.01f));
            Assert.That(settings.x, Is.InRange(410f, Mathf.Min(720f, available.x) + 0.01f));
            Assert.LessOrEqual(guide.y, Mathf.Min(1080f, available.y) + 0.01f);
            Assert.LessOrEqual(settings.y, Mathf.Min(756f, available.y) + 0.01f);
        }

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
                for (int cards = 2; cards <= 30; cards++)
                {
                    Assert.Greater(layout.HandStrip(cards), 0f);
                    Assert.LessOrEqual(layout.HandStrip(cards), layout.HandStrip(cards - 1), "more cards, thinner strips");
                }
            }
        }

        [Test]
        public void Board_EveryWindow_NothingOverlapsOrLeaves(
            [ValueSource(nameof(Windows))] Vector2 window, [ValueSource(nameof(InterfaceSizes))] float interfaceSize, [Values(0f, ScreenFit.ChatWidth)] float chat)
        {
            var fit = new ScreenFit(window, interfaceSize);
            if (chat > 0f && fit.IsDrawer) return;
            float around = (fit.Margin + fit.ClothEdge) * 2f;
            var room = new Vector2(fit.Size.x - around - chat, fit.Size.y - around - fit.BarHeight);
            // One line under the portraits (Home Stretch), and two (Billion Street).
            foreach (float words in fit.IsCompact ? new[] { 28f, 48f } : new[] { 36f, 64f })
            {
                var layout = new BoardLayout();
                layout.Compute(room, fit.IsCompact, words);
                string at = window + " with " + words + " words";
                var parts = new List<(string name, Rect rect)> { ("board", layout.Board), ("left", layout.Left), ("right", layout.Right) };
                for (int i = 0; i < BoardLayout.Corners; i++) parts.Add(("plate " + i, layout.Plates[i]));
                CheckApart(parts, room, at);
                Assert.AreEqual(layout.Board.width, layout.Board.height, 0.01f);
                Assert.GreaterOrEqual(layout.Board.width, fit.IsCompact ? 330f : 360f, "board, " + at);
                Assert.GreaterOrEqual(layout.Left.width, layout.IsStacked ? 210f : 140f, "left, " + at);
                Assert.GreaterOrEqual(layout.Right.width, layout.IsStacked ? 170f : 140f, "right, " + at);
                // With two lines the dice are on the board, so the column only holds buttons.
                Assert.GreaterOrEqual(layout.Right.height, layout.IsStacked ? 92f : words > 40f ? 108f : 148f, "controls, " + at);
            }
        }

        [Test]
        public void Row_EveryWindowAndQueue_NothingOverlapsOrLeaves(
            [ValueSource(nameof(Windows))] Vector2 window, [ValueSource(nameof(InterfaceSizes))] float interfaceSize, [Values(0f, ScreenFit.ChatWidth)] float chat)
        {
            var fit = new ScreenFit(window, interfaceSize);
            if (chat > 0f && fit.IsDrawer) return;
            float around = (fit.Margin + fit.ClothEdge) * 2f;
            var room = new Vector2(fit.Size.x - around - chat, fit.Size.y - around - fit.BarHeight);
            var layout = new RowLayout();
            for (int waiting = 0; waiting <= RowLayout.MaxWaiting; waiting++)
            {
                layout.Compute(room, fit.IsCompact, fit.IsCompact ? 28f : 36f, waiting);
                string at = window + " with " + waiting + " waiting";
                var parts = new List<(string name, Rect rect)> { ("board", layout.Board), ("near", layout.Near), ("far", layout.Far), ("controls", layout.Controls) };
                if (waiting > 0) parts.Add(("title", layout.QueueTitle));
                for (int i = 0; i < waiting; i++) parts.Add(("waiting " + i, layout.Queue[i]));
                CheckApart(parts, room, at);
                Assert.GreaterOrEqual(layout.Board.width, fit.IsCompact ? 330f : 360f, "board, " + at);
                Assert.GreaterOrEqual(layout.Controls.width, 140f, "controls, " + at);
                Assert.GreaterOrEqual(layout.Controls.height, 96f, "controls, " + at);
                if (waiting > 0) Assert.GreaterOrEqual(layout.QueueAvatar, 32f, "queue, " + at);
            }
        }

        [Test]
        public void Village_EveryWindowAndPlayerCount_NothingOverlapsOrLeaves(
            [ValueSource(nameof(Windows))] Vector2 window, [ValueSource(nameof(InterfaceSizes))] float interfaceSize, [Values(0f, ScreenFit.ChatWidth)] float chat)
        {
            var fit = new ScreenFit(window, interfaceSize);
            if (chat > 0f && fit.IsDrawer) return;
            float around = (fit.Margin + fit.ClothEdge) * 2f;
            var room = new Vector2(fit.Size.x - around - chat, fit.Size.y - around - fit.BarHeight);
            var layout = new VillageLayout();
            for (int players = 5; players <= VillageLayout.MaxPlayers; players++)
            {
                layout.Compute(room, players, fit.IsCompact);
                string at = window + " with " + players + " players";
                var parts = new List<(string name, Rect rect)> { ("village", layout.Village) };
                for (int i = 0; i < players; i++) parts.Add(("player " + i, layout.Players[i]));
                CheckApart(parts, room, at);
                Assert.GreaterOrEqual(layout.Village.width, fit.IsCompact ? 330f : 360f, "village, " + at);
                Assert.GreaterOrEqual(layout.Village.height, fit.IsCompact ? 220f : 360f, "village, " + at);
                Assert.GreaterOrEqual(layout.Players[0].width, 64f, "player, " + at);
                Assert.GreaterOrEqual(layout.Avatar, 40f, "avatar, " + at);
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

            CheckApart(parts, room, at);
            Assert.GreaterOrEqual(layout.PileCard, 70f, "pile, " + at);
            Assert.GreaterOrEqual(layout.YourAvatar, 50f, "your portrait, " + at);
            Assert.GreaterOrEqual(layout.Turn.width, 160f, "turn, " + at);
            for (int i = 0; i < layout.OpponentCount; i++) Assert.GreaterOrEqual(layout.Opponents[i].width, 90f, "opponent, " + at);
        }

        private static void CheckApart(List<(string name, Rect rect)> parts, Vector2 room, string at)
        {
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
