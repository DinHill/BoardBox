using BaseGame.Rules.LastCard;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>
    /// A Last Card card drawn from its data at any height. <see cref="CardArt"/> draws the pictures in one go, and
    /// only the numbers and the box on the back are elements of their own. It redraws only when it changes.
    /// </summary>
    [UxmlElement]
    public sealed partial class CardView : VisualElement, ICardView<PlayingCard>
    {
        private const float Shape = 5f / 7f;
        private const float SmallestCorner = 60f;

        private readonly Label value = MakeLabel("card__value");
        private readonly Label topCorner = MakeLabel("card__corner");
        private readonly Label bottomCorner = MakeLabel("card__corner");
        private readonly VisualElement logo = new VisualElement { pickingMode = PickingMode.Ignore };
        private float height;
        private bool isPlayable;

        public CardView() : this(170f) { }

        public CardView(float cardHeight)
        {
            AddToClassList("card");
            bottomCorner.AddToClassList("card__corner--bottom");
            logo.AddToClassList("icon");
            logo.AddToClassList("icon-package");
            logo.AddToClassList("card__logo");
            Add(value);
            Add(topCorner);
            Add(bottomCorner);
            Add(logo);
            generateVisualContent += Draw;
            SetHeight(cardHeight);
            RefreshTexts();
        }

        public PlayingCard Card { get; private set; }

        /// <summary>False while the card shows its back.</summary>
        public bool IsFaceUp { get; private set; }
        public float Height => height;
        public float Width => height * Shape;

        /// <summary>A gold edge: this card can be played now.</summary>
        public bool IsPlayable
        {
            get => isPlayable;
            set { if (isPlayable == value) return; isPlayable = value; MarkDirtyRepaint(); }
        }

        public void SetHeight(float cardHeight)
        {
            if (Mathf.Approximately(height, cardHeight)) return;
            height = cardHeight;
            style.height = height;
            style.width = Width;
            float round = Width * 0.12f;
            style.borderTopLeftRadius = style.borderTopRightRadius = style.borderBottomLeftRadius = style.borderBottomRightRadius = round;
            foreach (Label corner in new[] { topCorner, bottomCorner })
            {
                corner.style.width = height * 0.2f;
                corner.style.height = height * 0.13f;
            }
            float inset = CardArt.MarkSpot(height).x - height * 0.1f;
            topCorner.style.left = bottomCorner.style.right = inset;
            topCorner.style.top = bottomCorner.style.bottom = height * 0.052f;
            logo.style.width = logo.style.height = height * 0.2f;
            logo.style.left = (Width - height * 0.2f) * 0.5f;
            logo.style.top = height * 0.4f;
            RefreshTexts();
            MarkDirtyRepaint();
        }

        public void ShowBack()
        {
            if (!IsFaceUp) return;
            IsFaceUp = false;
            RefreshTexts();
            MarkDirtyRepaint();
        }

        public void Show(PlayingCard card)
        {
            if (IsFaceUp && Card.Equals(card)) return;
            Card = card;
            IsFaceUp = true;
            RefreshTexts();
            MarkDirtyRepaint();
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

        private void RefreshTexts()
        {
            logo.style.display = IsFaceUp ? DisplayStyle.None : DisplayStyle.Flex;
            string text = !IsFaceUp ? string.Empty : Card.Kind switch
            {
                CardKind.Number => Card.Number.ToString(),
                CardKind.DrawTwo => "+2",
                CardKind.WildDrawFour => "+4",
                _ => string.Empty
            };
            bool isNumber = Card.Kind == CardKind.Number;
            Show(value, text);
            value.style.fontSize = height * (isNumber ? 0.4f : 0.25f);
            value.EnableInClassList("card__value--on-picture", !isNumber);
            value.style.color = isNumber ? UiPalette.Ink : UiPalette.Cream;
            // The number throws a shadow in the card's own colour.
            value.style.textShadow = new TextShadow
            {
                offset = new Vector2(height * 0.014f, height * 0.014f),
                color = isNumber ? Color.Lerp(UiPalette.Card(Card.Colour), UiPalette.Cream, 0.25f) : UiPalette.Ink
            };

            bool hasCorners = height >= SmallestCorner;
            foreach (Label corner in new[] { topCorner, bottomCorner })
            {
                Show(corner, hasCorners ? text : string.Empty);
                // "+4" is wider than a number and must stay on the card.
                corner.style.fontSize = height * (text.Length > 1 ? 0.108f : 0.135f);
                corner.style.color = CardArt.OnColour(Card.Colour);
            }
        }

        private void Draw(MeshGenerationContext context)
        {
            Painter2D painter = context.painter2D;
            CardArt.Paper(painter, height, isPlayable && IsFaceUp);
            if (IsFaceUp) CardArt.Face(painter, Card, height);
            else CardArt.Back(painter, height);
        }

        private static void Show(Label label, string text)
        {
            label.text = text;
            label.style.display = text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private static Label MakeLabel(string look)
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.AddToClassList(look);
            return label;
        }
    }
}
