using System;
using System.Collections.Generic;
using BaseGame.Rules.HomeStretch;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>
    /// The Home Stretch board, drawn from the rules' own cells, with its horses. It is turned so that your
    /// stable is at the bottom left.
    /// </summary>
    [UxmlElement]
    public sealed partial class HomeStretchBoardView : VisualElement
    {
        private const int Size = HomeStretchBoard.Size;
        private const int MaxHorses = 4;
        private const int BottomRightColour = 2;
        private const float StableSize = 6f;

        // How wide a horse is on a square of its own, in squares.
        private const float OwnSquare = 0.98f;
        private const float InStable = 1.3f;

        private readonly Horse[,] horses = new Horse[HomeStretchBoard.Colours, MaxHorses];
        private readonly VisualElement[] ghosts = new VisualElement[MaxHorses];
        private readonly Label[,] numbers = new Label[HomeStretchBoard.Colours, HomeStretchBoard.Home - HomeStretchBoard.Gate - 1];
        private readonly List<(float Down, Horse Piece)> order = new List<(float, Horse)>();
        private readonly bool[] plays = new bool[HomeStretchBoard.Colours];
        private readonly int[,] shown = new int[HomeStretchBoard.Colours, MaxHorses];
        private readonly List<(int Number, int Step)> targets = new List<(int, int)>();
        private int choiceColour;
        private int preview = -1;
        private int yourColour;
        private int horsesEach = MaxHorses;
        private int turns;
        private bool hasStars;

        public HomeStretchBoardView()
        {
            AddToClassList("race-board");
            generateVisualContent += Draw;
            for (int colour = 0; colour < HomeStretchBoard.Colours; colour++)
            {
                for (int i = 0; i < numbers.GetLength(1); i++)
                {
                    var number = new Label((i + 1).ToString()) { pickingMode = PickingMode.Ignore };
                    number.AddToClassList("race-board__number");
                    numbers[colour, i] = number;
                    Add(number);
                }
            }
            for (int i = 0; i < ghosts.Length; i++)
            {
                ghosts[i] = new VisualElement { pickingMode = PickingMode.Ignore };
                ghosts[i].AddToClassList("race-board__ghost");
                Add(ghosts[i]);
            }
            for (int colour = 0; colour < HomeStretchBoard.Colours; colour++)
            {
                for (int number = 0; number < MaxHorses; number++)
                {
                    int tappedColour = colour, tappedNumber = number;
                    var horse = new Horse(colour);
                    horse.RegisterCallback<ClickEvent>(_ => OnHorseTapped?.Invoke(tappedColour, tappedNumber));
                    horse.RegisterCallback<PointerEnterEvent>(_ => { if (tappedColour == choiceColour) Preview(tappedNumber); });
                    horse.RegisterCallback<PointerLeaveEvent>(_ => Preview(-1));
                    horses[colour, number] = horse;
                    Add(horse);
                }
            }
            RegisterCallback<GeometryChangedEvent>(_ => Settle());
        }

        /// <summary>Raised with the colour and number of a tapped horse.</summary>
        public event Action<int, int> OnHorseTapped;

        private float Cell => contentRect.width / Size;

        /// <summary>Puts every horse in its stable for a new game.</summary>
        /// <param name="yourColour">The colour to show at the bottom right.</param>
        /// <param name="showStars">False when the star squares mean nothing.</param>
        public void Set(IReadOnlyList<int> colours, int yourColour, int horseCount, bool showStars)
        {
            turns = (BottomRightColour - yourColour + HomeStretchBoard.Colours) % HomeStretchBoard.Colours;
            this.yourColour = yourColour;
            horsesEach = horseCount;
            hasStars = showStars;
            for (int colour = 0; colour < plays.Length; colour++) plays[colour] = false;
            foreach (int colour in colours) plays[colour] = true;
            for (int colour = 0; colour < plays.Length; colour++)
            {
                for (int number = 0; number < MaxHorses; number++)
                {
                    shown[colour, number] = HomeStretchBoard.Stable;
                    horses[colour, number].style.display = plays[colour] && number < horseCount ? DisplayStyle.Flex : DisplayStyle.None;
                    // Only yours carry the numbers of the horse bar.
                    horses[colour, number].Number = colour == yourColour ? number + 1 : 0;
                }
            }
            ShowChoices(0, null, null);
            MarkDirtyRepaint();
            Settle();
        }

        /// <summary>Moves a horse at once.</summary>
        public void SetStep(int colour, int number, int step)
        {
            shown[colour, number] = step;
            Settle();
        }

        /// <summary>Where a step is, in this element's own space.</summary>
        public Vector2 PointOf(int colour, int number, int step) => CentreOf(colour, number, step) * Cell;

        /// <summary>The size of one square.</summary>
        public float SquareSize => Cell;

        /// <summary>Shows a horse on its way between two steps.</summary>
        /// <param name="hop">How high it jumps, in squares.</param>
        /// <param name="turns">How often it turns over on the way, for a horse that is thrown out.</param>
        public void ShowMove(int colour, int number, int from, int to, float amount, float hop = 0.45f, float turns = 0f)
        {
            Horse horse = horses[colour, number];
            horse.BringToFront();
            Vector2 start = CentreOf(colour, number, from);
            Vector2 end = CentreOf(colour, number, to);
            float lift = 4f * amount * (1f - amount);
            Vector2 at = Vector2.Lerp(start, end, amount) - new Vector2(0f, lift * hop);
            horse.Set(at * Cell, Cell * OwnSquare);
            float tilt = turns == 0f ? Mathf.Clamp(end.x - start.x, -1f, 1f) * 9f * lift : amount * turns * 360f;
            horse.style.rotate = new Rotate(amount >= 1f ? 0f : tilt);
        }

        /// <summary>Lights up the horses that can move and shows where each would land. Null for none.</summary>
        public void ShowChoices(int colour, IReadOnlyList<int> numbers, Func<int, int> targetOf)
        {
            for (int other = 0; other < HomeStretchBoard.Colours; other++)
            {
                for (int number = 0; number < MaxHorses; number++) horses[other, number].IsLit = false;
            }
            choiceColour = colour;
            Preview(-1);
            targets.Clear();
            for (int i = 0; numbers != null && i < numbers.Count; i++)
            {
                horses[colour, numbers[i]].IsLit = true;
                horses[colour, numbers[i]].BringToFront();
                targets.Add((numbers[i], targetOf(numbers[i])));
            }
            PlaceGhosts();
        }

        public void Preview(int horse)
        {
            if (preview == horse) return;
            preview = horse;
            MarkDirtyRepaint();
        }

        private void PlaceGhosts()
        {
            int colour = choiceColour;
            for (int i = 0; i < ghosts.Length; i++)
            {
                bool used = i < targets.Count;
                ghosts[i].style.display = used ? DisplayStyle.Flex : DisplayStyle.None;
                if (!used) continue;
                Vector2 at = CentreOf(colour, targets[i].Number, targets[i].Step) * Cell;
                float size = Cell * 0.92f;
                ghosts[i].style.width = ghosts[i].style.height = size;
                ghosts[i].style.translate = new Translate(at.x - size * 0.5f, at.y - size * 0.5f);
                ghosts[i].style.borderTopColor = ghosts[i].style.borderBottomColor = ghosts[i].style.borderLeftColor = ghosts[i].style.borderRightColor = UiPalette.Seat(colour);
            }
        }

        // Horses on the same square stand next to each other, a little smaller.
        private void Settle()
        {
            if (float.IsNaN(Cell) || Cell <= 0f) return;
            order.Clear();
            for (int colour = 0; colour < HomeStretchBoard.Colours; colour++)
            {
                if (!plays[colour]) continue;
                for (int number = 0; number < horsesEach; number++)
                {
                    Vector2 at = CentreOf(colour, number, shown[colour, number]);
                    int here = 0, before = 0;
                    for (int other = 0; other < HomeStretchBoard.Colours; other++)
                    {
                        if (!plays[other]) continue;
                        for (int n = 0; n < horsesEach; n++)
                        {
                            if ((CentreOf(other, n, shown[other, n]) - at).sqrMagnitude > 0.01f) continue;
                            here++;
                            if (other < colour || (other == colour && n < number)) before++;
                        }
                    }
                    float size = shown[colour, number] == HomeStretchBoard.Stable ? InStable : here == 1 ? OwnSquare : here <= 4 ? 0.64f : 0.46f;
                    if (here > 1)
                    {
                        int across = here <= 4 ? 2 : 4;
                        int rows = (here + across - 1) / across;
                        at += new Vector2((before % across - (across - 1) * 0.5f) * 0.92f / across, (before / across - (rows - 1) * 0.5f) * (here == 2 ? 0f : 0.46f));
                    }
                    horses[colour, number].Set(at * Cell, Cell * size);
                    order.Add((at.y, horses[colour, number]));
                }
            }
            // The pieces are tall: the ones nearer to you stand in front.
            order.Sort((a, b) => a.Down.CompareTo(b.Down));
            foreach ((float _, Horse piece) in order) piece.BringToFront();
            PlaceNumbers();
            PlaceGhosts();
        }

        // The last stretch is climbed one number at a time in the Vietnamese rules.
        private void PlaceNumbers()
        {
            for (int colour = 0; colour < HomeStretchBoard.Colours; colour++)
            {
                for (int i = 0; i < numbers.GetLength(1); i++)
                {
                    Label number = numbers[colour, i];
                    number.style.display = hasStars ? DisplayStyle.None : DisplayStyle.Flex;
                    if (hasStars) continue;
                    Vector2 at = Middle(HomeStretchBoard.CellOf(colour, HomeStretchBoard.Gate + 1 + i));
                    number.style.width = number.style.height = Cell;
                    number.style.left = at.x - Cell * 0.5f;
                    number.style.top = at.y - Cell * 0.5f;
                    number.style.fontSize = Cell * 0.6f;
                }
            }
        }

        /// <summary>The middle of where a horse stands, in cells from the board's top left corner.</summary>
        private Vector2 CentreOf(int colour, int number, int step)
        {
            if (step != HomeStretchBoard.Stable)
            {
                (int x, int y) = HomeStretchBoard.CellOf(colour, step);
                return Turn(new Vector2(x + 0.5f, y + 0.5f));
            }
            float across = number % 2 == 0 ? 2f : 4f;
            float down = horsesEach <= 2 ? 3f : number < 2 ? 2f : 4f;
            // Turned with the board, but filled the same way round for every player.
            Vector2 corner = Turn(StableCentre(colour)) - Vector2.one * StableSize * 0.5f;
            return corner + new Vector2(across, down);
        }

        private static Vector2 StableCentre(int colour) => colour switch
        {
            0 => new Vector2(3f, 3f),
            1 => new Vector2(12f, 3f),
            2 => new Vector2(12f, 12f),
            _ => new Vector2(3f, 12f)
        };

        private Vector2 Turn(Vector2 point)
        {
            for (int i = 0; i < turns; i++) point = new Vector2(Size - point.y, point.x);
            return point;
        }

        // ---- Drawing the board itself ----

        private void Draw(MeshGenerationContext context)
        {
            float cell = Cell;
            if (cell <= 1f) return;
            Painter2D painter = context.painter2D;
            // A wooden frame round the board. It stands a little outside, so the squares keep their size.
            float frame = cell * 0.24f;
            var wood = new Rect(contentRect.x - frame, contentRect.y - frame, contentRect.width + frame * 2f, contentRect.height + frame * 2f);
            Paint.RoundedBox(painter, new Rect(wood.x, wood.y + cell * 0.14f, wood.width, wood.height), cell * 0.95f, UiPalette.WoodDark);
            Paint.RoundedBox(painter, wood, cell * 0.95f, UiPalette.Wood);
            Paint.RoundedBox(painter, contentRect, cell * 0.7f, UiPalette.CreamShade);

            for (int index = 0; index < HomeStretchBoard.TrackLength; index++) Square(painter, HomeStretchBoard.TrackCell(index), UiPalette.Cream);
            for (int colour = 0; colour < HomeStretchBoard.Colours; colour++)
            {
                Color paint = UiPalette.Seat(colour);
                if (!plays[colour]) paint = Color.Lerp(paint, UiPalette.CreamShade, 0.65f);
                DrawStable(painter, colour, paint);
                Square(painter, HomeStretchBoard.CellOf(colour, 0), paint);
                for (int step = HomeStretchBoard.Gate + 1; step < HomeStretchBoard.Home; step++) Square(painter, HomeStretchBoard.CellOf(colour, step), paint);
                DrawArrow(painter, colour);
                Vector2 gate = Middle(HomeStretchBoard.CellOf(colour, HomeStretchBoard.Gate));
                Vector2 inward = (Middle(HomeStretchBoard.CellOf(colour, HomeStretchBoard.Gate + 1)) - gate).normalized * cell * 0.26f;
                Vector2 side = new Vector2(-inward.y, inward.x);
                Paint.Shape(painter, paint, gate + inward, gate - inward * 0.7f + side, gate - inward * 0.7f - side);
                DrawHome(painter, colour, paint);
            }
            DrawMedal(painter);
            for (int index = 0; hasStars && index < HomeStretchBoard.TrackLength; index++)
            {
                if (HomeStretchBoard.IsStar(index)) Paint.Star(painter, Middle(HomeStretchBoard.TrackCell(index)), cell * 0.34f, UiPalette.Gold);
            }
            foreach (var target in targets)
            {
                if (target.Number != preview) continue;
                int from = shown[choiceColour, preview];
                for (int step = from + 1; step < target.Step; step++)
                {
                    Vector2 point = PointOf(choiceColour, preview, step);
                    Paint.Disc(painter, point, cell * 0.17f, UiPalette.WoodDark);
                    Paint.Disc(painter, point, cell * 0.11f, UiPalette.Gold);
                }
                Vector2 end = PointOf(choiceColour, preview, target.Step);
                Paint.Ring(painter, end, cell * 0.47f, cell * 0.12f, UiPalette.WoodDark);
                Paint.Ring(painter, end, cell * 0.47f, cell * 0.07f, UiPalette.Gold);
            }
        }

        private Vector2 Middle((int X, int Y) at) => Turn(new Vector2(at.X + 0.5f, at.Y + 0.5f)) * Cell;

        private void Square(Painter2D painter, (int X, int Y) at, Color colour)
        {
            float size = Cell * 0.92f;
            var box = new Rect(Middle(at) - Vector2.one * size * 0.5f, Vector2.one * size);
            Paint.RoundedBox(painter, new Rect(box.x, box.y + Cell * 0.05f, size, size), Cell * 0.18f, Color.Lerp(colour, UiPalette.WoodDark, 0.32f));
            Paint.RoundedBox(painter, new Rect(box.x, box.y, size, size * 0.96f), Cell * 0.18f, colour);
        }

        private void DrawStable(Painter2D painter, int colour, Color paint)
        {
            Vector2 centre = Turn(StableCentre(colour)) * Cell;
            float outer = Cell * 5.7f, inner = Cell * 4.3f;
            var yard = new Rect(centre - Vector2.one * outer * 0.5f, Vector2.one * outer);
            Paint.RoundedBox(painter, new Rect(yard.x, yard.y + Cell * 0.08f, outer, outer), Cell * 0.8f, Color.Lerp(paint, UiPalette.WoodDark, 0.4f));
            Paint.RoundedBox(painter, yard, Cell * 0.8f, paint);
            DrawFence(painter, centre, (outer + inner) * 0.25f, Color.Lerp(paint, UiPalette.Cream, 0.55f));
            var box = new Rect(centre - Vector2.one * inner * 0.5f, Vector2.one * inner);
            Paint.RoundedBox(painter, box, Cell * 0.7f, Color.Lerp(paint, UiPalette.WoodDark, 0.3f));
            Paint.RoundedBox(painter, new Rect(box.x, box.y + Cell * 0.09f, inner, inner - Cell * 0.09f), Cell * 0.7f, UiPalette.Cream);
            if (!plays[colour]) return;
            for (int number = 0; number < horsesEach; number++)
            {
                Vector2 at = CentreOf(colour, number, HomeStretchBoard.Stable) * Cell;
                Paint.Disc(painter, at, Cell * 0.8f, Color.Lerp(paint, UiPalette.Cream, 0.45f));
                Paint.Disc(painter, at, Cell * 0.68f, Color.Lerp(paint, UiPalette.Cream, 0.68f));
            }
        }

        // The rails of the paddock: short bars all the way round.
        private void DrawFence(Painter2D painter, Vector2 centre, float half, Color colour)
        {
            const int bars = 9;
            painter.strokeColor = colour;
            painter.lineWidth = Mathf.Max(1.5f, Cell * 0.11f);
            painter.lineCap = LineCap.Round;
            painter.BeginPath();
            float room = (half - Cell * 0.55f) * 2f;
            for (int side = 0; side < 4; side++)
            {
                Vector2 along = side % 2 == 0 ? Vector2.right : Vector2.up;
                Vector2 away = side switch { 0 => Vector2.down, 1 => Vector2.right, 2 => Vector2.up, _ => Vector2.left };
                for (int i = 0; i < bars; i++)
                {
                    Vector2 at = centre + away * half + along * ((i + 0.5f) / bars - 0.5f) * room;
                    painter.MoveTo(at - along * Cell * 0.13f);
                    painter.LineTo(at + along * Cell * 0.13f);
                }
            }
            painter.Stroke();
        }

        // The prize in the middle: a gold medal with a star.
        private void DrawMedal(Painter2D painter)
        {
            Vector2 middle = Vector2.one * Size * 0.5f * Cell;
            Paint.Disc(painter, middle + new Vector2(0f, Cell * 0.05f), Cell * 0.56f, UiPalette.GoldDark);
            Paint.Disc(painter, middle, Cell * 0.54f, UiPalette.Gold);
            Paint.Ring(painter, middle, Cell * 0.42f, Cell * 0.05f, UiPalette.GoldDark);
            Paint.Star(painter, middle, Cell * 0.32f, UiPalette.Cream);
        }

        // Points the way out of the stable.
        private void DrawArrow(Painter2D painter, int colour)
        {
            Vector2 at = Middle(HomeStretchBoard.CellOf(colour, 0));
            Vector2 forward = (Middle(HomeStretchBoard.CellOf(colour, 1)) - at).normalized * Cell * 0.26f;
            var side = new Vector2(-forward.y, forward.x);
            Paint.Shape(painter, UiPalette.Cream, at + forward, at - forward * 0.7f + side, at - forward * 0.7f - side);
        }

        private void DrawHome(Painter2D painter, int colour, Color paint)
        {
            Vector2 middle = Vector2.one * Size * 0.5f * Cell;
            Vector2 outward = (Middle(HomeStretchBoard.CellOf(colour, HomeStretchBoard.Home)) - middle).normalized * Cell * 1.46f;
            var side = new Vector2(-outward.y, outward.x);
            Paint.Shape(painter, paint, middle, middle + outward + side, middle + outward - side);
            Paint.Shape(painter, Color.Lerp(paint, Color.white, 0.18f), middle + outward * 0.24f, middle + outward * 0.88f + side * 0.64f, middle + outward * 0.88f - side * 0.64f);
        }

        /// <summary>One horse on the board. The element is a little bigger than the piece, so a finger finds it.</summary>
        private sealed class Horse : VisualElement
        {
            // How far under the middle of its square the horse's foot stands.
            private const float Foot = 0.4f;

            private const float SmallestNumber = 13f;

            private readonly HorseView piece;
            private readonly Label number = new Label { pickingMode = PickingMode.Ignore };

            public Horse(int colour)
            {
                AddToClassList("horse");
                piece = new HorseView(colour);
                piece.style.flexGrow = 1f;
                Add(piece);
                number.AddToClassList("horse__number");
                Add(number);
            }

            /// <summary>The number on the piece, or 0 for none.</summary>
            public int Number
            {
                set
                {
                    number.text = value.ToString();
                    number.style.display = value > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                }
            }

            public bool IsLit { set => piece.IsLit = value; }

            public void Set(Vector2 centre, float size)
            {
                float height = size * HorseView.Tall;
                style.width = size;
                style.height = height;
                number.style.fontSize = Mathf.Max(SmallestNumber, size * 0.42f);
                style.translate = new Translate(centre.x - size * 0.5f, centre.y + size * Foot - height);
                style.rotate = new Rotate(0f);
            }
        }
    }
}
