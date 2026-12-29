using System.Collections.Generic;
using BaseGame.Core;
using BaseGame.Gameplay;
using BaseGame.Gameplay.Draft;
using BaseGame.Rules.HomeStretch;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>
    /// The Home Stretch table: the board, a plate at each corner, the horse bar and the die.
    /// <see cref="HomeStretchMatch"/> runs the game, <see cref="BoardLayout"/> decides where everything goes.
    /// </summary>
    public sealed class HomeStretchScreen : GameScreen
    {
        private const int MaxHorses = 4;
        private const float HopTime = 0.12f;

        private const float LeaveTime = 0.3f;
        private const float BackTime = 0.5f;
        private const float ThrownHop = 2.2f;
        private const float HitTime = 0.12f;
        private const float HomeTime = 0.35f;

        private readonly BoardLayout layout = new BoardLayout();
        private readonly Timeline timeline = new Timeline();
        private readonly HomeStretchBoardView board;
        private readonly EffectsLayer effects = new EffectsLayer();
        private readonly VisualElement area;
        private readonly VisualElement bar;
        private readonly VisualElement controls;
        private readonly DieView die, secondDie;
        private bool useSecond;
        private readonly List<int> selectedHorses = new List<int>();
        private readonly Label status;
        private readonly Button roll;
        private readonly HorseButton[] buttons = new HorseButton[MaxHorses];
        private readonly Label history = new Label { pickingMode = PickingMode.Ignore, enableRichText = false };
        private int historySeat = -1;
        private float historyLeft;
        private HomeStretchMatch match;
        private float endTimer;
        private bool isStale;

        public HomeStretchScreen(UIService ui, VisualElement root) : base(ui, root)
        {
            area = root.Q("area");
            board = root.Q<HomeStretchBoardView>("board");
            bar = root.Q("horse-bar");
            controls = root.Q("controls");
            die = root.Q<DieView>("die");
            secondDie = root.Q<DieView>("second-die");
            status = root.Q<Label>("status");
            roll = root.Q<Button>("roll");
            for (int i = 0; i < BoardLayout.Corners; i++)
            {
                var plate = new PlayerPlate("icon-horse-fill");
                plate.AddToClassList("plate--opponent");
                Plates.Add(plate);
                root.Q("plates").Add(plate);
            }
            for (int i = 0; i < MaxHorses; i++)
            {
                int horse = i;
                buttons[i] = new HorseButton(horse + 1, () => TapHorse(horse));
                buttons[i].RegisterCallback<PointerEnterEvent>(_ => board.Preview(horse));
                buttons[i].RegisterCallback<PointerLeaveEvent>(_ => board.Preview(-1));
                bar.Add(buttons[i]);
            }
            roll.clicked += Roll;
            die.pickingMode = PickingMode.Position;
            die.RegisterCallback<ClickEvent>(_ => TapDie(false));
            secondDie.pickingMode = PickingMode.Position;
            secondDie.RegisterCallback<ClickEvent>(_ => TapDie(true));
            area.Add(effects);
            history.AddToClassList("roll-history");
            area.Add(history);
            HideHistory();
            board.OnHorseTapped += (colour, horse) =>
            {
                if (match != null && You >= 0 && colour == match.Game.ColourOf(You)) TapHorse(horse);
            };
            area.RegisterCallback<GeometryChangedEvent>(_ => OnLayoutChanged());
        }

        /// <summary>The running game. Null before the first one.</summary>
        public HomeStretchMatch Match => match;

        private HomeStretchGame Game => match.Game;
        private HomeStretchState State => match.Game.State;
        private bool IsYourTurn => !timeline.IsBusy && !match.IsOver && State.Turn == You;

        public override void Begin(DraftRoom room, ulong seed)
        {
            List<bool> bots = TakeSeats(room);
            timeline.Clear();
            HideHistory();
            effects.Stop();
            die.Reset();
            secondDie.Reset();
            useSecond = false;
            endTimer = 0f;
            match = new HomeStretchMatch(HomeStretchMatch.ConfigFor(Ui.HomeStretchRules, room), bots, Ui.Timing, room.Speed, seed);
            secondDie.style.display = Game.Config.TwoDice ? DisplayStyle.Flex : DisplayStyle.None;
            match.OnMoved += ShowMove;
            Follow(match);

            var colours = new List<int>();
            for (int seat = 0; seat < Players.Count; seat++)
            {
                colours.Add(Game.ColourOf(seat));
                Plates[seat].Show(Players[seat], colours[seat]);
                int player = seat;
                Plates[seat].tooltip = "Show recent rolls";
                Plates[seat].SetTap(null, () => ToggleHistory(player));
            }
            board.Set(colours, colours[Near], Game.Config.Horses, !Game.Config.IsVietnamese);
            ShowHorses();
            for (int i = 0; i < MaxHorses; i++) buttons[i].style.display = i < Game.Config.Horses ? DisplayStyle.Flex : DisplayStyle.None;
            Refresh();
            OnLayoutChanged();
        }

        public override void Tick(float deltaTime)
        {
            if (historySeat >= 0 && (historyLeft -= deltaTime) <= 0f) HideHistory();
            timeline.Tick(deltaTime);
            if (timeline.IsBusy) return;
            if (isStale) Refresh();
            if (match.IsOver)
            {
                if (endTimer <= 0f) return;
                endTimer -= deltaTime;
                if (endTimer <= 0f) ShowResults();
                return;
            }
            match.Tick(deltaTime);
            // The next player only lights up when the last move has been shown.
            if (timeline.IsBusy || Ui.Current != ScreenId.HomeStretch) return;
            ShowLive(match.Decider, match.TimeLeft, match.SecondsLeft);
            if (Ui.IsBusy) return;
            if (GameInput.RollPressed) Roll();
            for (int i = 0; i < Game.Config.Horses; i++)
            {
                if (GameInput.ChoicePressed(i)) TapHorse(i);
            }
        }

        public override void AskAgain() => isStale = true;

        private void HideHistory()
        {
            historySeat = -1;
            history.style.display = DisplayStyle.None;
        }

        private void ToggleHistory(int seat)
        {
            if (seat == historySeat) { HideHistory(); return; }
            historySeat = seat;
            historyLeft = 5f;
            RefreshHistory();
            history.style.display = DisplayStyle.Flex;
            Rect plate = layout.Plates[CornerOf(seat)];
            Vector2 size = SizeOf(area);
            float width = Mathf.Min(252f, size.x);
            float top = plate.yMax + 4f;
            if (top + 40f > size.y) top = plate.yMin - 44f;
            Place(history, new Rect(Mathf.Clamp(plate.center.x - width / 2f, 0f, size.x - width), Mathf.Max(0f, top), width, 40f));
        }

        private void RefreshHistory()
        {
            if (historySeat < 0) return;
            IReadOnlyList<int> rolls = match.Rolls(historySeat);
            if (rolls.Count == 0) history.text = "No rolls yet";
            else if (!Game.Config.TwoDice) history.text = "Rolls   " + string.Join("  ", rolls);
            else
            {
                var pairs = new List<string>();
                foreach (int pair in rolls) pairs.Add(pair / 10 + "+" + pair % 10);
                history.text = string.Join("   ", pairs.GetRange(0, Mathf.Min(5, pairs.Count)));
                if (pairs.Count > 5) history.text += "\n" + string.Join("   ", pairs.GetRange(5, pairs.Count - 5));
            }
        }

        public override void OnLayoutChanged()
        {
            Vector2 size = SizeOf(area);
            if (size == Vector2.zero || match == null) return;
            HideHistory();
            bool compact = Ui.Fit.IsCompact;
            layout.Compute(size, compact, compact ? 28f : 36f);
            Place(board, layout.Board);
            // Beside the board the horses stand two by two.
            float barWidth = layout.IsStacked ? layout.Left.width : Mathf.Min(layout.Left.width, (compact ? 74f : 96f) * 2f);
            Place(bar, new Rect(layout.Left.center.x - barWidth * 0.5f, layout.Left.y, barWidth, layout.Left.height));
            Place(controls, layout.Right);
            bar.EnableInClassList("horse-bar--row", layout.IsStacked);
            controls.EnableInClassList("roll--row", layout.IsStacked);
            // Beside the board there is room for a big die.
            float words = compact ? 100f : 112f;
            float dieSize = compact ? 68f : 88f;
            if (!layout.IsStacked) dieSize = Mathf.Clamp(Mathf.Min(layout.Right.height - words, layout.Right.width * 0.6f), dieSize, 140f);
            if (Game.Config.TwoDice)
            {
                float available = layout.Right.width - (layout.IsStacked ? (compact ? 106f : 128f) : 16f);
                dieSize = Mathf.Min(dieSize, Mathf.Max(42f, (available - 10f) * 0.5f));
            }
            roll.style.width = Game.Config.TwoDice && layout.IsStacked ? new StyleLength(compact ? 94f : 112f) : StyleKeyword.Null;
            die.style.width = die.style.height = secondDie.style.width = secondDie.style.height = dieSize;
            for (int seat = 0; seat < Players.Count; seat++)
            {
                Place(Plates[seat], layout.Plates[CornerOf(seat)]);
                Plates[seat].SetAvatarSize(layout.Avatar);
            }
        }

        // Where they stand in a game that is running already.
        private void ShowHorses()
        {
            for (int seat = 0; seat < Players.Count; seat++)
            {
                for (int horse = 0; horse < Game.Config.Horses; horse++) board.SetStep(Game.ColourOf(seat), horse, State.Steps[seat, horse]);
            }
        }

        // Each plate sits next to its own stable. Yours is at the bottom right.
        private int CornerOf(int seat) => (Game.ColourOf(seat) - Game.ColourOf(Near) + BoardLayout.BottomRight + BoardLayout.Corners) % BoardLayout.Corners;

        // ---- Your moves ----

        private void TapDie(bool second)
        {
            if (match == null || timeline.IsBusy) return;
            if (State.Step == HomeStretchStep.Roll) { Roll(); return; }
            if (!IsYourTurn || !Game.CanUse(second)) return;
            useSecond = second;
            Refresh();
        }

        private void Roll()
        {
            if (match == null || match.IsOver) return;
            if (State.Turn != You) Nudge(status);
            else if (timeline.IsBusy) return;
            else if (Game.HasDieChoice) TapDie(!useSecond);
            else if (!match.Submit(new HomeStretchMove(You, HomeStretchAction.Roll))) Nudge(status);
        }

        private void TapHorse(int horse)
        {
            if (timeline.IsBusy || match.IsOver) return;
            if (State.Turn != You) Nudge(status);
            else if (State.Step == HomeStretchStep.Roll) Ui.Toast(UiText.RollFirst);
            else if (!match.Submit(new HomeStretchMove(You, useSecond ? HomeStretchAction.MoveSecond : HomeStretchAction.Move, horse)))
            {
                int face = State.Face(useSecond);
                HomeStretchBlock why = Game.WhyNot(You, horse, face);
                if (Game.Config.TwoDice && why == HomeStretchBlock.NeedsBonus)
                    Ui.Toast(Game.Config.IsVietnamese ? "Leave on doubles or 1 + 6" : "Use a 6 or doubles to leave");
                else Ui.Toast(UiText.HorseBlocked(why, face, State.Steps[You, horse], Game.Config.IsVietnamese));
            }
        }

        // ---- What happened on the table ----

        private void ShowMove()
        {
            ShowNothingToDo();
            foreach (HomeStretchEvent happened in Game.Events) AddMotion(happened);
            isStale = true;
            if (match.IsOver) endTimer = EndPause;
            if (!timeline.IsBusy) Refresh();
        }

        private void AddMotion(HomeStretchEvent happened)
        {
            int seat = happened.Seat;
            int colour = Game.ColourOf(seat);
            int horse = happened.Horse;
            switch (happened.Kind)
            {
                case HomeStretchEventKind.Rolled:
                    useSecond = false;
                    die.QueueRoll(timeline, happened.To, () => Sound(SoundId.Die, seat), () => Sound(SoundId.Step, seat),
                        Game.Config.TwoDice ? secondDie : null, happened.From);
                    timeline.Then(RefreshHistory);
                    break;
                case HomeStretchEventKind.Moved:
                    if (happened.From == HomeStretchBoard.Stable)
                    {
                        timeline.Add(LeaveTime, amount => board.ShowMove(colour, horse, HomeStretchBoard.Stable, happened.To, amount));
                        timeline.Then(() => Sound(SoundId.Step, seat));
                    }
                    for (int step = Mathf.Max(0, happened.From); step < happened.To && happened.From != HomeStretchBoard.Stable; step++)
                    {
                        int from = step;
                        timeline.Add(HopTime, amount => board.ShowMove(colour, horse, from, from + 1, amount));
                        timeline.Then(() => Sound(SoundId.Step, seat));
                    }
                    timeline.Then(() => board.SetStep(colour, horse, happened.To));
                    break;
                case HomeStretchEventKind.Captured:
                    timeline.Then(() =>
                    {
                        Sound(SoundId.Capture);
                        Plates[seat].Say(UiText.Captured);
                        Plates[seat].Shake();
                        Pop(colour, horse, happened.From, 1.5f, UiPalette.Seat(colour));
                    });
                    timeline.Add(HitTime, _ => { });
                    timeline.Add(BackTime, amount => board.ShowMove(colour, horse, happened.From, HomeStretchBoard.Stable, amount, ThrownHop, -1f));
                    timeline.Then(() => board.SetStep(colour, horse, HomeStretchBoard.Stable));
                    break;
                case HomeStretchEventKind.ReachedHome:
                    timeline.Then(() =>
                    {
                        Sound(SoundId.Home);
                        Plates[seat].Say(UiText.Home);
                        Pop(colour, horse, HomeStretchBoard.Home, 2.6f, UiPalette.Gold);
                    });
                    timeline.Add(HomeTime, _ => { });
                    break;
                case HomeStretchEventKind.NoMove:
                    timeline.Then(() =>
                    {
                        // Early on this happens on most rolls, so only your own is heard.
                        if (seat == You) Sound(SoundId.Refused, seat);
                        Plates[seat].Say(UiText.NoMove);
                    });
                    break;
                case HomeStretchEventKind.RollAgain:
                    timeline.Then(() =>
                    {
                        Plates[seat].Say(UiText.RollAgain);
                        ChimeAgain(seat);
                    });
                    break;
                case HomeStretchEventKind.TooManyBonus:
                    timeline.Then(() => Plates[seat].Say(UiText.ThreeInARow));
                    break;
            }
        }

        // A burst on the board, with a size in squares.
        private void Pop(int colour, int horse, int step, float squares, Color paint) =>
            effects.Pop(effects.WorldToLocal(board.LocalToWorld(board.PointOf(colour, horse, step))), board.SquareSize * squares, paint, UiPalette.Cream);

        private void ShowNothingToDo()
        {
            die.IsWaiting = secondDie.IsWaiting = false;
            die.Selected = secondDie.Selected = false;
            die.RemoveFromClassList("die--spent");
            secondDie.RemoveFromClassList("die--spent");
            board.ShowChoices(0, null, null);
            foreach (HorseButton button in buttons) button.EnableInClassList("horse-button--lit", false);
            roll.EnableInClassList("btn--off", true);
        }

        private void Refresh()
        {
            isStale = false;
            ShowNothingToDo();
            bool yours = IsYourTurn;
            bool picks = yours && State.Step == HomeStretchStep.Move;
            bool chooseDie = picks && Game.HasDieChoice;
            if (!chooseDie) useSecond = Game.UseSecond;
            bool movesItself = picks && !chooseDie && Game.Config.AutoMove && match.Choices.Count == 1;
            roll.text = chooseDie ? "Switch" : "Roll";
            roll.EnableInClassList("btn--off", !yours || (picks && !chooseDie));
            die.IsWaiting = yours && !picks;
            secondDie.IsWaiting = Game.Config.TwoDice && die.IsWaiting;
            if (State.Roll > 0) die.Value = State.Roll;
            if (State.SecondRoll > 0) secondDie.Value = State.SecondRoll;
            if (Game.Config.TwoDice && State.Step == HomeStretchStep.Move)
            {
                die.EnableInClassList("die--spent", !Game.CanUse(false));
                secondDie.EnableInClassList("die--spent", !Game.CanUse(true));
                if (picks) (useSecond ? secondDie : die).Selected = true;
            }
            status.text = match.IsOver ? string.Empty : picks && !movesItself ? UiText.PickHorse : yours ? UiText.YourTurn : UiText.TurnOf(Players[State.Turn].Name);
            for (int seat = 0; seat < Players.Count; seat++) Plates[seat].SetNumber(Game.HorsesDone(seat) + "/" + Game.Config.Horses);
            for (int i = 0; i < Game.Config.Horses; i++) buttons[i].Show(UiText.HorsePlace(State.Steps[Near, i]), Game.ColourOf(Near));
            if (!picks) return;
            int face = State.Face(useSecond);
            if (Game.Config.TwoDice) status.text = "Move " + face;
            Game.Choices(You, face, selectedHorses);
            board.ShowChoices(Game.ColourOf(You), selectedHorses, horse => Game.TargetOf(You, horse, face));
            foreach (int horse in selectedHorses) buttons[horse].EnableInClassList("horse-button--lit", true);
        }

        protected override void ShowResults()
        {
            var lines = new List<ResultLine>();
            for (int seat = 0; seat < Players.Count; seat++)
                lines.Add(new ResultLine(Players[seat], Game.PlaceOf(seat), Game.ColourOf(seat), UiText.RaceResult(Game.HorsesHome(seat), State.Captures[seat])));
            Ui.ShowResults(lines);
        }

        /// <summary>One of your horses in the bar: easier to hit than the piece on the board.</summary>
        private sealed class HorseButton : Button
        {
            private readonly HorseView icon = new HorseView();
            private readonly Label place = new Label { pickingMode = PickingMode.Ignore };

            public HorseButton(int number, System.Action tapped) : base(tapped)
            {
                var name = new Label(number.ToString()) { pickingMode = PickingMode.Ignore };
                name.AddToClassList("horse-button__number");
                RemoveFromClassList(ussClassName);
                AddToClassList("horse-button");
                icon.AddToClassList("horse-button__icon");
                place.AddToClassList("horse-button__place");
                Add(icon);
                Add(name);
                Add(place);
                focusable = false;
            }

            public void Show(string where, int colour)
            {
                place.text = where;
                icon.Colour = colour;
            }
        }
    }
}
