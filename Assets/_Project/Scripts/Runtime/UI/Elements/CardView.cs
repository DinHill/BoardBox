using BaseGame.Gameplay.Draft;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>A Last Card card drawn from its data at any height. No card art is needed for the draft.</summary>
    [UxmlElement]
    public sealed partial class CardView : VisualElement
    {
        private const float Shape = 5f / 7f;

        private readonly VisualElement face = new VisualElement();
        private readonly VisualElement centre = new VisualElement();
        private readonly Label value = new Label();
        private readonly VisualElement symbol = new VisualElement();
        private readonly Pinwheel pinwheel = new Pinwheel();
        private readonly Corner topCorner = new Corner();
        private readonly Corner bottomCorner = new Corner();
        private readonly VisualElement back = new VisualElement();
        private readonly VisualElement logo = new VisualElement();
        private string symbolClass;
        private float height;

        public CardView() : this(170f) { }

        public CardView(float cardHeight)
        {
            AddToClassList("card");
            face.AddToClassList("card__face");
            centre.AddToClassList("card__centre");
            value.AddToClassList("card__value");
            symbol.AddToClassList("icon");
            symbol.AddToClassList("card__symbol");
            back.AddToClassList("card__back");
            logo.AddToClassList("icon");
            logo.AddToClassList("icon-package");
            logo.AddToClassList("card__logo");
            bottomCorner.AddToClassList("card__corner--bottom");

            centre.Add(pinwheel);
            centre.Add(symbol);
            centre.Add(value);
            face.Add(centre);
            face.Add(topCorner);
            face.Add(bottomCorner);
            back.Add(logo);
            Add(face);
            Add(back);
            foreach (VisualElement child in this.Query<VisualElement>().ToList())
            {
                if (child != this) child.pickingMode = PickingMode.Ignore;
            }

            SetHeight(cardHeight);
            ShowBack();
        }

        public DraftCard Card { get; private set; }
        public float Height => height;
        public float Width => height * Shape;

        public void SetHeight(float cardHeight)
        {
            if (Mathf.Approximately(height, cardHeight)) return;
            height = cardHeight;
            style.height = height;
            style.width = Width;
            float corner = Width * 0.12f;
            Round(this, corner);
            Round(face, corner * 0.75f);
            Round(back, corner * 0.75f);
            float border = Mathf.Max(2f, height * 0.035f);
            style.paddingLeft = style.paddingRight = style.paddingTop = style.paddingBottom = border;

            float square = Width * 0.6f;
            centre.style.width = Width * 0.62f;
            centre.style.height = height * 0.43f;
            Round(centre, Width * 0.13f);
            pinwheel.style.width = pinwheel.style.height = square * 0.86f;
            symbol.style.width = symbol.style.height = square * 0.74f;
            value.style.fontSize = square * 0.92f;
            float ring = Width * 0.46f;
            logo.style.width = logo.style.height = ring;
            logo.style.borderLeftWidth = logo.style.borderRightWidth = logo.style.borderTopWidth = logo.style.borderBottomWidth = Mathf.Max(1.5f, ring * 0.045f);
            Round(logo, ring * 0.5f);
            topCorner.SetSize(height);
            bottomCorner.SetSize(height);
        }

        public void ShowBack()
        {
            back.style.display = DisplayStyle.Flex;
            face.style.display = DisplayStyle.None;
        }

        public void Show(DraftCard card)
        {
            Card = card;
            back.style.display = DisplayStyle.None;
            face.style.display = DisplayStyle.Flex;
            face.style.backgroundColor = UiPalette.Card(card.Colour);

            string text = card.Kind switch
            {
                CardKind.Number => card.Number.ToString(),
                CardKind.DrawTwo => "+2",
                CardKind.WildDrawFour => "+4",
                _ => string.Empty
            };
            string icon = card.Kind switch
            {
                CardKind.Skip => "icon-prohibit",
                CardKind.Reverse => "icon-arrows-clockwise",
                _ => null
            };

            pinwheel.style.display = card.IsWild ? DisplayStyle.Flex : DisplayStyle.None;
            value.text = text;
            value.EnableInClassList("card__value--on-wheel", card.IsWild);
            if (symbolClass != null) symbol.RemoveFromClassList(symbolClass);
            symbolClass = icon;
            if (symbolClass != null) symbol.AddToClassList(symbolClass);
            symbol.style.display = icon != null ? DisplayStyle.Flex : DisplayStyle.None;

            EnableInClassList("card--light", card.Colour is CardColour.Green or CardColour.Yellow);
            topCorner.Show(card.Colour, text, icon);
            bottomCorner.Show(card.Colour, text, icon);
        }

        /// <summary>The colour-blind mark of a card colour: circle, square, triangle, star.</summary>
        public static string MarkIcon(CardColour colour) => colour switch
        {
            CardColour.Red => "icon-circle-fill",
            CardColour.Blue => "icon-square-fill",
            CardColour.Green => "icon-triangle-fill",
            CardColour.Yellow => "icon-star-fill",
            _ => null
        };

        private static void Round(VisualElement element, float radius)
        {
            element.style.borderTopLeftRadius = element.style.borderTopRightRadius = radius;
            element.style.borderBottomLeftRadius = element.style.borderBottomRightRadius = radius;
        }

        /// <summary>The small value and colour mark in a card's corner.</summary>
        private sealed class Corner : VisualElement
        {
            private readonly Label text = new Label();
            private readonly VisualElement icon = new VisualElement();
            private readonly VisualElement mark = new VisualElement();
            private string iconClass;
            private string markClass;

            public Corner()
            {
                AddToClassList("card__corner");
                text.AddToClassList("card__corner-text");
                icon.AddToClassList("icon");
                mark.AddToClassList("icon");
                Add(text);
                Add(icon);
                Add(mark);
            }

            public void SetSize(float cardHeight)
            {
                float size = cardHeight * 0.12f;
                text.style.fontSize = size * 1.2f;
                text.style.height = size * 1.15f;
                icon.style.width = icon.style.height = size;
                mark.style.width = mark.style.height = size * 0.68f;
                style.minWidth = size * 1.5f;
                style.display = cardHeight < 60f ? DisplayStyle.None : DisplayStyle.Flex;
            }

            public void Show(CardColour colour, string label, string iconName)
            {
                text.text = label;
                text.style.display = label.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                Swap(icon, ref iconClass, iconName);
                Swap(mark, ref markClass, MarkIcon(colour));
                style.visibility = label.Length > 0 || iconName != null || markClass != null ? Visibility.Visible : Visibility.Hidden;
            }

            private static void Swap(VisualElement element, ref string current, string next)
            {
                if (current != null) element.RemoveFromClassList(current);
                current = next;
                if (current != null) element.AddToClassList(current);
                element.style.display = current != null ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        /// <summary>The four-colour wheel of the Wild cards.</summary>
        private sealed class Pinwheel : VisualElement
        {
            public Pinwheel()
            {
                AddToClassList("card__pinwheel");
                generateVisualContent += Draw;
            }

            private void Draw(MeshGenerationContext context)
            {
                Painter2D painter = context.painter2D;
                Vector2 middle = contentRect.center;
                float radius = Mathf.Min(contentRect.width, contentRect.height) * 0.5f;
                if (radius <= 0f) return;
                for (int i = 0; i < 4; i++)
                {
                    painter.fillColor = UiPalette.Seat(i);
                    painter.BeginPath();
                    painter.MoveTo(middle);
                    painter.Arc(middle, radius, i * 90f + 20f, i * 90f + 108f);
                    painter.ClosePath();
                    painter.Fill();
                }
            }
        }
    }
}
