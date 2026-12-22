using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>
    /// A dashed line round its own edge, for the tablecloth's stitching and empty seats, because USS has no
    /// dashed borders. The colour is the USS color and the corners are the USS border-radius.
    /// </summary>
    [UxmlElement]
    public sealed partial class DashedLine : VisualElement
    {
        private const float Dash = 18f;
        private const float Gap = 14f;
        private const int CornerSteps = 12;

        private readonly List<Vector2> path = new List<Vector2>();

        public DashedLine()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        /// <summary>Line thickness, in panel pixels.</summary>
        [UxmlAttribute] public float Thickness { get; set; } = 4f;

        private void Draw(MeshGenerationContext context)
        {
            Rect rect = contentRect;
            if (rect.width < Dash || rect.height < Dash) return;
            float length = BuildPath(rect, Mathf.Min(resolvedStyle.borderTopLeftRadius, Mathf.Min(rect.width, rect.height) * 0.5f));

            // Whole dashes only, so the line closes without a seam.
            int dashes = Mathf.Max(1, Mathf.RoundToInt(length / (Dash + Gap)));
            float step = length / dashes;
            float dash = step * Dash / (Dash + Gap);

            Painter2D painter = context.painter2D;
            painter.strokeColor = resolvedStyle.color;
            painter.lineWidth = Thickness;
            painter.BeginPath();
            float walked = 0f;
            for (int i = 1; i < path.Count; i++)
            {
                Vector2 from = path[i - 1];
                Vector2 to = path[i];
                float piece = Vector2.Distance(from, to);
                if (piece <= 0.001f) continue;
                for (int n = Mathf.FloorToInt(walked / step); n * step < walked + piece; n++)
                {
                    float start = Mathf.Max(n * step, walked) - walked;
                    float end = Mathf.Min(n * step + dash, walked + piece) - walked;
                    if (end <= start) continue;
                    painter.MoveTo(Vector2.Lerp(from, to, start / piece));
                    painter.LineTo(Vector2.Lerp(from, to, end / piece));
                }
                walked += piece;
            }
            painter.Stroke();
        }

        private float BuildPath(Rect rect, float radius)
        {
            path.Clear();
            Corner(new Vector2(rect.xMax - radius, rect.yMin + radius), radius, -90f);
            Corner(new Vector2(rect.xMax - radius, rect.yMax - radius), radius, 0f);
            Corner(new Vector2(rect.xMin + radius, rect.yMax - radius), radius, 90f);
            Corner(new Vector2(rect.xMin + radius, rect.yMin + radius), radius, 180f);
            path.Add(path[0]);
            float length = 0f;
            for (int i = 1; i < path.Count; i++) length += Vector2.Distance(path[i - 1], path[i]);
            return length;
        }

        private void Corner(Vector2 centre, float radius, float startAngle)
        {
            for (int i = 0; i <= CornerSteps; i++)
            {
                float angle = (startAngle + 90f * i / CornerSteps) * Mathf.Deg2Rad;
                path.Add(centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
            }
        }
    }
}
