using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>Paper falling once behind the results. With Reduce motion on, there is none.</summary>
    [UxmlElement]
    public sealed partial class ConfettiView : VisualElement
    {
        private const int Pieces = 90;
        private const float Seconds = 2.8f;
        private const int Colours = 4;
        private const int FrameMs = 16;
        private const float Length = 24f;
        private const float Thickness = 14f;

        private readonly IVisualElementScheduledItem fall;
        private float startedAt;

        public ConfettiView()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            fall = schedule.Execute(Fall).Every(FrameMs);
            fall.Pause();
        }

        /// <summary>Starts the paper falling.</summary>
        public void Play()
        {
            startedAt = Time.unscaledTime;
            if (UiMotion.Reduced) fall.Pause();
            else fall.Resume();
            MarkDirtyRepaint();
        }

        public void Stop() => fall.Pause();

        private void Fall()
        {
            if (UiMotion.Reduced || Time.unscaledTime - startedAt > Seconds) fall.Pause();
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            Rect rect = contentRect;
            if (UiMotion.Reduced || rect.width < 1f || rect.height < 1f) return;
            float time = Time.unscaledTime - startedAt;
            if (time > Seconds) return;

            Painter2D painter = context.painter2D;
            painter.lineWidth = Thickness;
            for (int colour = 0; colour < Colours; colour++)
            {
                painter.strokeColor = UiPalette.Seat(colour);
                painter.BeginPath();
                for (int i = colour; i < Pieces; i += Colours)
                {
                    float x = Scatter(i, 12.9898f) * rect.width + Mathf.Sin(time * 1.4f + i) * 18f;
                    // All of it starts over the top edge and is gone after the last second.
                    float y = rect.height * (time * (0.6f + 0.35f * Scatter(i, 39.425f)) - 0.55f * Scatter(i, 78.233f)) - Length;
                    float angle = Scatter(i, 93.989f) * Mathf.PI + time * (Scatter(i, 27.17f) - 0.5f) * 3f;
                    var half = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (Length * 0.5f);
                    painter.MoveTo(new Vector2(x, y) - half);
                    painter.LineTo(new Vector2(x, y) + half);
                }
                painter.Stroke();
            }
        }

        // The same scattered number from 0 to 1 for the same piece every time.
        private static float Scatter(int piece, float seed) => Mathf.Repeat(Mathf.Sin((piece + 1) * seed) * 43758.55f, 1f);
    }
}
