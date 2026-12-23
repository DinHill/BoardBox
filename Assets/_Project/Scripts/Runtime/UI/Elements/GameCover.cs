using System.Collections.Generic;
using BaseGame.Gameplay.Draft;
using BaseGame.Rules.LastCard;
using BaseGame.Rules.ShortFuse;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>
    /// The picture of a game on Home, made of the game's own cards, horses and city, so it always looks like the
    /// game. The pieces move a little while <see cref="Play"/> is on; with Reduce motion on they stand still.
    /// </summary>
    [UxmlElement]
    public sealed partial class GameCover : VisualElement
    {
        private const int FrameMs = 33;
        private static readonly Color Grass = new Color32(0x2F, 0x9E, 0x50, 255);
        private static readonly Color GrassLight = new Color32(0x45, 0xB8, 0x66, 255);
        private static readonly Color Street = new Color32(0x2B, 0x1C, 0x36, 255);
        private static readonly Color Rays = new Color(1f, 1f, 1f, 0.09f);

        private readonly List<Piece> pieces = new List<Piece>();
        private readonly IVisualElementScheduledItem frames;
        private BoardGame game;

        public GameCover()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("cover");
            generateVisualContent += Draw;
            RegisterCallback<GeometryChangedEvent>(_ => Place());
            frames = schedule.Execute(() => Move(Time.unscaledTime)).Every(FrameMs);
            frames.Pause();
            Build();
        }

        /// <summary>Which game it shows.</summary>
        [UxmlAttribute]
        public BoardGame Game
        {
            get => game;
            set { if (game == value) return; game = value; Build(); }
        }

        /// <summary>Starts the small movements.</summary>
        public void Play()
        {
            if (UiMotion.Reduced) Stop();
            else frames.Resume();
        }

        public void Stop()
        {
            frames.Pause();
            Move(0f);
        }

        private void Build()
        {
            Clear();
            pieces.Clear();
            // Sizes and places are in parts of the picture's height, from its middle.
            switch (game)
            {
                case BoardGame.LastCard:
                    AddCard(new PlayingCard(CardColour.Blue, CardKind.Reverse), new Vector2(-0.52f, 0.1f), -17f);
                    AddCard(new PlayingCard(CardColour.Yellow, CardKind.DrawTwo), new Vector2(0.52f, 0.1f), 17f);
                    AddCard(new PlayingCard(CardColour.Wild, CardKind.WildDrawFour), new Vector2(0f, 0.04f), 0f);
                    break;
                case BoardGame.HomeStretch:
                    AddHorse(1, new Vector2(-0.5f, -0.02f), 0.5f);
                    AddHorse(3, new Vector2(0.44f, -0.04f), 0.46f);
                    AddHorse(0, new Vector2(-0.06f, 0.08f), 0.64f);
                    Add(new DieView { Value = 6 }, new Vector2(0.62f, 0.26f), new Vector2(0.27f, 0.27f), 12f, 0f);
                    break;
                case BoardGame.FiveInARow:
                    break;
                case BoardGame.FullMoon:
                    Add(new AvatarView { Avatar = "wolf", Seat = 0 }, new Vector2(-0.3f, 0.2f), Vector2.one * 0.44f, 0f, 0.02f);
                    Add(new AvatarView { Avatar = "rabbit", Seat = 2 }, new Vector2(0.22f, 0.27f), Vector2.one * 0.34f, 0f, 0.02f);
                    break;
                case BoardGame.ShortFuse:
                    AddFuseCard(FuseCard.Peek, new Vector2(-0.52f, 0.1f), -17f);
                    AddFuseCard(FuseCard.WaterBucket, new Vector2(0.52f, 0.1f), 17f);
                    AddFuseCard(FuseCard.Firecracker, new Vector2(0f, 0.04f), 0f);
                    break;
                default:
                    Add(new AvatarView { Avatar = "fox", Seat = 0 }, new Vector2(-0.42f, 0.3f), Vector2.one * 0.32f, 0f, 0.02f);
                    Add(new AvatarView { Avatar = "duck", Seat = 3 }, new Vector2(0.02f, 0.3f), Vector2.one * 0.32f, 0f, 0.02f);
                    break;
            }
            Place();
            MarkDirtyRepaint();
        }

        private void AddCard(PlayingCard card, Vector2 at, float lean)
        {
            var view = new CardView();
            view.Show(card);
            Add(view, at, new Vector2(0f, 0.8f), lean, 0.018f);
        }

        private void AddFuseCard(FuseCard card, Vector2 at, float lean)
        {
            var view = new FuseCardView();
            view.Show(card);
            Add(view, at, new Vector2(0f, 0.8f), lean, 0.018f);
        }

        private void AddHorse(int colour, Vector2 at, float width) => Add(new HorseView(colour), at, new Vector2(width, width * HorseView.Tall), 0f, 0.045f);

        private void Add(VisualElement view, Vector2 at, Vector2 size, float lean, float lift)
        {
            view.pickingMode = PickingMode.Ignore;
            view.style.position = Position.Absolute;
            view.style.left = view.style.top = 0f;
            pieces.Add(new Piece { View = view, At = at, Size = size, Lean = lean, Lift = lift });
            Add(view);
        }

        private void Place()
        {
            float height = contentRect.height;
            if (float.IsNaN(height) || height < 1f) return;
            foreach (Piece piece in pieces)
            {
                if (piece.View is CardView card)
                {
                    card.SetHeight(piece.Size.y * height);
                    continue;
                }
                if (piece.View is FuseCardView fuse)
                {
                    fuse.SetHeight(piece.Size.y * height);
                    continue;
                }
                piece.View.style.width = piece.Size.x * height;
                piece.View.style.height = piece.Size.y * height;
            }
            Move(0f);
        }

        // At time 0 everything is at rest.
        private void Move(float time)
        {
            float height = contentRect.height;
            if (float.IsNaN(height) || height < 1f) return;
            for (int i = 0; i < pieces.Count; i++)
            {
                Piece piece = pieces[i];
                Vector2 size = piece.View switch
                {
                    CardView card => new Vector2(card.Width, card.Height),
                    FuseCardView fuse => new Vector2(fuse.Width, fuse.Height),
                    _ => piece.Size * height
                };
                // Horses hop one after the other; everything else floats.
                float wave = time <= 0f ? 0f : piece.View is HorseView ? Mathf.Max(0f, Mathf.Sin(time * 3.2f - i * 1.3f)) : Mathf.Sin(time * 1.5f + i * 1.9f);
                Vector2 at = contentRect.center + piece.At * height - size * 0.5f - new Vector2(0f, wave * piece.Lift * height);
                piece.View.style.translate = new Translate(at.x, at.y);
                piece.View.style.rotate = new Rotate(piece.Lean + (piece.Lean != 0f ? wave * 1.2f : 0f));
            }
        }

        private void Draw(MeshGenerationContext context)
        {
            Rect box = contentRect;
            if (box.width < 2f || box.height < 2f) return;
            Painter2D painter = context.painter2D;
            switch (game)
            {
                case BoardGame.LastCard: DrawRays(painter, box, UiPalette.Seat(0)); break;
                case BoardGame.FullMoon: VillageSky.AtNight(painter, box); break;
                case BoardGame.ShortFuse: DrawRays(painter, box, UiPalette.Seat(5)); break;
                case BoardGame.HomeStretch: DrawField(painter, box); break;
                case BoardGame.FiveInARow: DrawPaper(painter, box); break;
                default: DrawStreet(painter, box); break;
            }
        }

        private static void DrawRays(Painter2D painter, Rect box, Color colour)
        {
            const int rays = 12;
            Paint.Box(painter, box, colour);
            float reach = box.width;
            for (int i = 0; i < rays; i++)
            {
                float from = i * 360f / rays * Mathf.Deg2Rad;
                float to = (i + 0.5f) * 360f / rays * Mathf.Deg2Rad;
                Paint.Shape(painter, Rays, box.center, box.center + new Vector2(Mathf.Cos(from), Mathf.Sin(from)) * reach, box.center + new Vector2(Mathf.Cos(to), Mathf.Sin(to)) * reach);
            }
        }

        private static void DrawField(Painter2D painter, Rect box)
        {
            Paint.Box(painter, box, Grass);
            float unit = box.height;
            for (float x = box.xMin - unit; x < box.xMax; x += unit * 0.44f)
                Paint.Shape(painter, GrassLight, new Vector2(x, box.yMax), new Vector2(x + unit * 0.5f, box.yMin), new Vector2(x + unit * 0.72f, box.yMin), new Vector2(x + unit * 0.22f, box.yMax));
            // The track under their feet.
            float size = unit * 0.25f;
            int squares = Mathf.CeilToInt(box.width / size) + 1;
            float left = box.center.x - squares * size * 0.5f;
            for (int i = 0; i < squares; i++)
            {
                var square = new Rect(left + i * size + size * 0.05f, box.yMin + unit * 0.68f, size * 0.9f, size * 0.9f);
                Color colour = i == squares / 2 + 1 ? UiPalette.Seat(0) : UiPalette.Cream;
                Paint.RoundedBox(painter, new Rect(square.x, square.y + size * 0.12f, square.width, square.height), size * 0.16f, Color.Lerp(colour, UiPalette.WoodDark, 0.35f));
                Paint.RoundedBox(painter, square, size * 0.16f, colour);
            }
        }

        // A sheet of chequered paper with a line that is about to be five.
        private static void DrawPaper(Painter2D painter, Rect box)
        {
            float cell = box.height * 0.26f;
            Color red = Color.Lerp(UiPalette.Seat(0), UiPalette.Ink, 0.15f);
            Color blue = Color.Lerp(UiPalette.Seat(1), UiPalette.Ink, 0.15f);
            Paint.Box(painter, box, UiPalette.CreamLight);
            int across = Mathf.CeilToInt(box.width / cell * 0.5f);
            int down = Mathf.CeilToInt(box.height / cell * 0.5f);
            for (int row = -down; row <= down; row++)
            {
                for (int column = -across; column <= across; column++)
                {
                    if ((row + column) % 2 != 0) continue;
                    Vector2 corner = box.center + new Vector2(column - 0.5f, row - 0.5f) * cell;
                    Vector2 least = Vector2.Max(corner, box.min);
                    Vector2 most = Vector2.Min(corner + Vector2.one * cell, box.max);
                    if (most.x > least.x && most.y > least.y) Paint.Box(painter, Rect.MinMaxRect(least.x, least.y, most.x, most.y), FiveInARowBoardView.Tint);
                }
            }
            Vector2 At(int column, int row) => box.center + new Vector2(column, row) * cell;
            for (int i = -1; i <= 1; i++) FiveInARowBoardView.DrawMark(painter, At(i, -i), cell, 0, red, 1f, i + 9);
            FiveInARowBoardView.DrawMark(painter, At(-2, -1), cell, 1, blue, 1f, 3);
            FiveInARowBoardView.DrawMark(painter, At(0, -1), cell, 1, blue, 1f, 4);
            FiveInARowBoardView.DrawMark(painter, At(1, 0), cell, 1, blue, 1f, 5);
            FiveInARowBoardView.DrawMark(painter, At(-1, 0), cell, 1, blue, 1f, 6);
            FiveInARowBoardView.DrawMark(painter, At(2, 1), cell, 0, red, 1f, 7);
        }

        private static void DrawStreet(Painter2D painter, Rect box)
        {
            float unit = box.height;
            Paint.Box(painter, box, Street);
            StreetArt.City(painter, new Rect(box.x, box.y, box.width, unit * 0.74f), 0f);
            painter.strokeColor = new Color(1f, 0.96f, 0.88f, 0.45f);
            painter.lineWidth = unit * 0.022f;
            painter.BeginPath();
            for (float x = box.xMin; x < box.xMax; x += unit * 0.22f)
            {
                painter.MoveTo(new Vector2(x, box.yMin + unit * 0.88f));
                painter.LineTo(new Vector2(x + unit * 0.12f, box.yMin + unit * 0.88f));
            }
            painter.Stroke();
            Vector2 pile = box.center + new Vector2(unit * 0.52f, unit * 0.38f);
            for (int i = 0; i < 4; i++) EffectsLayer.Coin(painter, pile + new Vector2(unit * 0.012f * (i % 2), -unit * 0.055f * i), unit * 0.24f);
        }

        private struct Piece
        {
            public VisualElement View;
            public Vector2 At;
            public Vector2 Size;
            public float Lean;

            // How far it moves up and down.
            public float Lift;
        }
    }
}
