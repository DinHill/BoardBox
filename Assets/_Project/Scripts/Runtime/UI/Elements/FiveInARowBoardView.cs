using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>
    /// A sheet of chequered paper with hand-drawn marks. A mouse shows a faint mark and places it with one click. A finger
    /// or the arrow keys only choose a square, and a second tap or the Place button confirms it. Two fingers, or the
    /// wheel with Ctrl, zoom, and one finger moves the zoomed paper. <see cref="RowTouch"/> has the rules for taps.
    /// </summary>
    [UxmlElement]
    public sealed partial class FiveInARowBoardView : VisualElement
    {
        private const float MostZoom = 3f;
        private const float MouseDrag = 12f;
        private const float FingerDrag = 24f;
        private const float Border = 0.35f;
        private const float MarkSize = 0.3f;
        private const float MarkLine = 0.13f;
        private const int CirclePoints = 22;

        private const float EdgeLine = 0.12f;
        private static readonly Color Edge = new Color32(0x8F, 0xB4, 0xD8, 255);
        internal static readonly Color Tint = new Color32(0xDA, 0xE7, 0xF2, 255);
        private static readonly Color Paper = new Color32(0xFF, 0xFC, 0xF3, 255);
        private static readonly Color PaperEdge = new Color32(0xD9, 0xCF, 0xB8, 255);

        private readonly VisualElement sheet = new VisualElement { pickingMode = PickingMode.Ignore };
        private readonly VisualElement settled = new VisualElement { pickingMode = PickingMode.Ignore };
        private readonly VisualElement live = new VisualElement { pickingMode = PickingMode.Ignore };
        private readonly Dictionary<int, Vector2> fingers = new Dictionary<int, Vector2>();
        private readonly Color[] colours = { Color.red, Color.blue };
        private int[] marks = new int[0];
        private int size = 15;
        private int yourMark = -1;
        private int choice = -1;
        private int last = -1;
        private int drawing = -1;
        private float drawn = 1f;
        private int lineFrom = -1;
        private int lineTo = -1;
        private float lineDrawn;
        private float zoom = 1f;
        private Vector2 pan;
        private Vector2 downAt;
        private int choiceAtDown = -1;
        private int choiceBefore = -1;
        private float tappedAt = float.NegativeInfinity;
        private float sinceTap;
        private float pinchStart;
        private bool isDragging;
        private bool isPinching;
        private bool wasPinched;

        // Where the mouse is, to show the faint mark as soon as your turn starts.
        private Vector2? hover;

        // A click while the other player's mark is still being drawn counts as soon as your turn starts.
        private int early = -1;
        public bool AllowEarlyMove { get; set; } = true;
        private bool isEarlyMouse;

        public FiveInARowBoardView()
        {
            AddToClassList("row-board");
            foreach (VisualElement layer in new[] { sheet, settled, live }) layer.AddToClassList("table__layer");
            sheet.style.transformOrigin = new TransformOrigin(0f, 0f);
            sheet.generateVisualContent += DrawPaper;
            settled.generateVisualContent += DrawSettled;
            live.generateVisualContent += DrawLive;
            sheet.Add(settled);
            sheet.Add(live);
            Add(sheet);
            RegisterCallback<PointerDownEvent>(OnDown);
            RegisterCallback<PointerMoveEvent>(OnMove);
            RegisterCallback<PointerUpEvent>(OnUp);
            RegisterCallback<PointerCancelEvent>(cancelled => Forget(cancelled.pointerId));
            RegisterCallback<PointerCaptureOutEvent>(lost => Forget(lost.pointerId));
            RegisterCallback<PointerLeaveEvent>(left =>
            {
                if (left.pointerType != UnityEngine.UIElements.PointerType.mouse) return;
                hover = null;
                if (!IsConfirming) Choose(-1, false);
            });
            RegisterCallback<WheelEvent>(OnWheel);
            RegisterCallback<GeometryChangedEvent>(_ => SetZoom(1f, Vector2.zero));
        }

        /// <summary>Raised with the square when the player confirms it.</summary>
        public event Action<int> OnPlaced;

        /// <summary>Raised when another square is chosen, or none.</summary>
        public event Action OnChoice;

        /// <summary>Raised when the paper is zoomed in, or whole again.</summary>
        public event Action OnZoomed;

        /// <summary>The square that waits for a second tap, or -1.</summary>
        public int Aim => yourMark >= 0 && choice >= 0 && marks[choice] < 0 ? choice : -1;
        public int Choice => IsConfirming && choice >= 0 && marks[choice] < 0 ? choice : -1;

        /// <summary>True when the chosen square needs a second tap, Enter or the Place button.</summary>
        public bool IsConfirming { get; private set; }

        /// <summary>True while only a part of the paper is in view.</summary>
        public bool IsZoomed => zoom > 1.01f;

        /// <summary>The width of one square on the screen.</summary>
        public float SquareSize => Cell * zoom;

        private float Cell => contentRect.width / (size + Border * 2f);

        /// <summary>A clean sheet for two players.</summary>
        public void Begin(int squares, Color x, Color o)
        {
            size = squares;
            marks = new int[size * size];
            // Seat colours are made for dark cloth, so on paper they are a little darker.
            colours[0] = Color.Lerp(x, UiPalette.Ink, 0.22f);
            colours[1] = Color.Lerp(o, UiPalette.Ink, 0.22f);
            for (int i = 0; i < marks.Length; i++) marks[i] = -1;
            last = drawing = lineFrom = lineTo = -1;
            yourMark = early = -1;
            // A finger that was lost, for example under a dialog, must not turn the next tap into a pinch.
            fingers.Clear();
            isPinching = false;
            Choose(-1, false);
            ShowWhole();
            sheet.style.translate = StyleKeyword.Null;
            sheet.style.opacity = 1f;
            settled.MarkDirtyRepaint();
            sheet.MarkDirtyRepaint();
        }

        /// <summary>Lets you place this mark, or nothing with -1.</summary>
        public void SetTurn(int mark)
        {
            if (yourMark == mark) return;
            yourMark = mark;
            if (mark < 0)
            {
                Choose(-1, false);
                return;
            }
            int square = early;
            bool isEarly = square >= 0 && marks[square] < 0;
            early = -1;
            if (isEarly)
            {
                Choose(square, !isEarlyMouse);
                if (isEarlyMouse) Confirm();
            }
            else if (hover.HasValue) Choose(FreeSquareAt(hover.Value), false);
        }

        /// <summary>Zooms out until the whole paper is in view.</summary>
        public void ShowWhole() => SetZoom(1f, Vector2.zero);

        /// <param name="amount">How much of the mark is drawn, from 0 to 1.</param>
        public void ShowMark(int square, int mark, float amount)
        {
            if (drawing != square || marks[square] != mark)
            {
                marks[square] = mark;
                last = drawing = square;
                // Clicks from before this mark did not know about it.
                early = -1;
                Reveal(square);
                if (choice == square) Choose(-1, false);
                settled.MarkDirtyRepaint();
            }
            drawn = amount;
            live.MarkDirtyRepaint();
        }

        public void ShowLine(int from, int to, float amount)
        {
            // The whole line has to be seen, also by somebody who zoomed in.
            if (lineFrom != from && zoom > 1f) ShowWhole();
            lineFrom = from;
            lineTo = to;
            lineDrawn = Mathf.SmoothStep(0f, 1f, amount);
            live.MarkDirtyRepaint();
        }

        /// <summary>The old sheet slides away and a clean one comes in.</summary>
        /// <param name="clean">Called once in between, to start the next sheet.</param>
        public void ShowNextSheet(float amount, Action clean)
        {
            bool isOld = amount < 0.5f;
            if (!isOld && last >= 0) clean();
            float away = isOld ? -amount * 2f : (1f - amount) * 2f;
            if (IsZoomed) ShowWhole();
            sheet.style.translate = new Translate(away * contentRect.width, 0f);
            sheet.style.opacity = 1f - Mathf.Abs(away) * 0.7f;
        }

        /// <summary>The middle of a square, in this element's space.</summary>
        public Vector2 PointOf(int square) => pan + CentreOf(square) * zoom;

        /// <summary>Moves the chosen square with the keyboard or a gamepad.</summary>
        public void StepChoice(Vector2Int step)
        {
            if (yourMark < 0) return;
            int from = choice >= 0 ? choice : last >= 0 ? last : size * size / 2;
            int column = Mathf.Clamp(from % size + step.x, 0, size - 1);
            int row = Mathf.Clamp(from / size - step.y, 0, size - 1);
            Choose(row * size + column, true);
            Reveal(choice);
        }

        // On zoomed paper: moves it when a square lies outside the frame.
        private void Reveal(int square)
        {
            if (zoom <= 1f) return;
            Vector2 at = PointOf(square);
            float edge = SquareSize;
            if (at.x >= edge && at.y >= edge && at.x <= contentRect.width - edge && at.y <= contentRect.height - edge) return;
            SetZoom(zoom, contentRect.size * 0.5f - CentreOf(square) * zoom);
        }

        /// <summary>Places the chosen mark: the Place button and Enter.</summary>
        public void Confirm()
        {
            if (yourMark < 0 || choice < 0 || marks[choice] >= 0) return;
            int square = choice;
            Choose(-1, false);
            OnPlaced?.Invoke(square);
        }

        // ---- Fingers and mouse ----

        private void OnDown(PointerDownEvent down)
        {
            if (fingers.Count >= 2 || down.button > 0) return;
            this.CapturePointer(down.pointerId);
            fingers[down.pointerId] = down.localPosition;
            sinceTap = Time.unscaledTime - tappedAt;
            if (fingers.Count == 2)
            {
                // The start of a pinch, or the second tap of two quick thumbs.
                pinchStart = FingerDistance();
                choiceBefore = choiceAtDown;
                choiceAtDown = IsConfirming ? choice : -1;
                sinceTap = 0f;
                return;
            }
            wasPinched = isPinching = isDragging = false;
            downAt = down.localPosition;
            choiceAtDown = IsConfirming ? choice : -1;
            if (down.pointerType != UnityEngine.UIElements.PointerType.mouse && zoom <= 1f) Choose(FreeSquareAt(downAt), true);
        }

        private void OnMove(PointerMoveEvent move)
        {
            bool isMouse = move.pointerType == UnityEngine.UIElements.PointerType.mouse;
            Vector2 at = move.localPosition;
            if (isMouse) hover = at;
            if (!fingers.TryGetValue(move.pointerId, out Vector2 before))
            {
                if (isMouse) Choose(FreeSquareAt(at), false);
                return;
            }
            if (fingers.Count == 2)
            {
                if (isPinching) Pinch(move.pointerId, before, at);
                else
                {
                    fingers[move.pointerId] = at;
                    if (!RowTouch.IsPinch(pinchStart, FingerDistance())) return;
                    isPinching = wasPinched = true;
                    // The first finger of a pinch chose nothing.
                    Choose(choiceBefore, true);
                }
                return;
            }
            fingers[move.pointerId] = at;
            if (!isDragging && (at - downAt).magnitude > (isMouse ? MouseDrag : FingerDrag)) isDragging = true;
            if (!isDragging || wasPinched) return;
            if (zoom > 1f) SetZoom(zoom, pan + at - before);
            else Choose(FreeSquareAt(at), !isMouse);
        }

        private void OnUp(PointerUpEvent up)
        {
            if (!fingers.ContainsKey(up.pointerId)) return;
            bool isMouse = up.pointerType == UnityEngine.UIElements.PointerType.mouse;
            bool counts = fingers.Count == 1 && !wasPinched && !(isDragging && zoom > 1f);
            fingers.Remove(up.pointerId);
            this.ReleasePointer(up.pointerId);
            if (!counts) return;
            int square = SquareAt(up.localPosition);
            if (yourMark < 0)
            {
                if (!AllowEarlyMove) return;
                early = square;
                isEarlyMouse = isMouse;
                return;
            }
            // One click for a mouse; a finger has to tap twice.
            if (!isMouse && RowTouch.Confirms(choiceAtDown, square, size, SquareSize, sinceTap))
            {
                tappedAt = float.NegativeInfinity;
                Choose(choiceAtDown, true);
                Confirm();
                return;
            }
            tappedAt = Time.unscaledTime;
            Choose(FreeSquareAt(up.localPosition), !isMouse);
            if (isMouse) Confirm();
        }

        private void Forget(int pointer)
        {
            if (fingers.Remove(pointer)) wasPinched = true;
        }

        private float FingerDistance()
        {
            Vector2? first = null;
            foreach (Vector2 finger in fingers.Values)
            {
                if (first.HasValue) return (finger - first.Value).magnitude;
                first = finger;
            }
            return 0f;
        }

        private void Pinch(int pointer, Vector2 before, Vector2 now)
        {
            foreach (KeyValuePair<int, Vector2> finger in fingers)
            {
                if (finger.Key == pointer) continue;
                Vector2 other = finger.Value;
                float was = Mathf.Max(1f, (before - other).magnitude);
                float next = Mathf.Clamp(zoom * (now - other).magnitude / was, 1f, MostZoom);
                Vector2 middle = (before + other) * 0.5f;
                SetZoom(next, (now + other) * 0.5f - (middle - pan) * (next / zoom));
                break;
            }
            fingers[pointer] = now;
        }

        private void OnWheel(WheelEvent wheel)
        {
            float next = Mathf.Clamp(zoom * RowTouch.WheelFactor(wheel.delta.y, wheel.ctrlKey || wheel.commandKey), 1f, MostZoom);
            if (Mathf.Approximately(next, zoom)) return;
            Vector2 at = this.WorldToLocal(wheel.mousePosition);
            SetZoom(next, at - (at - pan) * (next / zoom));
            wheel.StopPropagation();
        }

        // The paper always fills the frame.
        private void SetZoom(float next, Vector2 offset)
        {
            bool wasZoomed = IsZoomed;
            zoom = next;
            Vector2 least = contentRect.size * (1f - zoom);
            pan = float.IsNaN(least.x) ? Vector2.zero : new Vector2(Mathf.Clamp(offset.x, least.x, 0f), Mathf.Clamp(offset.y, least.y, 0f));
            sheet.style.scale = new Scale(new Vector2(zoom, zoom));
            sheet.style.translate = new Translate(pan.x, pan.y);
            if (IsZoomed != wasZoomed) OnZoomed?.Invoke();
        }

        private int FreeSquareAt(Vector2 at)
        {
            int square = SquareAt(at);
            return square >= 0 && yourMark >= 0 && marks[square] < 0 ? square : -1;
        }

        private int SquareAt(Vector2 at)
        {
            Vector2 place = (at - pan) / zoom / Cell - Vector2.one * Border;
            int column = Mathf.FloorToInt(place.x);
            int row = Mathf.FloorToInt(place.y);
            return column < 0 || row < 0 || column >= size || row >= size ? -1 : row * size + column;
        }

        private void Choose(int square, bool needsConfirming)
        {
            needsConfirming &= square >= 0;
            if (choice == square && IsConfirming == needsConfirming) return;
            choice = square;
            IsConfirming = needsConfirming;
            live.MarkDirtyRepaint();
            OnChoice?.Invoke();
        }

        // ---- Drawing ----

        private Vector2 CentreOf(int square) => new Vector2(square % size + 0.5f + Border, square / size + 0.5f + Border) * Cell;

        private void DrawPaper(MeshGenerationContext context)
        {
            Rect box = sheet.contentRect;
            if (box.width < 2f) return;
            Painter2D painter = context.painter2D;
            Paint.RoundedBox(painter, box, box.width * 0.02f, PaperEdge);
            Paint.RoundedBox(painter, new Rect(box.x, box.y, box.width, box.height - box.width * 0.008f), box.width * 0.02f, Paper);
            float cell = Cell;
            float from = cell * Border;
            float wide = cell * EdgeLine;
            float across = size * cell;
            Paint.Box(painter, new Rect(from - wide, from - wide, across + wide * 2f, across + wide * 2f), Edge);
            Paint.Box(painter, new Rect(from, from, across, across), Paper);
            // Tinted squares instead of ruled lines: thin lines look light and heavy by turns when the picture is shown
            // smaller or zoomed. Their sides sit on whole screen dots.
            float dots = sheet.scaledPixelsPerPoint;
            for (int square = 0; square < size * size; square++)
            {
                if ((square % size + square / size) % 2 != 0) continue;
                float left = Snap(from + square % size * cell, dots);
                float top = Snap(from + square / size * cell, dots);
                float right = Snap(from + (square % size + 1) * cell, dots);
                float bottom = Snap(from + (square / size + 1) * cell, dots);
                Paint.Box(painter, Rect.MinMaxRect(left, top, right, bottom), Tint);
            }
        }

        private static float Snap(float at, float dots) => Mathf.Round(at * dots) / dots;

        private void DrawSettled(MeshGenerationContext context)
        {
            for (int square = 0; square < marks.Length; square++)
            {
                if (marks[square] >= 0 && square != drawing) DrawMark(context.painter2D, CentreOf(square), Cell, marks[square], colours[marks[square]], 1f, square);
            }
        }

        private void DrawLive(MeshGenerationContext context)
        {
            Painter2D painter = context.painter2D;
            float cell = Cell;
            if (last >= 0)
            {
                Color glow = UiPalette.Gold;
                glow.a = 0.35f;
                var square = new Rect(CentreOf(last) - Vector2.one * cell * 0.5f, Vector2.one * cell);
                Paint.Box(painter, square, glow);
                Paint.RoundedLine(painter, square, cell * 0.12f, cell * 0.08f, UiPalette.GoldDark);
            }
            if (drawing >= 0) DrawMark(painter, CentreOf(drawing), cell, marks[drawing], colours[marks[drawing]], drawn, drawing);
            if (choice >= 0 && yourMark >= 0)
            {
                Color faint = colours[yourMark];
                faint.a = IsConfirming ? 0.6f : 0.4f;
                if (IsConfirming)
                {
                    // Lines to both edges, because a finger covers the square itself.
                    Color guide = UiPalette.Gold;
                    guide.a = 0.28f;
                    float from = cell * Border;
                    Vector2 centre = CentreOf(choice);
                    Paint.Box(painter, new Rect(centre.x - cell * 0.5f, from, cell, size * cell), guide);
                    Paint.Box(painter, new Rect(from, centre.y - cell * 0.5f, size * cell, cell), guide);
                    Paint.RoundedLine(painter, new Rect(centre - Vector2.one * cell * 0.48f, Vector2.one * cell * 0.96f),
                        cell * 0.1f, cell * 0.08f, UiPalette.WoodDark);
                }
                DrawMark(painter, CentreOf(choice), cell, yourMark, faint, 1f, choice);
            }
            if (lineFrom >= 0 && lineDrawn > 0f) DrawLine(painter, cell);
        }

        private void DrawLine(Painter2D painter, float cell)
        {
            Vector2 from = CentreOf(lineFrom);
            Vector2 to = CentreOf(lineTo);
            Vector2 way = (to - from).normalized * cell * 0.45f;
            from -= way;
            to = Vector2.Lerp(from, to + way, lineDrawn);
            if (lineDrawn < 1f && !UiMotion.Reduced)
            {
                float flare = Mathf.Sin(lineDrawn * Mathf.PI);
                Paint.Disc(painter, to, cell * 0.36f * flare, new Color(1f, 0.8f, 0.25f, 0.45f));
                Paint.Disc(painter, to, cell * 0.22f * flare, UiPalette.Cream);
            }
            painter.lineCap = LineCap.Round;
            for (int i = 0; i < 2; i++)
            {
                painter.strokeColor = i == 0 ? UiPalette.Ink : UiPalette.Gold;
                painter.lineWidth = cell * (i == 0 ? 0.3f : 0.18f);
                painter.BeginPath();
                painter.MoveTo(from);
                painter.LineTo(to);
                painter.Stroke();
            }
        }

        /// <summary>One X or O as if drawn with a pen. The square's number decides how it leans.</summary>
        /// <param name="amount">How much of it is drawn, from 0 to 1.</param>
        public static void DrawMark(Painter2D painter, Vector2 centre, float cell, int mark, Color colour, float amount, int hand)
        {
            if (amount <= 0f) return;
            painter.strokeColor = colour;
            painter.lineWidth = cell * MarkLine;
            painter.lineCap = LineCap.Round;
            painter.lineJoin = LineJoin.Round;
            float reach = cell * MarkSize;
            if (mark == 0)
            {
                Stroke(painter, centre + Wobble(hand, 0, reach, -1f, -1f), centre + Wobble(hand, 1, reach, 1f, 1f), centre, amount * 2f);
                Stroke(painter, centre + Wobble(hand, 2, reach, 1f, -1f), centre + Wobble(hand, 3, reach, -1f, 1f), centre, amount * 2f - 1f);
                return;
            }
            // Round once and a little further, not quite where it began.
            float start = -100f + Noise(hand, 4) * 25f;
            float wide = reach * (1.02f + Noise(hand, 5) * 0.08f);
            float high = reach * (1.02f + Noise(hand, 6) * 0.08f);
            painter.BeginPath();
            int points = Mathf.Max(1, Mathf.RoundToInt(CirclePoints * amount));
            for (int i = 0; i <= points; i++)
            {
                float along = i / (float)CirclePoints;
                float angle = (start + along * 385f) * Mathf.Deg2Rad;
                float drift = 1f - along * 0.09f;
                Vector2 at = centre + new Vector2(Mathf.Cos(angle) * wide, Mathf.Sin(angle) * high) * drift;
                if (i == 0) painter.MoveTo(at);
                else painter.LineTo(at);
            }
            painter.Stroke();
        }

        private static void Stroke(Painter2D painter, Vector2 from, Vector2 to, Vector2 centre, float amount)
        {
            if (amount <= 0f) return;
            amount = Mathf.Min(1f, amount);
            painter.BeginPath();
            painter.MoveTo(from);
            // A slight bend, as a hand makes.
            Vector2 bend = new Vector2(from.y - to.y, to.x - from.x) * 0.05f;
            for (int i = 1; i <= 6; i++)
            {
                float along = i / 6f * amount;
                painter.LineTo(Vector2.Lerp(from, to, along) + bend * Mathf.Sin(along * Mathf.PI));
            }
            painter.Stroke();
        }

        private static Vector2 Wobble(int hand, int part, float reach, float x, float y) =>
            new Vector2(x + Noise(hand, part) * 0.16f, y + Noise(hand, part + 7) * 0.16f) * reach;

        // From -1 to 1, and always the same for the same square.
        private static float Noise(int hand, int part)
        {
            float wave = Mathf.Sin(hand * 12.9898f + part * 78.233f) * 43758.5453f;
            return (wave - Mathf.Floor(wave)) * 2f - 1f;
        }
    }
}
