using BaseGame.Rules.BillionStreet;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>The little pictures of Billion Street, drawn in code so they stay sharp at every size.</summary>
    public static class StreetArt
    {
        private static readonly Color Leaf = new Color32(0x38, 0xB0, 0x5A, 255);
        private static readonly Color Trunk = new Color32(0x8D, 0x6E, 0x63, 255);
        private static readonly Color Sky = new Color32(0x3A, 0x24, 0x4F, 255);
        private static readonly Color Hills = new Color32(0x47, 0x2F, 0x5E, 255);
        private static readonly Color Building = new Color32(0x27, 0x17, 0x38, 255);
        private static readonly Color Roof = new Color32(0x8A, 0x3B, 0x4E, 255);
        private static readonly Color River = new Color32(0x2F, 0x3F, 0x74, 255);
        private static readonly Color Moon = new Color32(0xFF, 0xE3, 0xA3, 255);
        private static readonly Color Window = new Color(1f, 0.8f, 0.42f, 0.6f);
        private static readonly Vector2[] Stars =
        {
            new Vector2(0.08f, 0.1f), new Vector2(0.2f, 0.2f), new Vector2(0.13f, 0.34f), new Vector2(0.3f, 0.07f), new Vector2(0.46f, 0.05f), new Vector2(0.64f, 0.08f),
            new Vector2(0.92f, 0.32f), new Vector2(0.78f, 0.3f), new Vector2(0.05f, 0.5f), new Vector2(0.95f, 0.5f)
        };

        // Left side, width and height, in parts of the picture.
        private static readonly (float X, float Width, float Height)[] Towers =
        {
            (0.03f, 0.07f, 0.13f), (0.1f, 0.055f, 0.2f), (0.165f, 0.08f, 0.1f), (0.4f, 0.075f, 0.12f), (0.48f, 0.06f, 0.18f), (0.55f, 0.08f, 0.11f),
            (0.64f, 0.055f, 0.24f), (0.7f, 0.09f, 0.14f), (0.8f, 0.06f, 0.2f), (0.865f, 0.095f, 0.11f)
        };
        private static readonly Color Lantern = new Color32(0xE5, 0x48, 0x4D, 255);

        /// <summary>One to three houses side by side, or the landmark. Nothing for level 0.</summary>
        public static void Buildings(Painter2D painter, Rect box, int level)
        {
            if (level <= 0) return;
            if (level == BillionStreetState.Landmark)
            {
                Pagoda(painter, box);
                return;
            }
            bool isTall = box.height > box.width;
            float size = Mathf.Min(Mathf.Min(box.width, box.height), Mathf.Max(box.width, box.height) / BillionStreetGame.MaxHouses) * 0.9f;
            for (int i = 0; i < level; i++)
            {
                float along = (i - (level - 1) * 0.5f) * size * 1.08f;
                House(painter, box.center + (isTall ? new Vector2(0f, along) : new Vector2(along, 0f)), size);
            }
        }

        /// <summary>A city at night for the middle of the board: sky, moon, hills, a skyline with lit windows and a river.</summary>
        public static void City(Painter2D painter, Rect box, float radius)
        {
            Paint.RoundedBox(painter, box, radius, Sky);
            Vector2 At(float x, float y) => new Vector2(box.x + box.width * x, box.y + box.height * y);
            float unit = box.width;

            Vector2 moon = At(0.92f, 0.08f);
            Paint.Disc(painter, moon, unit * 0.055f, Moon);
            Paint.Disc(painter, moon + new Vector2(-unit * 0.022f, -unit * 0.012f), unit * 0.046f, Sky);
            foreach (Vector2 star in Stars) Paint.Disc(painter, At(star.x, star.y), Mathf.Max(1f, unit * 0.0045f), new Color(1f, 0.95f, 0.85f, 0.55f));

            const float ground = 0.9f;
            painter.fillColor = Hills;
            painter.BeginPath();
            painter.MoveTo(At(0f, ground));
            painter.LineTo(At(0f, 0.74f));
            painter.BezierCurveTo(At(0.12f, 0.6f), At(0.2f, 0.62f), At(0.3f, 0.75f));
            painter.BezierCurveTo(At(0.42f, 0.63f), At(0.52f, 0.66f), At(0.62f, 0.76f));
            painter.BezierCurveTo(At(0.74f, 0.58f), At(0.88f, 0.6f), At(1f, 0.72f));
            painter.LineTo(At(1f, ground));
            painter.ClosePath();
            painter.Fill();

            for (int i = 0; i < Towers.Length; i++)
            {
                (float x, float width, float height) = Towers[i];
                Vector2 top = At(x, ground - height);
                var tower = new Rect(top.x, top.y, unit * width, box.height * height);
                Paint.Box(painter, tower, Building);
                int across = Mathf.Max(2, Mathf.RoundToInt(width / 0.024f));
                int rows = Mathf.FloorToInt(height / 0.036f);
                for (int row = 0; row < rows; row++)
                {
                    for (int column = 0; column < across; column++)
                    {
                        // Some people are asleep.
                        if ((row * 5 + column * 3 + i * 7) % 4 == 0) continue;
                        float size = unit * 0.009f;
                        var at = new Vector2(tower.x + tower.width * (column + 0.5f) / across, tower.y + box.height * 0.036f * (row + 0.6f));
                        Paint.Box(painter, new Rect(at.x - size * 0.5f, at.y - size * 0.5f, size, size * 1.3f), Window);
                    }
                }
            }
            // A tall spire and a pagoda stand out.
            Paint.Shape(painter, Building, At(0.655f, ground - 0.24f), At(0.6675f, ground - 0.33f), At(0.68f, ground - 0.24f));
            for (int floor = 0; floor < 4; floor++)
            {
                float half = 0.055f - floor * 0.009f;
                float y = ground - 0.045f * floor;
                Paint.Shape(painter, Building, At(0.32f - half * 0.6f, y), At(0.32f - half * 0.6f, y - 0.045f), At(0.32f + half * 0.6f, y - 0.045f), At(0.32f + half * 0.6f, y));
                Paint.Shape(painter, Roof, At(0.32f - half, y - 0.03f), At(0.32f - half * 0.5f, y - 0.05f), At(0.32f + half * 0.5f, y - 0.05f), At(0.32f + half, y - 0.03f));
            }

            // The river, with the lights on it.
            var water = new Rect(box.x, At(0f, ground).y, box.width, box.height * (1f - ground));
            Paint.RoundedBox(painter, water, radius, River);
            Paint.Box(painter, new Rect(water.x, water.y, water.width, water.height * 0.45f), River);
            for (int i = 0; i < 9; i++)
            {
                Vector2 at = At(0.08f + i * 0.103f, ground + 0.025f + 0.022f * (i % 3));
                Paint.RoundedBox(painter, new Rect(at.x, at.y, unit * (0.03f + 0.012f * (i % 2)), Mathf.Max(1f, unit * 0.006f)), unit * 0.003f, new Color(1f, 0.85f, 0.5f, 0.35f));
            }
        }

        private static void House(Painter2D painter, Vector2 centre, float size)
        {
            float half = size * 0.5f;
            Paint.Box(painter, new Rect(centre.x - half * 0.72f, centre.y - half * 0.1f, half * 1.44f, half * 1f), UiPalette.Cream);
            Paint.Box(painter, new Rect(centre.x - half * 0.2f, centre.y + half * 0.35f, half * 0.4f, half * 0.55f), Trunk);
            Paint.Shape(painter, UiPalette.Ink, centre + new Vector2(-half, 0f), centre + new Vector2(0f, -half * 0.95f), centre + new Vector2(half, 0f));
        }

        private static void Pagoda(Painter2D painter, Rect box)
        {
            float size = Mathf.Min(box.width, box.height) * 0.5f;
            Vector2 centre = box.center;
            Paint.Disc(painter, centre, size, UiPalette.Ink);
            for (int floor = 0; floor < 3; floor++)
            {
                float width = size * (0.72f - floor * 0.17f);
                float y = centre.y + size * (0.58f - floor * 0.4f);
                Paint.Box(painter, new Rect(centre.x - width * 0.6f, y - size * 0.22f, width * 1.2f, size * 0.22f), UiPalette.Cream);
                Paint.Shape(painter, UiPalette.Gold, new Vector2(centre.x - width, y - size * 0.2f), new Vector2(centre.x - width * 0.45f, y - size * 0.44f),
                    new Vector2(centre.x + width * 0.45f, y - size * 0.44f), new Vector2(centre.x + width, y - size * 0.2f));
            }
        }

        public static void FestivalLantern(Painter2D painter, Vector2 centre, float size)
        {
            float half = size * 0.5f;
            Paint.Box(painter, new Rect(centre.x - half * 0.06f, centre.y - half, half * 0.12f, size), UiPalette.Ink);
            Paint.RoundedBox(painter, new Rect(centre.x - half * 0.7f, centre.y - half * 0.6f, half * 1.4f, half * 1.2f), half * 0.5f, Lantern);
            Paint.Box(painter, new Rect(centre.x - half * 0.4f, centre.y - half * 0.72f, half * 0.8f, half * 0.2f), UiPalette.Gold);
            Paint.Box(painter, new Rect(centre.x - half * 0.4f, centre.y + half * 0.52f, half * 0.8f, half * 0.2f), UiPalette.Gold);
        }

        public static void Palm(Painter2D painter, Vector2 centre, float size)
        {
            float half = size * 0.5f;
            Paint.RoundedBox(painter, new Rect(centre.x - half, centre.y + half * 0.6f, size, half * 0.4f), half * 0.2f, UiPalette.Gold);
            Paint.Shape(painter, Trunk, centre + new Vector2(-half * 0.12f, half * 0.7f), centre + new Vector2(half * 0.02f, -half * 0.35f),
                centre + new Vector2(half * 0.16f, -half * 0.35f), centre + new Vector2(half * 0.14f, half * 0.7f));
            Vector2 top = centre + new Vector2(half * 0.09f, -half * 0.35f);
            foreach (float angle in new[] { -165f, -125f, -55f, -15f, 20f, 160f })
            {
                var forward = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad)) * half * 0.85f;
                var side = new Vector2(-forward.y, forward.x) * 0.2f;
                Paint.Shape(painter, Leaf, top, top + forward * 0.5f + side, top + forward, top + forward * 0.5f - side);
            }
        }

        public static void Umbrella(Painter2D painter, Vector2 centre, float size)
        {
            float half = size * 0.5f;
            Paint.Box(painter, new Rect(centre.x - half * 0.07f, centre.y - half * 0.3f, half * 0.14f, half * 1.2f), UiPalette.Cream);
            painter.fillColor = UiPalette.Cream;
            painter.BeginPath();
            painter.Arc(centre, half * 0.85f, 180f, 360f);
            painter.ClosePath();
            painter.Fill();
        }
    }

    /// <summary>The buildings of one level, for the rent table.</summary>
    public sealed class BuildingsView : VisualElement
    {
        public BuildingsView(int level)
        {
            AddToClassList("rent__picture");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += context => StreetArt.Buildings(context.painter2D, contentRect, level);
        }
    }
}
