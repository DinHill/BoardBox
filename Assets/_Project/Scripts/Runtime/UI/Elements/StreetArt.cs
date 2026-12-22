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

        private static void House(Painter2D painter, Vector2 centre, float size)
        {
            float half = size * 0.5f;
            Paint.Box(painter, new Rect(centre.x - half * 0.72f, centre.y - half * 0.1f, half * 1.44f, half * 1f), UiPalette.Cream);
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
