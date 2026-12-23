using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>The edges of the cards under a pile's top card, so a full deck looks thick and an empty one thin.</summary>
    [UxmlElement]
    public sealed partial class DeckStack : VisualElement
    {
        private const int CardsPerEdge = 9;
        private const int MostEdges = 9;

        private int edges;

        public DeckStack()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("table__layer");
            generateVisualContent += Draw;
        }

        /// <summary>How many cards the pile has.</summary>
        public int Count
        {
            set
            {
                int wanted = Mathf.Min(MostEdges, (value + CardsPerEdge - 1) / CardsPerEdge);
                if (edges == wanted) return;
                edges = wanted;
                MarkDirtyRepaint();
            }
        }

        private void Draw(MeshGenerationContext context)
        {
            Rect box = contentRect;
            if (box.width < 2f) return;
            Painter2D painter = context.painter2D;
            float thick = Mathf.Max(1.2f, box.height * 0.0085f);
            float round = box.width * 0.12f;
            for (int i = edges; i > 0; i--)
            {
                var card = new Rect(box.x + i * thick * 0.45f, box.y + i * thick, box.width, box.height);
                Paint.RoundedBox(painter, card, round, i % 2 == 0 ? UiPalette.CreamShade : UiPalette.CreamEdge);
            }
        }
    }
}
