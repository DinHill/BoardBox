using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>A fuse round the deck and the pile. It burns down while somebody decides, with a spark at its end.</summary>
    [UxmlElement]
    public sealed partial class FuseRope : VisualElement
    {
        private const int Points = 72;
        private const float FrameTime = 1f / 30f;
        private const float StartAngle = -90f;
        private const float Squareness = 0.42f;
        private static readonly Color Ash = new Color(0.12f, 0.07f, 0.15f, 0.55f);
        private static readonly Color Rope = new Color32(0xD9, 0xB2, 0x7C, 255);

        private float left = 1f;
        private bool isBurning;
        private bool isUrgent;
        private float waited;

        public FuseRope()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        /// <param name="amount">How much of the rope is left, from 1 to 0.</param>
        /// <param name="urgent">A bigger, faster spark: anyone can say No Way now.</param>
        public void Burn(float amount, bool urgent, float deltaTime)
        {
            waited += deltaTime;
            bool changed = isUrgent != urgent || !isBurning;
            left = amount;
            isUrgent = urgent;
            isBurning = true;
            if (waited < FrameTime && !changed) return;
            waited = 0f;
            MarkDirtyRepaint();
        }

        /// <summary>A whole rope without a spark.</summary>
        public void Rest()
        {
            if (!isBurning) return;
            isBurning = false;
            left = 1f;
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            Vector2 half = contentRect.size * 0.5f;
            if (half.x < 20f || half.y < 20f) return;
            Painter2D painter = context.painter2D;
            float line = Mathf.Max(5f, half.y * 0.05f);
            half -= Vector2.one * line * 1.5f;
            int end = Mathf.RoundToInt(Points * left);
            Trace(painter, half, end, Points, line * 0.7f, Ash);
            Trace(painter, half, 0, end, line * 1.5f, UiPalette.WoodDark);
            Trace(painter, half, 0, end, line, Rope);
            // The twist of the rope.
            painter.strokeColor = UiPalette.Wood;
            painter.lineWidth = Mathf.Max(1.2f, line * 0.22f);
            painter.BeginPath();
            for (int i = 1; i < end; i++)
            {
                Vector2 at = At(half, i);
                Vector2 outward = (at - contentRect.center).normalized * line * 0.45f;
                var along = new Vector2(-outward.y, outward.x);
                painter.MoveTo(at - outward - along * 0.7f);
                painter.LineTo(at + outward + along * 0.7f);
            }
            painter.Stroke();
            if (!isBurning || end <= 0) return;
            float beat = UiMotion.Reduced ? 0f : Mathf.Sin(Time.unscaledTime * (isUrgent ? 26f : 11f)) * 0.18f;
            float size = line * (isUrgent ? 3.4f : 2.2f) * (1f + beat);
            Vector2 tip = At(half, Points * left);
            Paint.Star(painter, tip, size, UiPalette.Seat(5), beat > 0f);
            Paint.Star(painter, tip, size * 0.68f, UiPalette.Gold, beat <= 0f);
            Paint.Disc(painter, tip, size * 0.24f, UiPalette.CreamLight);
        }

        private void Trace(Painter2D painter, Vector2 half, int from, int to, float width, Color colour)
        {
            if (to <= from) return;
            painter.strokeColor = colour;
            painter.lineWidth = width;
            painter.lineCap = LineCap.Round;
            painter.lineJoin = LineJoin.Round;
            painter.BeginPath();
            painter.MoveTo(At(half, from));
            for (int i = from + 1; i <= to; i++) painter.LineTo(At(half, i));
            painter.Stroke();
        }

        // Between an oval and a box, so the rope goes round the cards and not over their corners.
        private static float Rounded(float part) => Mathf.Sign(part) * Mathf.Pow(Mathf.Abs(part), Squareness);

        private Vector2 At(Vector2 half, float point)
        {
            float angle = (StartAngle + point * 360f / Points) * Mathf.Deg2Rad;
            return contentRect.center + new Vector2(Rounded(Mathf.Cos(angle)) * half.x, Rounded(Mathf.Sin(angle)) * half.y);
        }
    }
}
