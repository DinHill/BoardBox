using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>A wooden horse on a round foot: a Home Stretch piece in a seat colour.</summary>
    [UxmlElement]
    public sealed partial class HorseView : VisualElement
    {
        /// <summary>The piece is this much taller than wide.</summary>
        public const float Tall = 1.22f;

        private static readonly Color Shadow = new Color(0.08f, 0.03f, 0.1f, 0.3f);
        private int colour;
        private bool isLit;

        public HorseView() : this(0) { }

        public HorseView(int colour)
        {
            this.colour = colour;
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        /// <summary>The seat colour, 0 to 7.</summary>
        [UxmlAttribute]
        public int Colour
        {
            get => colour;
            set { if (colour == value) return; colour = value; MarkDirtyRepaint(); }
        }

        /// <summary>A gold foot: this horse can move now.</summary>
        public bool IsLit
        {
            get => isLit;
            set { if (isLit == value) return; isLit = value; MarkDirtyRepaint(); }
        }

        private void Draw(MeshGenerationContext context)
        {
            float size = Mathf.Min(contentRect.width, contentRect.height / Tall);
            if (size < 4f) return;
            Vector2 origin = new Vector2(contentRect.center.x - size * 0.5f, contentRect.yMax - size * Tall);
            Vector2 At(float x, float y) => origin + new Vector2(x, y) * size;

            Painter2D painter = context.painter2D;
            Color paint = UiPalette.Seat(colour);
            Color dark = Color.Lerp(paint, UiPalette.Ink, 0.38f);
            Color light = Color.Lerp(paint, Color.white, 0.32f);
            float line = Mathf.Max(1.2f, size * 0.055f);

            Oval(painter, At(0.5f, 1.08f), new Vector2(0.47f, 0.15f) * size, Shadow);
            if (isLit) Oval(painter, At(0.5f, 1.02f), new Vector2(0.5f, 0.2f) * size, UiPalette.Gold);
            Oval(painter, At(0.5f, 1.02f), new Vector2(0.4f, 0.15f) * size, UiPalette.Ink);
            Oval(painter, At(0.5f, 1.0f), new Vector2(0.36f, 0.115f) * size, dark);
            Oval(painter, At(0.5f, 0.965f), new Vector2(0.33f, 0.1f) * size, paint);

            // Neck and head, looking right.
            painter.lineJoin = LineJoin.Round;
            painter.fillColor = paint;
            painter.strokeColor = UiPalette.Ink;
            painter.lineWidth = line;
            painter.BeginPath();
            painter.MoveTo(At(0.25f, 0.97f));
            painter.BezierCurveTo(At(0.13f, 0.62f), At(0.16f, 0.27f), At(0.42f, 0.17f));
            painter.LineTo(At(0.44f, 0.03f));
            painter.LineTo(At(0.56f, 0.15f));
            painter.BezierCurveTo(At(0.68f, 0.2f), At(0.78f, 0.33f), At(0.9f, 0.45f));
            painter.BezierCurveTo(At(0.96f, 0.53f), At(0.9f, 0.63f), At(0.8f, 0.62f));
            painter.BezierCurveTo(At(0.7f, 0.62f), At(0.66f, 0.55f), At(0.58f, 0.57f));
            painter.BezierCurveTo(At(0.62f, 0.72f), At(0.78f, 0.78f), At(0.75f, 0.97f));
            painter.BezierCurveTo(At(0.62f, 1.03f), At(0.38f, 1.03f), At(0.25f, 0.97f));
            painter.ClosePath();
            painter.Fill();
            painter.Stroke();
            if (size < 14f) return;

            // The mane, a bridle, a light cheek, the eye and the nose.
            painter.fillColor = dark;
            painter.BeginPath();
            painter.MoveTo(At(0.27f, 0.93f));
            painter.BezierCurveTo(At(0.17f, 0.62f), At(0.2f, 0.32f), At(0.42f, 0.21f));
            painter.LineTo(At(0.45f, 0.3f));
            painter.LineTo(At(0.35f, 0.37f));
            painter.LineTo(At(0.4f, 0.45f));
            painter.LineTo(At(0.31f, 0.53f));
            painter.LineTo(At(0.37f, 0.62f));
            painter.LineTo(At(0.3f, 0.71f));
            painter.LineTo(At(0.37f, 0.8f));
            painter.ClosePath();
            painter.Fill();
            painter.strokeColor = UiPalette.Cream;
            painter.lineWidth = line * 0.8f;
            painter.BeginPath();
            painter.MoveTo(At(0.76f, 0.35f));
            painter.LineTo(At(0.69f, 0.56f));
            painter.Stroke();
            Paint.Disc(painter, At(0.5f, 0.45f), size * 0.055f, light);
            Paint.Disc(painter, At(0.61f, 0.33f), size * 0.055f, UiPalette.Ink);
            Paint.Disc(painter, At(0.625f, 0.312f), size * 0.02f, UiPalette.Cream);
            Paint.Disc(painter, At(0.85f, 0.51f), size * 0.022f, UiPalette.Ink);
        }

        private static void Oval(Painter2D painter, Vector2 at, Vector2 half, Color colour)
        {
            // Four curves that follow an ellipse closely.
            const float k = 0.5523f;
            painter.fillColor = colour;
            painter.BeginPath();
            painter.MoveTo(at + new Vector2(half.x, 0f));
            painter.BezierCurveTo(at + new Vector2(half.x, half.y * k), at + new Vector2(half.x * k, half.y), at + new Vector2(0f, half.y));
            painter.BezierCurveTo(at + new Vector2(-half.x * k, half.y), at + new Vector2(-half.x, half.y * k), at + new Vector2(-half.x, 0f));
            painter.BezierCurveTo(at + new Vector2(-half.x, -half.y * k), at + new Vector2(-half.x * k, -half.y), at + new Vector2(0f, -half.y));
            painter.BezierCurveTo(at + new Vector2(half.x * k, -half.y), at + new Vector2(half.x, -half.y * k), at + new Vector2(half.x, 0f));
            painter.ClosePath();
            painter.Fill();
        }
    }
}
