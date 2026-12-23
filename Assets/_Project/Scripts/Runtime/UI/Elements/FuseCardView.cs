using BaseGame.Rules.ShortFuse;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>A Short Fuse card, drawn from its kind at any height: its colour, its picture and its name.</summary>
    [UxmlElement]
    public sealed partial class FuseCardView : PictureCardView, ICardView<FuseCard>
    {
        public FuseCardView() => ShowBack();

        public FuseCard Card { get; private set; }

        public void Show(FuseCard card)
        {
            if (IsFaceUp && Card == card) return;
            Card = card;
            ShowFace(UiText.FuseName(card), IconOf(card), ColourOf(card), ShortFuseGame.IsSnack(card), card is FuseCard.Firecracker or FuseCard.WaterBucket);
        }

        /// <summary>The colour of a kind of card.</summary>
        public static Color ColourOf(FuseCard card) => card switch
        {
            FuseCard.Firecracker => UiPalette.Danger,
            FuseCard.WaterBucket => UiPalette.Seat(1),
            FuseCard.PassTheBox => UiPalette.Seat(4),
            FuseCard.Tiptoe => UiPalette.Seat(6),
            FuseCard.Shake => UiPalette.Seat(5),
            FuseCard.Peek => UiPalette.Seat(2),
            FuseCard.Gimme => UiPalette.Seat(7),
            FuseCard.NoWay => UiPalette.Ink,
            _ => UiPalette.Seat(3)
        };

        /// <summary>The icon of a kind of card.</summary>
        public static string IconOf(FuseCard card) => card switch
        {
            FuseCard.Firecracker => "icon-bomb-fill",
            FuseCard.WaterBucket => "icon-drop-fill",
            FuseCard.PassTheBox => "icon-package-fill",
            FuseCard.Tiptoe => "icon-footprints-fill",
            FuseCard.Shake => "icon-shuffle",
            FuseCard.Peek => "icon-eye",
            FuseCard.Gimme => "icon-hand-grabbing-fill",
            FuseCard.NoWay => "icon-prohibit",
            FuseCard.Cookie => "icon-cookie-fill",
            FuseCard.Popcorn => "icon-popcorn-fill",
            FuseCard.IceCream => "icon-ice-cream-fill",
            FuseCard.Pizza => "icon-pizza-fill",
            _ => "icon-hamburger-fill"
        };

        protected override void DrawPicture(Painter2D painter, Vector2 middle)
        {
            if (Card == FuseCard.Firecracker) DrawFirecracker(painter, middle, Height * 0.34f);
            else DrawBucket(painter, middle, Height * 0.27f);
        }

        /// <summary>A red paper tube with a burning fuse.</summary>
        public static void DrawFirecracker(Painter2D painter, Vector2 at, float size)
        {
            // It leans, with its fuse at the top right.
            Vector2 up = new Vector2(0.42f, -0.9f).normalized * size * 0.5f;
            Vector2 side = new Vector2(-up.y, up.x) * 0.52f;
            Vector2 low = at - up * 0.78f + new Vector2(-size * 0.06f, size * 0.06f);
            Vector2 high = low + up * 1.45f;
            float line = size * 0.055f;
            Vector2 tip = high + up * 0.42f + side * 0.75f;
            painter.strokeColor = UiPalette.WoodDark;
            painter.lineWidth = line * 1.3f;
            painter.lineCap = LineCap.Round;
            painter.BeginPath();
            painter.MoveTo(high);
            painter.QuadraticCurveTo(high + up * 0.5f, tip);
            painter.Stroke();
            Paint.Star(painter, tip, size * 0.2f, UiPalette.Gold);
            Paint.Star(painter, tip, size * 0.1f, UiPalette.CreamLight, true);
            Vector2 edge = side * (1f + line / side.magnitude);
            Vector2 cap = up.normalized * line;
            Paint.Shape(painter, UiPalette.Ink, low - edge - cap, low + edge - cap, high + edge + cap, high - edge + cap);
            Paint.Shape(painter, UiPalette.Danger, low - side, low + side, high + side, high - side);
            Paint.Shape(painter, UiPalette.Seat(0), low - side, low - side * 0.2f, high - side * 0.2f, high - side);
            foreach (float along in new[] { 0.14f, 0.74f })
            {
                Vector2 from = Vector2.Lerp(low, high, along);
                Vector2 to = Vector2.Lerp(low, high, along + 0.13f);
                Paint.Shape(painter, UiPalette.Gold, from - side, from + side, to + side, to - side);
            }
        }

        /// <summary>A blue bucket full of water.</summary>
        public static void DrawBucket(Painter2D painter, Vector2 at, float size)
        {
            float half = size * 0.46f;
            float line = size * 0.07f;
            Vector2 top = at + new Vector2(0f, -size * 0.12f);
            Paint.Ring(painter, top, half * 0.92f, line, UiPalette.Ink);
            Vector2 a = top + new Vector2(-half, 0f), b = top + new Vector2(half, 0f);
            Vector2 c = at + new Vector2(half * 0.68f, size * 0.5f), d = at + new Vector2(-half * 0.68f, size * 0.5f);
            Paint.Shape(painter, UiPalette.Ink, a - new Vector2(line, line), b + new Vector2(line, -line), c + new Vector2(line, line), d + new Vector2(-line, line));
            Paint.Shape(painter, UiPalette.Seat(1), a, b, c, d);
            Paint.Shape(painter, Color.Lerp(UiPalette.Seat(1), Color.white, 0.35f), a, a + new Vector2(half * 0.5f, 0f), d + new Vector2(half * 0.34f, 0f), d);
            // The water's surface, with a splash over it.
            Paint.RoundedBox(painter, new Rect(top.x - half, top.y - size * 0.06f, half * 2f, size * 0.13f), size * 0.06f, new Color32(0xB9, 0xE3, 0xFF, 255));
            Paint.Disc(painter, top + new Vector2(-half * 0.3f, -size * 0.2f), size * 0.07f, UiPalette.Seat(1));
            Paint.Disc(painter, top + new Vector2(half * 0.35f, -size * 0.17f), size * 0.05f, UiPalette.Seat(1));
        }
    }
}
