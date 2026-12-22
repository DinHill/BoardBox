using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>A six-sided die. While it rolls it shows quick random faces, and it always lands on the number it is given.</summary>
    [UxmlElement]
    public sealed partial class DieView : VisualElement
    {
        private const int FacesPerRoll = 9;
        private int value = 6;

        public DieView()
        {
            AddToClassList("die");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        /// <summary>The number on top, 1 to 6.</summary>
        public int Value
        {
            get => value;
            set { if (this.value == value) return; this.value = value; MarkDirtyRepaint(); }
        }

        /// <param name="amount">How far the roll is, from 0 to 1.</param>
        /// <param name="result">The number it lands on.</param>
        public void ShowRoll(float amount, int result)
        {
            if (amount >= 1f)
            {
                Value = result;
                style.rotate = new Rotate(0f);
                style.scale = new Scale(Vector2.one);
                return;
            }
            // For the eyes only: the real number was rolled by the rules.
            int face = (int)(amount * FacesPerRoll);
            Value = (result + face * 5 + face / 2) % 6 + 1;
            style.rotate = new Rotate((1f - amount) * 420f);
            float jump = Mathf.Sin(amount * Mathf.PI);
            style.scale = new Scale(Vector2.one * (1f + jump * 0.12f));
        }

        private void Draw(MeshGenerationContext context)
        {
            Rect box = contentRect;
            float size = Mathf.Min(box.width, box.height);
            if (size <= 1f) return;
            Painter2D painter = context.painter2D;
            box = new Rect(box.center.x - size * 0.5f, box.center.y - size * 0.5f, size, size);
            Paint.RoundedBox(painter, new Rect(box.x, box.y + size * 0.05f, size, size * 0.95f), size * 0.2f, UiPalette.CreamEdge);
            Paint.RoundedBox(painter, new Rect(box.x, box.y, size, size * 0.95f), size * 0.2f, UiPalette.Cream);

            float dot = size * 0.09f;
            Vector2 centre = box.center - new Vector2(0f, size * 0.025f);
            float step = size * 0.25f;
            void Dot(float x, float y) => Paint.Disc(painter, centre + new Vector2(x, y) * step, dot, UiPalette.Ink);
            if (value % 2 == 1) Dot(0f, 0f);
            if (value >= 2) { Dot(-1f, -1f); Dot(1f, 1f); }
            if (value >= 4) { Dot(1f, -1f); Dot(-1f, 1f); }
            if (value == 6) { Dot(-1f, 0f); Dot(1f, 0f); }
        }
    }
}
