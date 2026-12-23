using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>Small shapes for elements that draw themselves.</summary>
    public static class Paint
    {
        public static void Box(Painter2D painter, Rect box, Color colour)
        {
            painter.fillColor = colour;
            painter.BeginPath();
            painter.MoveTo(new Vector2(box.xMin, box.yMin));
            painter.LineTo(new Vector2(box.xMax, box.yMin));
            painter.LineTo(new Vector2(box.xMax, box.yMax));
            painter.LineTo(new Vector2(box.xMin, box.yMax));
            painter.ClosePath();
            painter.Fill();
        }

        public static void RoundedBox(Painter2D painter, Rect box, float radius, Color colour)
        {
            radius = Mathf.Min(radius, Mathf.Min(box.width, box.height) * 0.5f);
            painter.fillColor = colour;
            painter.BeginPath();
            painter.MoveTo(new Vector2(box.xMin + radius, box.yMin));
            painter.ArcTo(new Vector2(box.xMax, box.yMin), new Vector2(box.xMax, box.yMax), radius);
            painter.ArcTo(new Vector2(box.xMax, box.yMax), new Vector2(box.xMin, box.yMax), radius);
            painter.ArcTo(new Vector2(box.xMin, box.yMax), new Vector2(box.xMin, box.yMin), radius);
            painter.ArcTo(new Vector2(box.xMin, box.yMin), new Vector2(box.xMax, box.yMin), radius);
            painter.ClosePath();
            painter.Fill();
        }

        /// <summary>Only the edge of a rounded box.</summary>
        public static void RoundedLine(Painter2D painter, Rect box, float radius, float width, Color colour)
        {
            radius = Mathf.Min(radius, Mathf.Min(box.width, box.height) * 0.5f);
            painter.strokeColor = colour;
            painter.lineWidth = width;
            painter.BeginPath();
            painter.MoveTo(new Vector2(box.xMin + radius, box.yMin));
            painter.ArcTo(new Vector2(box.xMax, box.yMin), new Vector2(box.xMax, box.yMax), radius);
            painter.ArcTo(new Vector2(box.xMax, box.yMax), new Vector2(box.xMin, box.yMax), radius);
            painter.ArcTo(new Vector2(box.xMin, box.yMax), new Vector2(box.xMin, box.yMin), radius);
            painter.ArcTo(new Vector2(box.xMin, box.yMin), new Vector2(box.xMax, box.yMin), radius);
            painter.ClosePath();
            painter.Stroke();
        }

        public static void Disc(Painter2D painter, Vector2 centre, float radius, Color colour)
        {
            painter.fillColor = colour;
            painter.BeginPath();
            painter.Arc(centre, radius, 0f, 360f);
            painter.Fill();
        }

        public static void Ring(Painter2D painter, Vector2 centre, float radius, float width, Color colour)
        {
            painter.strokeColor = colour;
            painter.lineWidth = width;
            painter.BeginPath();
            painter.Arc(centre, radius, 0f, 360f);
            painter.Stroke();
        }

        public static void Shape(Painter2D painter, Color colour, params Vector2[] corners)
        {
            painter.fillColor = colour;
            painter.BeginPath();
            painter.MoveTo(corners[0]);
            for (int i = 1; i < corners.Length; i++) painter.LineTo(corners[i]);
            painter.ClosePath();
            painter.Fill();
        }

        public static void Star(Painter2D painter, Vector2 centre, float radius, Color colour, bool isTurned = false)
        {
            var corners = new Vector2[10];
            for (int i = 0; i < corners.Length; i++)
            {
                float angle = (i * 36f + (isTurned ? 90f : -90f)) * Mathf.Deg2Rad;
                corners[i] = centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (i % 2 == 0 ? radius : radius * 0.48f);
            }
            Shape(painter, colour, corners);
        }
    }
}
