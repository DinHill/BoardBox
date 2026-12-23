using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>A card with a colour, a picture in the middle and a name, at any height. The games say what is on it.</summary>
    public abstract class PictureCardView : VisualElement
    {
        private const float Shape = 5f / 7f;
        private const float NameFrom = 120f;
        private const int Rays = 14;

        private readonly VisualElement picture = MakeIcon();
        private readonly VisualElement corner = MakeIcon();
        private readonly VisualElement logo = MakeIcon();
        private readonly Label title = new Label { pickingMode = PickingMode.Ignore };
        private float height;
        private bool isPlayable;
        private bool isDrawn;
        private string iconClass;
        private Color colour = UiPalette.Ink;

        protected PictureCardView()
        {
            AddToClassList("card");
            title.AddToClassList("picture-card__name");
            logo.AddToClassList("icon-package");
            logo.AddToClassList("card__logo");
            Add(picture);
            Add(corner);
            Add(title);
            Add(logo);
            generateVisualContent += Draw;
            SetHeight(170f);
        }

        public bool IsFaceUp { get; private set; }
        public float Height => height;
        public float Width => height * Shape;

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
            Place(picture, new Vector2(Width * 0.5f, height * 0.47f), height * 0.32f);
            Place(corner, new Vector2(height * 0.115f, height * 0.12f), height * 0.13f);
            Place(logo, new Vector2(Width * 0.5f, height * 0.5f), height * 0.2f);
            title.style.top = height * 0.775f;
            title.style.height = height * 0.16f;
            title.style.fontSize = height * 0.092f;
            Refresh();
        }

        public void ShowBack()
        {
            if (!IsFaceUp) return;
            IsFaceUp = false;
            Refresh();
        }

        /// <param name="isLight">Dark text and icon on a light colour.</param>
        /// <param name="drawsPicture">True when <see cref="DrawPicture"/> draws the middle instead of the icon.</param>
        protected void ShowFace(string cardName, string icon, Color cardColour, bool isLight = false, bool drawsPicture = false)
        {
            IsFaceUp = true;
            colour = cardColour;
            isDrawn = drawsPicture;
            title.text = cardName;
            if (iconClass != icon)
            {
                foreach (VisualElement one in new[] { picture, corner })
                {
                    if (iconClass != null) one.RemoveFromClassList(iconClass);
                    one.AddToClassList(icon);
                }
                iconClass = icon;
            }
            Color onColour = isLight ? UiPalette.Ink : UiPalette.Cream;
            corner.style.unityBackgroundImageTintColor = onColour;
            title.style.color = onColour;
            picture.style.unityBackgroundImageTintColor = Color.Lerp(isLight ? UiPalette.Seat(5) : colour, UiPalette.Ink, isLight ? 0.35f : 0.15f);
            Refresh();
        }

        /// <summary>Draws a picture on the disc in the middle.</summary>
        protected virtual void DrawPicture(Painter2D painter, Vector2 middle) { }

        private void Refresh()
        {
            Toggle(picture, IsFaceUp && !isDrawn);
            Toggle(corner, IsFaceUp);
            Toggle(title, IsFaceUp && height >= NameFrom);
            Toggle(logo, !IsFaceUp);
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            Painter2D painter = context.painter2D;
            CardArt.Paper(painter, height, isPlayable && IsFaceUp);
            if (!IsFaceUp)
            {
                CardArt.Back(painter, height);
                return;
            }
            Paint.RoundedBox(painter, CardArt.FaceOf(height), CardArt.Corner(height) * 0.75f, colour);
            var middle = new Vector2(Width * 0.5f, height * 0.47f);
            // A bang behind the picture. Its points stay inside the card.
            Burst(painter, middle, height * 0.315f, Color.Lerp(colour, Color.white, 0.22f));
            Paint.Disc(painter, middle + new Vector2(0f, height * 0.012f), height * 0.222f, Color.Lerp(colour, UiPalette.Ink, 0.5f));
            Paint.Disc(painter, middle, height * 0.218f, UiPalette.Cream);
            if (isDrawn) DrawPicture(painter, middle);
        }

        private static void Burst(Painter2D painter, Vector2 at, float radius, Color colour)
        {
            painter.fillColor = colour;
            painter.BeginPath();
            for (int i = 0; i < Rays * 2; i++)
            {
                float angle = i * Mathf.PI / Rays;
                Vector2 point = at + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (i % 2 == 0 ? radius : radius * 0.8f);
                if (i == 0) painter.MoveTo(point);
                else painter.LineTo(point);
            }
            painter.ClosePath();
            painter.Fill();
        }

        private static VisualElement MakeIcon()
        {
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("icon");
            icon.style.position = Position.Absolute;
            return icon;
        }

        private static void Place(VisualElement icon, Vector2 centre, float size)
        {
            icon.style.left = centre.x - size * 0.5f;
            icon.style.top = centre.y - size * 0.5f;
            icon.style.width = icon.style.height = size;
        }

        private static void Toggle(VisualElement element, bool on) => element.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
