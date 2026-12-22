using System;
using System.Collections.Generic;
using BaseGame.Rules.BillionStreet;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>
    /// The Billion Street board: 32 tiles in a ring, starting at the bottom left and going clockwise. It shows
    /// owners, buildings, the festival and the pawns. The middle is left free for the dice.
    /// </summary>
    [UxmlElement]
    public sealed partial class StreetBoardView : VisualElement
    {
        /// <summary>The board's width in tiles: seven between two corners of one and a half.</summary>
        public const float Width = 10f;
        public const float Corner = 1.5f;
        private const int PerSide = 8;
        private const float Band = 0.36f;
        private const float Gap = 0.04f;
        private const float PawnSize = 0.72f;

        // Names only fit on tiles at least this big.
        private const float NameSize = 62f;
        private static readonly Color ResortBand = new Color32(0x1F, 0xA5, 0xA5, 255);
        private static readonly Color[] Groups =
        {
            new Color32(0x8D, 0x6E, 0x63, 255), new Color32(0x5B, 0xC0, 0xEB, 255), new Color32(0xEC, 0x7F, 0xB1, 255), new Color32(0xF3, 0x92, 0x37, 255),
            new Color32(0xE5, 0x48, 0x4D, 255), new Color32(0xF5, 0xC5, 0x18, 255), new Color32(0x2F, 0xA8, 0x4F, 255), new Color32(0x2B, 0x4C, 0x9B, 255)
        };

        private readonly List<TileText> texts = new List<TileText>();
        private readonly List<AvatarView> pawns = new List<AvatarView>();
        private readonly List<int> places = new List<int>();
        private readonly List<int> colours = new List<int>();
        private BillionStreetGame game;
        private Func<int, bool> isChoice;

        public StreetBoardView()
        {
            AddToClassList("street-board");
            generateVisualContent += Draw;
            RegisterCallback<GeometryChangedEvent>(_ => Settle());
            RegisterCallback<ClickEvent>(click =>
            {
                int tile = TileAt(click.localPosition);
                if (tile >= 0) OnTileTapped?.Invoke(tile);
            });
        }

        /// <summary>Raised with the number of the tile the player tapped.</summary>
        public event Action<int> OnTileTapped;

        private float Unit => contentRect.width / Width;

        public static Color GroupColour(StreetTile tile) => tile.IsCity ? Groups[tile.Group % Groups.Length] : ResortBand;

        /// <summary>Sets the board up for a new game.</summary>
        /// <param name="seatColours">The colour of each player.</param>
        /// <param name="avatars">The animal of each player.</param>
        public void Set(BillionStreetGame newGame, IReadOnlyList<int> seatColours, IReadOnlyList<string> avatars)
        {
            game = newGame;
            isChoice = null;
            Clear();
            texts.Clear();
            pawns.Clear();
            places.Clear();
            colours.Clear();
            for (int tile = 0; tile < game.TileCount; tile++)
            {
                var text = new TileText(game.Config.Tiles[tile]);
                texts.Add(text);
                Add(text);
            }
            for (int seat = 0; seat < seatColours.Count; seat++)
            {
                colours.Add(seatColours[seat]);
                places.Add(game.State.Position[seat]);
                var pawn = new AvatarView { Avatar = avatars[seat], Seat = seatColours[seat] };
                pawn.AddToClassList("street-board__pawn");
                pawns.Add(pawn);
                Add(pawn);
            }
            Refresh();
        }

        /// <summary>Shows owners, buildings and the festival as they are now, and lights up the tiles that can be picked.</summary>
        /// <param name="canPick">Null when there is nothing to pick.</param>
        public void Refresh(Func<int, bool> canPick = null)
        {
            isChoice = canPick;
            for (int tile = 0; tile < texts.Count; tile++)
            {
                int owner = game.State.Owner[tile];
                texts[tile].Show(owner >= 0 ? game.RentOf(tile) : game.Config.Tiles[tile].Price, owner >= 0 ? colours[owner] : -1);
                texts[tile].style.opacity = isChoice == null || isChoice(tile) ? 1f : 0.35f;
            }
            for (int seat = 0; seat < pawns.Count; seat++) pawns[seat].style.display = game.State.IsOut[seat] ? DisplayStyle.None : DisplayStyle.Flex;
            MarkDirtyRepaint();
            Settle();
        }

        /// <summary>Puts a pawn on a tile at once.</summary>
        public void SetPawn(int seat, int tile)
        {
            places[seat] = tile;
            Settle();
        }

        /// <summary>Shows a pawn on its way between two tiles.</summary>
        public void ShowMove(int seat, int from, int to, float amount)
        {
            pawns[seat].BringToFront();
            Vector2 at = Vector2.Lerp(TileRect(from).center, TileRect(to).center, amount) - new Vector2(0f, Mathf.Sin(amount * Mathf.PI) * 0.4f);
            PlacePawn(seat, at, PawnSize * 1.1f);
        }

        /// <summary>The tile at a point of the board, or -1.</summary>
        private int TileAt(Vector2 point)
        {
            for (int tile = 0; tile < texts.Count; tile++)
            {
                if (TileRect(tile).Contains(point / Unit)) return tile;
            }
            return -1;
        }

        // In tiles, from the board's top left corner.
        private static Rect TileRect(int tile)
        {
            int side = tile / PerSide;
            int along = tile % PerSide;
            const float far = Width - Corner;
            if (along == 0)
            {
                return side switch
                {
                    0 => new Rect(0f, far, Corner, Corner),
                    1 => new Rect(0f, 0f, Corner, Corner),
                    2 => new Rect(far, 0f, Corner, Corner),
                    _ => new Rect(far, far, Corner, Corner)
                };
            }
            return side switch
            {
                0 => new Rect(0f, far - along, Corner, 1f),
                1 => new Rect(Corner + along - 1f, 0f, 1f, Corner),
                2 => new Rect(far, Corner + along - 1f, Corner, 1f),
                _ => new Rect(far - along, far, 1f, Corner)
            };
        }

        // The coloured strip of a property, on the side of the middle.
        private static Rect BandOf(int tile)
        {
            Rect box = TileRect(tile);
            return (tile / PerSide) switch
            {
                0 => new Rect(box.xMax - Band, box.y, Band, box.height),
                1 => new Rect(box.x, box.yMax - Band, box.width, Band),
                2 => new Rect(box.x, box.y, Band, box.height),
                _ => new Rect(box.x, box.y, box.width, Band)
            };
        }

        // What is left of a tile without its band.
        private static Rect BodyOf(int tile)
        {
            Rect box = TileRect(tile);
            return (tile / PerSide) switch
            {
                0 => new Rect(box.x, box.y, box.width - Band, box.height),
                1 => new Rect(box.x, box.y, box.width, box.height - Band),
                2 => new Rect(box.x + Band, box.y, box.width - Band, box.height),
                _ => new Rect(box.x, box.y + Band, box.width, box.height - Band)
            };
        }

        private Rect Scale(Rect rect, float gap = 0f)
        {
            float unit = Unit;
            return new Rect((rect.x + gap) * unit, (rect.y + gap) * unit, (rect.width - gap * 2f) * unit, (rect.height - gap * 2f) * unit);
        }

        // Puts the texts and pawns in their places. Pawns on one tile stand next to each other.
        private void Settle()
        {
            float unit = Unit;
            if (game == null || float.IsNaN(unit) || unit <= 0f) return;
            for (int tile = 0; tile < texts.Count; tile++)
            {
                Rect box = Scale(game.Config.Tiles[tile].IsProperty ? BodyOf(tile) : TileRect(tile), Gap);
                texts[tile].Place(box, unit, unit >= NameSize);
            }
            for (int seat = 0; seat < pawns.Count; seat++)
            {
                int here = 0, before = 0;
                for (int other = 0; other < pawns.Count; other++)
                {
                    if (places[other] != places[seat] || game.State.IsOut[other]) continue;
                    here++;
                    if (other < seat) before++;
                }
                Vector2 at = TileRect(places[seat]).center;
                float apart = places[seat] % PerSide == 0 ? 0.33f : 0.25f;
                if (here > 1) at += new Vector2(before % 2 == 0 ? -apart : apart, here == 2 ? 0f : before < 2 ? -apart : apart);
                PlacePawn(seat, at, here > 1 ? apart * 2f : PawnSize);
            }
        }

        private void PlacePawn(int seat, Vector2 at, float width)
        {
            float size = Unit * width;
            pawns[seat].style.width = pawns[seat].style.height = size;
            pawns[seat].style.translate = new Translate(at.x * Unit - size * 0.5f, at.y * Unit - size * 0.5f);
        }

        // ---- Drawing the board itself ----

        private void Draw(MeshGenerationContext context)
        {
            float unit = Unit;
            if (game == null || unit <= 1f) return;
            Painter2D painter = context.painter2D;
            Paint.RoundedBox(painter, contentRect, unit * 0.35f, UiPalette.CreamEdge);
            Paint.RoundedBox(painter, Scale(new Rect(Corner, Corner, Width - Corner * 2f, Width - Corner * 2f), 0.08f), unit * 0.3f, UiPalette.Cloth);
            for (int tile = 0; tile < game.TileCount; tile++) DrawTile(painter, tile, unit);
        }

        private void DrawTile(Painter2D painter, int tile, float unit)
        {
            StreetTile info = game.Config.Tiles[tile];
            int owner = game.State.Owner[tile];
            Rect box = Scale(TileRect(tile), Gap);
            Color paper = owner >= 0 ? Color.Lerp(UiPalette.Cream, UiPalette.Seat(colours[owner]), 0.35f) : UiPalette.Cream;
            Paint.RoundedBox(painter, box, unit * 0.12f, paper);
            Vector2 middle = box.center;
            switch (info.Kind)
            {
                case StreetTileKind.City:
                case StreetTileKind.Resort:
                    Rect band = Scale(BandOf(tile), Gap);
                    Paint.RoundedBox(painter, band, unit * 0.1f, GroupColour(info));
                    if (info.IsCity) StreetArt.Buildings(painter, band, game.State.Level[tile]);
                    else StreetArt.Umbrella(painter, band.center, unit * Band * 0.75f);
                    break;
                case StreetTileKind.Festival: StreetArt.FestivalLantern(painter, middle, unit * 0.9f); break;
                case StreetTileKind.Island: StreetArt.Palm(painter, middle, unit * 0.95f); break;
            }
            if (game.State.FestivalTile == tile) DrawFestival(painter, tile, unit);
            if (isChoice == null) return;
            if (isChoice(tile)) Outline(painter, box, unit);
            else Paint.RoundedBox(painter, box, unit * 0.12f, new Color(UiPalette.Ink.r, UiPalette.Ink.g, UiPalette.Ink.b, 0.45f));
        }

        // The lantern hangs over the middle, next to its tile, where it covers nothing.
        private void DrawFestival(Painter2D painter, int tile, float unit)
        {
            Vector2 centre = Scale(TileRect(tile)).center;
            Vector2 inward = (tile / PerSide) switch { 0 => Vector2.right, 1 => Vector2.up, 2 => Vector2.left, _ => Vector2.down };
            StreetArt.FestivalLantern(painter, centre + inward * unit * (Corner * 0.5f + 0.32f), unit * 0.6f);
        }

        private static void Outline(Painter2D painter, Rect box, float unit)
        {
            float width = Mathf.Max(3f, unit * 0.07f);
            painter.strokeColor = UiPalette.Gold;
            painter.lineWidth = width;
            painter.BeginPath();
            painter.MoveTo(new Vector2(box.xMin, box.yMin));
            painter.LineTo(new Vector2(box.xMax, box.yMin));
            painter.LineTo(new Vector2(box.xMax, box.yMax));
            painter.LineTo(new Vector2(box.xMin, box.yMax));
            painter.ClosePath();
            painter.Stroke();
        }

        /// <summary>The words on one tile: its name when there is room, and the price, or the rent on the owner's colour.</summary>
        private sealed class TileText : VisualElement
        {
            private readonly Label tileName = new Label { pickingMode = PickingMode.Ignore };
            private readonly Label number = new Label { pickingMode = PickingMode.Ignore };
            private readonly StreetTile tile;

            public TileText(StreetTile tile)
            {
                this.tile = tile;
                pickingMode = PickingMode.Ignore;
                AddToClassList("tile");
                tileName.AddToClassList("tile__name");
                number.AddToClassList("tile__number");
                tileName.text = tile.Name;
                Add(tileName);
                Add(number);
                string icon = tile.Kind switch { StreetTileKind.Start => "icon-play", StreetTileKind.Travel => "icon-paper-plane-right", _ => null };
                if (icon != null)
                {
                    var picture = new VisualElement { pickingMode = PickingMode.Ignore };
                    picture.AddToClassList("icon");
                    picture.AddToClassList(icon);
                    picture.AddToClassList("tile__icon");
                    Add(picture);
                }
                EnableInClassList("tile--special", !tile.IsProperty);
            }

            public void Show(int amount, int colour)
            {
                number.text = tile.Kind switch
                {
                    StreetTileKind.Chance => "?",
                    StreetTileKind.Tax => "%",
                    _ => tile.IsProperty ? StreetText.Coins(amount) : string.Empty
                };
                number.style.display = number.text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                number.style.backgroundColor = colour >= 0 ? UiPalette.Seat(colour) : Color.clear;
                number.style.color = colour >= 0 && colour != YellowSeat ? UiPalette.Cream : UiPalette.Ink;
            }

            // Cream on yellow is hard to read.
            private const int YellowSeat = 3;

            public void Place(Rect box, float unit, bool hasName)
            {
                style.left = box.x;
                style.top = box.y;
                style.width = box.width;
                style.height = box.height;
                bool isCorner = tile.Kind is StreetTileKind.Start or StreetTileKind.Island or StreetTileKind.Festival or StreetTileKind.Travel;
                tileName.style.display = hasName && !isCorner && tile.Kind != StreetTileKind.Chance ? DisplayStyle.Flex : DisplayStyle.None;
                tileName.style.fontSize = unit * 0.17f;
                number.style.fontSize = unit * (!tile.IsProperty ? 0.6f : hasName ? 0.24f : number.text.Length > 3 ? 0.28f : 0.34f);
                number.style.borderTopLeftRadius = number.style.borderTopRightRadius = number.style.borderBottomLeftRadius = number.style.borderBottomRightRadius = unit * 0.14f;
                number.style.paddingLeft = number.style.paddingRight = unit * 0.07f;
            }
        }
    }
}
