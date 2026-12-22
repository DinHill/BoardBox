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
        private const int BottomLeftColour = 3;
        private const float StableSize = 6f;

        private readonly Horse[,] horses = new Horse[HomeStretchBoard.Colours, MaxHorses];
        private readonly VisualElement[] ghosts = new VisualElement[MaxHorses];
        private readonly bool[] plays = new bool[HomeStretchBoard.Colours];
        private readonly int[,] shown = new int[HomeStretchBoard.Colours, MaxHorses];
        private int horsesEach = MaxHorses;
        private int turns;
        private bool hasStars;

        public HomeStretchBoardView()
        {
            AddToClassList("race-board");
            generateVisualContent += Draw;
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
        /// <param name="yourColour">The colour to show at the bottom left.</param>
        /// <param name="showStars">False when the star squares mean nothing.</param>
        public void Set(IReadOnlyList<int> colours, int yourColour, int horseCount, bool showStars)
        {
            turns = BottomLeftColour - yourColour;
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

        /// <summary>Shows a horse on its way between two steps.</summary>
        public void ShowMove(int colour, int number, int from, int to, float amount)
        {
            Horse horse = horses[colour, number];
            horse.BringToFront();
            Vector2 start = CentreOf(colour, number, from);
            Vector2 end = CentreOf(colour, number, to);
            Vector2 at = Vector2.Lerp(start, end, amount) - new Vector2(0f, Mathf.Sin(amount * Mathf.PI) * 0.45f);
            horse.Set(at * Cell, Cell * 1.05f);
        }

        /// <summary>Lights up the horses that can move and shows where each would land. Null for none.</summary>
        public void ShowChoices(int colour, IReadOnlyList<int> numbers, Func<int, int> targetOf)
        {
            for (int other = 0; other < HomeStretchBoard.Colours; other++)
            {
                for (int number = 0; number < MaxHorses; number++) horses[other, number].IsLit = false;
            }
            for (int i = 0; i < ghosts.Length; i++)
            {
                bool used = numbers != null && i < numbers.Count;
                ghosts[i].style.display = used ? DisplayStyle.Flex : DisplayStyle.None;
                if (!used) continue;
                horses[colour, numbers[i]].IsLit = true;
                horses[colour, numbers[i]].BringToFront();
                Vector2 at = CentreOf(colour, numbers[i], targetOf(numbers[i])) * Cell;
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
                    float size = here == 1 ? 1.05f : here <= 4 ? 0.66f : 0.46f;
                    if (here > 1)
                    {
                        int across = here <= 4 ? 2 : 4;
                        int rows = (here + across - 1) / across;
                        at += new Vector2((before % across - (across - 1) * 0.5f) * 0.92f / across, (before / across - (rows - 1) * 0.5f) * (here == 2 ? 0f : 0.46f));
                    }
                    horses[colour, number].Set(at * Cell, Cell * size);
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
                DrawHome(painter, colour, paint);
            }
            if (!hasStars) return;
            for (int index = 0; index < HomeStretchBoard.TrackLength; index++)
            {
                if (HomeStretchBoard.IsStar(index)) Paint.Star(painter, Middle(HomeStretchBoard.TrackCell(index)), cell * 0.34f, UiPalette.Gold);
            }
        }

        private Vector2 Middle((int X, int Y) at) => Turn(new Vector2(at.X + 0.5f, at.Y + 0.5f)) * Cell;

        private void Square(Painter2D painter, (int X, int Y) at, Color colour)
        {
            float size = Cell * 0.92f;
            Paint.RoundedBox(painter, new Rect(Middle(at) - Vector2.one * size * 0.5f, Vector2.one * size), Cell * 0.16f, colour);
        }

        private void DrawStable(Painter2D painter, int colour, Color paint)
        {
            Vector2 centre = Turn(StableCentre(colour)) * Cell;
            float outer = Cell * 5.7f, inner = Cell * 4.3f;
            Paint.RoundedBox(painter, new Rect(centre - Vector2.one * outer * 0.5f, Vector2.one * outer), Cell * 0.8f, paint);
            Paint.RoundedBox(painter, new Rect(centre - Vector2.one * inner * 0.5f, Vector2.one * inner), Cell * 0.7f, UiPalette.Cream);
            if (!plays[colour]) return;
            for (int number = 0; number < horsesEach; number++)
                Paint.Disc(painter, CentreOf(colour, number, HomeStretchBoard.Stable) * Cell, Cell * 0.72f, Color.Lerp(paint, UiPalette.Cream, 0.6f));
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
        }

        /// <summary>One horse: a round piece in its colour.</summary>
        private sealed class Horse : VisualElement
        {
            private readonly VisualElement icon = new VisualElement { pickingMode = PickingMode.Ignore };
            private readonly Color paint;
            private bool isLit;

            public Horse(int colour)
            {
                paint = UiPalette.Seat(colour);
                AddToClassList("horse");
                icon.AddToClassList("icon");
                icon.AddToClassList("icon-horse-fill");
                icon.AddToClassList("horse__icon");
                Add(icon);
                generateVisualContent += Draw;
            }

            public bool IsLit
            {
                set
                {
                    if (isLit == value) return;
                    isLit = value;
                    MarkDirtyRepaint();
                }
            }

            public void Set(Vector2 centre, float size)
            {
                style.width = style.height = size;
                style.translate = new Translate(centre.x - size * 0.5f, centre.y - size * 0.5f);
            }

            private void Draw(MeshGenerationContext context)
            {
                float radius = contentRect.width * 0.5f;
                if (radius <= 1f) return;
                Painter2D painter = context.painter2D;
                Vector2 centre = contentRect.center;
                Paint.Disc(painter, centre + new Vector2(0f, radius * 0.08f), radius * 0.92f, new Color(0f, 0f, 0f, 0.25f));
                Paint.Disc(painter, centre, radius * 0.92f, isLit ? UiPalette.Gold : UiPalette.Cream);
                if (isLit) Paint.Ring(painter, centre, radius * 0.94f, radius * 0.1f, UiPalette.Ink);
                Paint.Disc(painter, centre, radius * 0.72f, paint);
            }
        }
    }
}
