using BaseGame.Rules.FullMoon;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>The village of Full Moon: a row of houses under a sky that follows the time of the day.</summary>
    [UxmlElement]
    public sealed partial class VillageSky : VisualElement
    {
        private const float ChangeSeconds = 1.1f;
        private const int Stars = 34;

        // How far down the moon and the sun stand. On the table they stay under the text.
        private const float TableHigh = 0.43f;
        private const float CoverHigh = 0.24f;
        private static readonly Color Night = new Color32(0x1A, 0x17, 0x3B, 255);
        private static readonly Color Dawn = new Color32(0x8A, 0x43, 0x5F, 255);
        private static readonly Color Day = new Color32(0x24, 0x62, 0x94, 255);
        private static readonly Color Dusk = new Color32(0x84, 0x45, 0x2C, 255);
        private static readonly Color MoonColour = new Color32(0xFF, 0xF1, 0xC9, 255);
        private static readonly Color SunColour = new Color32(0xFF, 0xC8, 0x4A, 255);

        // Place, width and height of each house, in parts of the picture's width and of the houses' height.
        private static readonly Vector3[] Houses =
        {
            new Vector3(0.02f, 0.13f, 0.62f), new Vector3(0.17f, 0.11f, 0.8f), new Vector3(0.31f, 0.14f, 0.52f),
            new Vector3(0.55f, 0.13f, 0.56f), new Vector3(0.71f, 0.11f, 0.84f), new Vector3(0.84f, 0.14f, 0.64f)
        };

        private Color from = Night;
        private Color to = Night;
        private float fromDark = 1f;
        private float toDark = 1f;
        private float changed = 1f;

        public VillageSky()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        /// <summary>Changes the sky to that part of the day.</summary>
        public void Show(MoonPhase phase, bool atOnce = false)
        {
            Color wanted = phase switch
            {
                MoonPhase.Morning => Dawn,
                MoonPhase.Talk => Day,
                MoonPhase.Vote or MoonPhase.Verdict => Dusk,
                _ => Night
            };
            if (wanted == to && !atOnce) return;
            from = Color.Lerp(from, to, changed);
            fromDark = Mathf.Lerp(fromDark, toDark, changed);
            to = wanted;
            toDark = wanted == Night ? 1f : 0f;
            changed = atOnce || UiMotion.Reduced ? 1f : 0f;
            MarkDirtyRepaint();
        }

        public void Tick(float deltaTime)
        {
            if (changed >= 1f) return;
            changed = Mathf.Min(1f, changed + deltaTime / ChangeSeconds);
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            Rect box = contentRect;
            if (box.width < 10f || box.height < 10f) return;
            Picture(context.painter2D, box, Color.Lerp(from, to, changed), Mathf.Lerp(fromDark, toDark, changed), 22f, TableHigh);
        }

        /// <summary>The village by night, for the game's picture on Home.</summary>
        public static void AtNight(Painter2D painter, Rect box) => Picture(painter, box, Night, 1f, 0f, CoverHigh);

        private static void Picture(Painter2D painter, Rect box, Color sky, float dark, float corner, float high)
        {
            if (corner > 0f) Paint.RoundedBox(painter, box, corner, sky);
            else Paint.Box(painter, box, sky);
            float unit = Mathf.Min(box.width * 0.5f, box.height);
            float ground = box.yMax - box.height * 0.09f;
            for (int i = 0; i < Stars && dark > 0f; i++)
            {
                var at = new Vector2(box.x + box.width * (0.03f + 0.94f * (i * 0.7549f % 1f)), box.y + box.height * (0.05f + 0.55f * (i * 0.5698f % 1f)));
                Paint.Disc(painter, at, unit * (0.004f + 0.003f * (i % 3)), new Color(1f, 0.96f, 0.85f, dark * (0.4f + 0.2f * (i % 3))));
            }

            // The moon goes down on one side while the sun comes up on the other.
            float radius = unit * 0.13f;
            var moon = new Vector2(box.x + box.width * 0.86f, box.y + box.height * Mathf.Lerp(1.1f, high, dark));
            if (dark > 0f && moon.y + radius < ground)
            {
                Paint.Disc(painter, moon, radius * 1.35f, new Color(MoonColour.r, MoonColour.g, MoonColour.b, 0.13f * dark));
                Paint.Disc(painter, moon, radius, MoonColour);
                var crater = new Color32(0xE6, 0xD3, 0xA2, 255);
                Paint.Disc(painter, moon + new Vector2(-0.35f, -0.2f) * radius, radius * 0.22f, crater);
                Paint.Disc(painter, moon + new Vector2(0.3f, 0.32f) * radius, radius * 0.27f, crater);
                Paint.Disc(painter, moon + new Vector2(0.34f, -0.42f) * radius, radius * 0.13f, crater);
            }
            var sun = new Vector2(box.x + box.width * 0.14f, box.y + box.height * Mathf.Lerp(high, 1.1f, dark));
            if (dark < 1f && sun.y + radius < ground)
            {
                Paint.Disc(painter, sun, radius * 1.4f, new Color(SunColour.r, SunColour.g, SunColour.b, 0.2f * (1f - dark)));
                Paint.Disc(painter, sun, radius * 0.85f, SunColour);
            }

            Color wall = Color.Lerp(sky, UiPalette.Ink, 0.45f);
            Color window = Color.Lerp(Color.Lerp(wall, Color.white, 0.12f), UiPalette.Gold, dark);
            float tall = box.height * 0.2f;
            foreach (Vector3 house in Houses)
            {
                float width = box.width * house.y;
                float height = tall * house.z;
                var body = new Rect(box.x + box.width * house.x, ground - height, width, height + 2f);
                float roof = Mathf.Min(width * 0.42f, tall * 0.7f);
                Paint.Box(painter, body, wall);
                Paint.Shape(painter, Color.Lerp(wall, UiPalette.Ink, 0.35f), new Vector2(body.x - width * 0.08f, body.y), new Vector2(body.center.x, body.y - roof), new Vector2(body.xMax + width * 0.08f, body.y));
                float pane = Mathf.Min(width * 0.17f, height * 0.34f);
                Paint.Box(painter, new Rect(body.x + width * 0.2f, body.y + height * 0.26f, pane, pane), window);
                Paint.Box(painter, new Rect(body.xMax - width * 0.2f - pane, body.y + height * 0.26f, pane, pane), window);
            }
            var earth = new Rect(box.x, ground, box.width, box.yMax - ground);
            Color soil = Color.Lerp(sky, UiPalette.Ink, 0.62f);
            if (corner > 0f)
            {
                Paint.RoundedBox(painter, new Rect(earth.x, earth.yMax - corner * 2f, earth.width, corner * 2f), corner, soil);
                if (earth.height > corner) Paint.Box(painter, new Rect(earth.x, earth.y, earth.width, earth.height - corner), soil);
            }
            else Paint.Box(painter, earth, soil);
        }
    }
}
