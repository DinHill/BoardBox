using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>A round piece of paper with a hand-drawn X or O: which mark a Five in a Row player has.</summary>
    public sealed class MarkBadge : VisualElement
    {
        private int mark = -1;
        private Color colour;

        public MarkBadge()
        {
            AddToClassList("mark-badge");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        /// <param name="newMark">0 for X, 1 for O, or -1 for somebody who waits.</param>
        public void Show(int newMark, Color newColour)
        {
            style.display = newMark >= 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (mark == newMark && colour == newColour) return;
            mark = newMark;
            colour = newColour;
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            float size = contentRect.width;
            if (mark < 0 || size < 2f) return;
            Vector2 middle = contentRect.center;
            Paint.Disc(context.painter2D, middle, size * 0.5f, UiPalette.Ink);
            Paint.Disc(context.painter2D, middle, size * 0.44f, UiPalette.CreamLight);
            FiveInARowBoardView.DrawMark(context.painter2D, middle, size * 0.92f, mark, Color.Lerp(colour, UiPalette.Ink, 0.22f), 1f, mark);
        }
    }
}
