using BaseGame.Rules.LastCard;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>
    /// Draws Last Card's own card design. Each colour has its mark (circle, square, triangle, star) woven into the
    /// paper, every action has a picture, and the backs carry the box. All sizes follow the card's height.
    /// </summary>
    public static class CardArt
    {
        private const float Shape = 5f / 7f;

        // Below this height only the colours and the middle are drawn: the rest would be noise.
        private const float DetailHeight = 60f;
        private static readonly Color Plum = new Color32(0x5A, 0x35, 0x66, 255);
        private static readonly Color PlumLight = new Color32(0x6D, 0x45, 0x7A, 255);
        private static readonly Color Dark = new Color32(0x14, 0x08, 0x1A, 255);

        /// <summary>The paper under both sides, with its shadow and, for a card you can play, a gold edge.</summary>
        public static void Paper(Painter2D painter, float height, bool isPlayable)
        {
            var card = new Rect(0f, 0f, height * Shape, height);
            float corner = Corner(height);
            Paint.RoundedBox(painter, Move(card, height * 0.012f, height * 0.03f), corner, Faded(Dark, 0.3f));
            if (isPlayable) Paint.RoundedBox(painter, Grow(card, height * 0.022f), corner * 1.2f, UiPalette.Gold);
            Paint.RoundedBox(painter, card, corner, UiPalette.CreamEdge);
            Paint.RoundedBox(painter, new Rect(0f, 0f, card.width, height * 0.99f), corner, UiPalette.Cream);
        }

        public static void Face(Painter2D painter, PlayingCard card, float height)
        {
            Rect face = FaceOf(height);
            Color colour = UiPalette.Card(card.Colour);
            Color cream = UiPalette.Cream;
            Paint.RoundedBox(painter, face, Corner(height) * 0.75f, colour);
            bool isDetailed = height >= DetailHeight;
            if (card.IsWild) Rays(painter, Grow(face, -height * 0.02f));
            else if (isDetailed) Pattern(painter, card.Colour, face, height, Color.Lerp(colour, Color.white, 0.17f));
            if (isDetailed) Paint.RoundedLine(painter, Grow(face, -height * 0.02f), Corner(height) * 0.55f, Mathf.Max(1f, height * 0.007f), Faded(cream, 0.6f));

            var plate = new Rect(0f, 0f, height * 0.45f, height * 0.45f) { center = face.center };
            float round = height * 0.095f;
            Paint.RoundedBox(painter, Move(plate, height * 0.014f, height * 0.018f), round, Color.Lerp(colour, Dark, 0.42f));
            Paint.RoundedBox(painter, plate, round, cream);
            if (isDetailed) Paint.RoundedLine(painter, Grow(plate, -height * 0.018f), round * 0.78f, Mathf.Max(1f, height * 0.006f), Faded(card.IsWild ? UiPalette.Gold : colour, 0.7f));
            Picture(painter, card, plate.center, height * 0.158f, colour);

            if (!isDetailed) return;
            Vector2 spot = MarkSpot(height);
            Color ink = OnColour(card.Colour);
            // Under a fan of cards only the corner shows, so it has to say what the card is.
            var sign = new Vector2(spot.x, height * 0.117f);
            var far = new Vector2(height * Shape, height);
            if (card.Kind == CardKind.Skip)
            {
                Stop(painter, sign, height * 0.036f, height * 0.016f, ink);
                Stop(painter, far - sign, height * 0.036f, height * 0.016f, ink);
            }
            else if (card.Kind == CardKind.Reverse)
            {
                Turn(painter, sign, height * 0.04f, height * 0.015f, 0f, ink);
                Turn(painter, far - sign, height * 0.04f, height * 0.015f, 0f, ink);
            }
            else if (card.Kind == CardKind.Wild)
            {
                Petals(painter, sign, height * 0.052f, UiPalette.Cream);
                Petals(painter, far - sign, height * 0.052f, UiPalette.Cream);
            }
            if (card.IsWild) return;
            Mark(painter, card.Colour, spot, height * 0.031f, ink);
            Mark(painter, card.Colour, new Vector2(height * Shape - spot.x, height - spot.y), height * 0.031f, ink, true);
        }

        public static void Back(Painter2D painter, float height)
        {
            Rect face = FaceOf(height);
            Paint.RoundedBox(painter, face, Corner(height) * 0.75f, Plum);
            if (height >= DetailHeight)
            {
                // A woven net of diamonds, all in one shape.
                painter.fillColor = PlumLight;
                painter.BeginPath();
                float step = face.width / 5f;
                float size = step * 0.3f;
                for (int row = 0; row * step * 0.5f < face.height - step * 0.5f; row++)
                {
                    int across = row % 2 == 0 ? 5 : 4;
                    for (int i = 0; i < across; i++)
                    {
                        Vector2 at = face.min + new Vector2((i + (row % 2 == 0 ? 0.5f : 1f)) * step, (row + 1f) * step * 0.5f);
                        painter.MoveTo(at + new Vector2(0f, -size));
                        painter.LineTo(at + new Vector2(size, 0f));
                        painter.LineTo(at + new Vector2(0f, size));
                        painter.LineTo(at + new Vector2(-size, 0f));
                        painter.ClosePath();
                    }
                }
                painter.Fill();
                Paint.RoundedLine(painter, Grow(face, -height * 0.026f), Corner(height) * 0.5f, Mathf.Max(1f, height * 0.01f), UiPalette.Gold);
            }
            Paint.Disc(painter, face.center, height * 0.185f, UiPalette.Gold);
            Paint.Disc(painter, face.center, height * 0.168f, Plum);
            if (height < DetailHeight) return;
            // The four marks round the box: one for each colour of the deck.
            float inset = height * 0.095f;
            for (int i = 0; i < 4; i++)
            {
                var at = new Vector2(i % 2 == 0 ? face.xMin + inset : face.xMax - inset, i < 2 ? face.yMin + inset : face.yMax - inset);
                Paint.Disc(painter, at, height * 0.043f, Plum);
                Mark(painter, (CardColour)i, at, height * 0.026f, UiPalette.Seat(i));
            }
        }

        /// <summary>The middle of the small mark under the corner number.</summary>
        public static Vector2 MarkSpot(float height) => new Vector2(height * 0.122f, height * 0.212f);

        /// <summary>The colour of small signs on a card's face.</summary>
        public static Color OnColour(CardColour colour) => colour is CardColour.Green or CardColour.Yellow ? UiPalette.Ink : UiPalette.Cream;

        internal static float Corner(float height) => height * Shape * 0.12f;

        internal static Rect FaceOf(float height)
        {
            float edge = Mathf.Max(2f, height * 0.035f);
            return new Rect(edge, edge, height * Shape - edge * 2f, height - edge * 2f);
        }

        // The card's own mark, again and again in a lighter shade.
        private static void Pattern(Painter2D painter, CardColour colour, Rect face, float height, Color shade)
        {
            float step = face.width / 4f;
            for (int row = 0; row < 6; row++)
            {
                int across = row % 2 == 0 ? 4 : 3;
                for (int i = 0; i < across; i++)
                {
                    Vector2 at = face.min + new Vector2((i + (row % 2 == 0 ? 0.5f : 1f)) * step, (row + 0.5f) * face.height / 6f);
                    // The plate and the corner numbers cover these.
                    if (Mathf.Abs(at.x - face.center.x) < height * 0.2f && Mathf.Abs(at.y - face.center.y) < height * 0.2f) continue;
                    if ((row == 0 && i == 0) || (row == 5 && i == 2)) continue;
                    Mark(painter, colour, at, height * 0.034f, shade);
                }
            }
        }

        private static void Mark(Painter2D painter, CardColour colour, Vector2 at, float size, Color shade, bool isTurned = false)
        {
            float way = isTurned ? -1f : 1f;
            switch (colour)
            {
                case CardColour.Red: Paint.Disc(painter, at, size, shade); break;
                case CardColour.Blue: Paint.RoundedBox(painter, new Rect(at.x - size * 0.9f, at.y - size * 0.9f, size * 1.8f, size * 1.8f), size * 0.25f, shade); break;
                case CardColour.Green:
                    Paint.Shape(painter, shade, at + new Vector2(0f, -size * 1.1f * way), at + new Vector2(size * 1.15f, size * 0.85f * way), at + new Vector2(-size * 1.15f, size * 0.85f * way));
                    break;
                default: Paint.Star(painter, at, size * 1.25f, shade, isTurned); break;
            }
        }

        // Twelve soft rays in the four colours, cut off at the edge of the face.
        private static void Rays(Painter2D painter, Rect box)
        {
            const int Count = 12;
            for (int i = 0; i < Count; i++)
            {
                Color shade = Color.Lerp(UiPalette.Ink, UiPalette.Seat(i % 4), 0.62f);
                float from = (i * 360f / Count - 90f) * Mathf.Deg2Rad;
                float to = ((i + 0.62f) * 360f / Count - 90f) * Mathf.Deg2Rad;
                Vector2 a = EdgeAt(box, from), b = EdgeAt(box, to);
                painter.fillColor = shade;
                painter.BeginPath();
                painter.MoveTo(box.center);
                painter.LineTo(a);
                // A ray that spans a corner needs the corner itself.
                bool isRoundCorner = !Mathf.Approximately(a.x, b.x) && !Mathf.Approximately(a.y, b.y);
                if (isRoundCorner)
                {
                    float x = Mathf.Approximately(a.x, box.xMin) || Mathf.Approximately(b.x, box.xMin) ? box.xMin : box.xMax;
                    float y = Mathf.Approximately(a.y, box.yMin) || Mathf.Approximately(b.y, box.yMin) ? box.yMin : box.yMax;
                    painter.LineTo(new Vector2(x, y));
                }
                painter.LineTo(b);
                painter.ClosePath();
                painter.Fill();
            }
        }

        private static Vector2 EdgeAt(Rect box, float angle)
        {
            var way = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float x = Mathf.Abs(way.x) < 0.0001f ? float.MaxValue : box.width * 0.5f / Mathf.Abs(way.x);
            float y = Mathf.Abs(way.y) < 0.0001f ? float.MaxValue : box.height * 0.5f / Mathf.Abs(way.y);
            Vector2 at = box.center + way * Mathf.Min(x, y);
            return x < y ? new Vector2(way.x < 0f ? box.xMin : box.xMax, at.y) : new Vector2(at.x, way.y < 0f ? box.yMin : box.yMax);
        }

        private static void Picture(Painter2D painter, PlayingCard card, Vector2 at, float size, Color colour)
        {
            Color ink = UiPalette.Ink;
            switch (card.Kind)
            {
                case CardKind.Skip:
                    Stop(painter, at, size, size * 0.52f, ink);
                    Stop(painter, at, size, size * 0.27f, colour);
                    break;
                case CardKind.Reverse:
                    Turn(painter, at, size, size * 0.5f, 0.17f, ink);
                    Turn(painter, at, size, size * 0.26f, 0f, colour);
                    break;
                case CardKind.DrawTwo:
                    SmallCard(painter, at + new Vector2(-size * 0.3f, -size * 0.05f), size * 1.75f, -14f, Color.Lerp(colour, Dark, 0.25f), ink);
                    SmallCard(painter, at + new Vector2(size * 0.3f, size * 0.05f), size * 1.75f, 10f, colour, ink);
                    break;
                case CardKind.Wild:
                    Petals(painter, at, size * 1.22f, ink);
                    break;
                case CardKind.WildDrawFour:
                    for (int i = 0; i < 4; i++)
                    {
                        float along = i - 1.5f;
                        SmallCard(painter, at + new Vector2(along * size * 0.36f, Mathf.Abs(along) * size * 0.1f), size * 1.6f, along * 13f, UiPalette.Seat(i), ink);
                    }
                    break;
            }
        }

        private static void Stop(Painter2D painter, Vector2 at, float size, float width, Color colour)
        {
            Paint.Ring(painter, at, size, width, colour);
            Vector2 half = new Vector2(0.7071f, 0.7071f) * size;
            Line(painter, at - half, at + half, width, colour);
        }

        // Two arrows that chase each other.
        private static void Turn(Painter2D painter, Vector2 at, float size, float width, float extra, Color colour)
        {
            for (int i = 0; i < 2; i++)
            {
                float start = i * 180f + 200f;
                painter.strokeColor = colour;
                painter.lineWidth = width;
                painter.lineCap = LineCap.Round;
                painter.BeginPath();
                painter.Arc(at, size * 0.92f, start, start + 105f);
                painter.Stroke();
                float end = (start + 118f) * Mathf.Deg2Rad;
                var outward = new Vector2(Mathf.Cos(end), Mathf.Sin(end));
                var forward = new Vector2(-outward.y, outward.x);
                Vector2 tip = at + outward * size * 0.92f;
                float head = size * (0.5f + extra);
                Paint.Shape(painter, colour, tip + forward * (head * 0.95f), tip + outward * head - forward * (head * 0.45f), tip - outward * head - forward * (head * 0.45f));
            }
        }

        private static void Petals(Painter2D painter, Vector2 at, float radius, Color ink)
        {
            Paint.Disc(painter, at, radius * 1.02f, ink);
            for (int i = 0; i < 4; i++)
            {
                painter.fillColor = UiPalette.Seat(i);
                painter.BeginPath();
                painter.MoveTo(at);
                painter.Arc(at, radius * 0.9f, i * 90f + 4f, i * 90f + 86f);
                painter.ClosePath();
                painter.Fill();
            }
            Paint.Star(painter, at, radius * 0.5f, ink);
            Paint.Star(painter, at, radius * 0.34f, UiPalette.Cream);
        }

        private static void SmallCard(Painter2D painter, Vector2 at, float height, float lean, Color colour, Color ink)
        {
            Slab(painter, at, new Vector2(height * 0.7f, height), lean, ink);
            Slab(painter, at, new Vector2(height * 0.7f, height) * 0.89f, lean, UiPalette.Cream);
            Slab(painter, at, new Vector2(height * 0.7f, height) * 0.74f, lean, colour);
        }

        private static void Slab(Painter2D painter, Vector2 at, Vector2 size, float lean, Color colour)
        {
            float angle = lean * Mathf.Deg2Rad;
            var x = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * size.x * 0.5f;
            var y = new Vector2(-Mathf.Sin(angle), Mathf.Cos(angle)) * size.y * 0.5f;
            float round = size.x * 0.16f;
            painter.fillColor = colour;
            painter.BeginPath();
            painter.MoveTo(at - y);
            painter.ArcTo(at + x - y, at + x + y, round);
            painter.ArcTo(at + x + y, at - x + y, round);
            painter.ArcTo(at - x + y, at - x - y, round);
            painter.ArcTo(at - x - y, at + x - y, round);
            painter.ClosePath();
            painter.Fill();
        }

        private static void Line(Painter2D painter, Vector2 from, Vector2 to, float width, Color colour)
        {
            painter.strokeColor = colour;
            painter.lineWidth = width;
            painter.lineCap = LineCap.Butt;
            painter.BeginPath();
            painter.MoveTo(from);
            painter.LineTo(to);
            painter.Stroke();
        }

        internal static Rect Move(Rect rect, float x, float y) => new Rect(rect.x + x, rect.y + y, rect.width, rect.height);
        internal static Rect Grow(Rect rect, float by) => new Rect(rect.x - by, rect.y - by, rect.width + by * 2f, rect.height + by * 2f);
        internal static Color Faded(Color colour, float alpha) => new Color(colour.r, colour.g, colour.b, alpha);
    }
}
