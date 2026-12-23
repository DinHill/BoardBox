using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>The backs of another player's cards, fanned out behind their portrait. More cards make a wider fan.</summary>
    public sealed class CardFan : VisualElement
    {
        private const int MostShown = 12;
        private const float Step = 15f;
        private const float Widest = 132f;

        private static readonly Color Plum = new Color32(0x6D, 0x45, 0x7A, 255);
        private int count;

        public CardFan()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("card-fan");
            generateVisualContent += Draw;
        }

        public int Count
        {
            get => count;
            set
            {
                if (count == value) return;
                bool isShown = Mathf.Min(count, MostShown) != Mathf.Min(value, MostShown);
                count = value;
                if (isShown) MarkDirtyRepaint();
            }
        }

        // The cards turn round the middle of the element's bottom edge, which is the middle of the portrait.
        private void Draw(MeshGenerationContext context)
        {
            float reach = contentRect.height;
            if (count <= 0 || reach < 2f) return;
            Painter2D painter = context.painter2D;
            var pivot = new Vector2(contentRect.center.x, contentRect.yMax);
            int shown = Mathf.Min(count, MostShown);
            float step = shown > 1 ? Mathf.Min(Step, Widest / (shown - 1)) : 0f;
            for (int i = 0; i < shown; i++)
            {
                float angle = (i - (shown - 1) * 0.5f) * step * Mathf.Deg2Rad;
                var up = new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle));
                var side = new Vector2(-up.y, up.x);
                Vector2 top = pivot + up * reach;
                Card(painter, pivot, top, side, reach * 0.24f, UiPalette.Ink);
                Card(painter, pivot, top - up * reach * 0.02f, side, reach * 0.215f, UiPalette.Cream);
                Card(painter, pivot, top - up * reach * 0.075f, side, reach * 0.16f, Plum);
                Paint.Disc(painter, top - up * reach * 0.2f, reach * 0.05f, UiPalette.Gold);
            }
        }

        private static void Card(Painter2D painter, Vector2 foot, Vector2 top, Vector2 side, float half, Color colour)
        {
            Vector2 across = side * half;
            painter.fillColor = colour;
            painter.BeginPath();
            painter.MoveTo(foot + across);
            painter.LineTo(foot - across);
            painter.ArcTo(top - across, top, half * 0.35f);
            painter.ArcTo(top + across, foot + across, half * 0.35f);
            painter.ClosePath();
            painter.Fill();
        }
    }
}
