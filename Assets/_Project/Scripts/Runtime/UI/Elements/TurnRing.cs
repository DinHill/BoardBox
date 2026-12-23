using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>
    /// The ring sewn into the cloth round the piles. Its arrows walk in the direction of play, and it takes the
    /// colour that has to be played.
    /// </summary>
    [UxmlElement]
    public sealed partial class TurnRing : VisualElement
    {
        private const int Stitches = 44;
        private const int Arrows = 8;
        private const float Speed = 0.035f;
        private const float TurnRate = 3f;
        private const float FrameTime = 1f / 30f;

        private Color colour = UiPalette.Gold;
        private float way = 1f;
        private float phase;
        private float waited;

        public TurnRing()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        /// <summary>1 for clockwise, -1 for the other way.</summary>
        public int Direction { get; set; } = 1;

        public Color Colour
        {
            set
            {
                if (colour == value) return;
                colour = value;
                MarkDirtyRepaint();
            }
        }

        /// <summary>Walks the arrows on. With Reduce motion they stand still and only turn round.</summary>
        public void Tick(float deltaTime)
        {
            if (UiMotion.Reduced)
            {
                if (Mathf.Approximately(way, Direction)) return;
                way = Direction;
                MarkDirtyRepaint();
                return;
            }
            way = Mathf.MoveTowards(way, Direction, deltaTime * TurnRate);
            phase = Mathf.Repeat(phase + deltaTime * Speed * way, 1f);
            waited += deltaTime;
            if (waited < FrameTime) return;
            waited = 0f;
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            Vector2 middle = contentRect.center;
            Vector2 half = contentRect.size * 0.5f;
            if (half.x < 20f || half.y < 20f) return;
            Painter2D painter = context.painter2D;
            float line = Mathf.Max(2.5f, half.y * 0.022f);
            half -= Vector2.one * line * 2f;

            Color thread = Color.Lerp(colour, UiPalette.Cream, 0.15f);
            thread.a = 0.5f;
            painter.strokeColor = thread;
            painter.lineWidth = line;
            painter.lineCap = LineCap.Round;
            painter.BeginPath();
            for (int i = 0; i < Stitches; i++)
            {
                painter.MoveTo(At(middle, half, i / (float)Stitches));
                painter.LineTo(At(middle, half, (i + 0.5f) / Stitches));
            }
            painter.Stroke();

            float size = half.y * 0.095f * way;
            if (Mathf.Abs(size) < 0.5f) return;
            for (int i = 0; i < Arrows; i++)
            {
                float turn = phase + i / (float)Arrows;
                Vector2 at = At(middle, half, turn);
                Vector2 forward = (At(middle, half, turn + 0.002f) - at).normalized * size;
                var side = new Vector2(-forward.y, forward.x);
                Paint.Shape(painter, colour, at + forward * 1.1f, at - forward * 0.8f + side, at - forward * 0.35f, at - forward * 0.8f - side);
            }
        }

        private static Vector2 At(Vector2 middle, Vector2 half, float turn)
        {
            float angle = turn * Mathf.PI * 2f;
            return middle + new Vector2(Mathf.Cos(angle) * half.x, Mathf.Sin(angle) * half.y);
        }
    }
}
