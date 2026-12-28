using System.Collections.Generic;
using BaseGame.Core;
using BaseGame.Gameplay;
using BaseGame.Gameplay.Draft;
using BaseGame.Rules.FiveInARow;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>
    /// The Five in a Row table: a sheet of paper, the two players, and everyone who waits. <see cref="FiveInARowMatch"/>
    /// runs the match, <see cref="RowLayout"/> decides where everything goes.
    /// </summary>
    public sealed class FiveInARowScreen : GameScreen
    {
        private const int MaxPlayers = 8;
        private const float MarkTime = 0.24f;
        private const float LineTime = 0.5f;
        private const float SheetTime = 0.55f;
        private const float WholeGap = 8f;

        // The last paper stays a little longer than other tables: the line is worth a look.
        private const float LastLook = 2.6f;

        private readonly RowLayout layout = new RowLayout();
        private readonly Timeline timeline = new Timeline();
        private readonly EffectsLayer effects = new EffectsLayer();
        // One per place at the table, so not in seat order.
        private readonly List<MarkBadge> badges = new List<MarkBadge>();
        private readonly FiveInARowBoardView board;
        private readonly VisualElement area;
        private readonly VisualElement controls;
        private readonly Label queueTitle;
        private readonly Label status;
        private readonly Button place;
        private readonly Button whole;
        private readonly VisualElement sides;
        private readonly Button addPair;
        private FiveInARowMatch match;
        private float endTimer;
        private bool isStale;

        public FiveInARowScreen(UIService ui, VisualElement root) : base(ui, root)
        {
            area = root.Q("area");
            board = root.Q<FiveInARowBoardView>("board");
            controls = root.Q("controls");
            queueTitle = root.Q<Label>("queue-title");
            status = root.Q<Label>("status");
            place = root.Q<Button>("place");
            whole = root.Q<Button>("whole");
            sides = root.Q("sides");
            addPair = sides.Q<Button>("add-pair");
            sides.Q<Button>("take-x").clicked += () => ChooseSide(FiveInARowGame.TakeX);
            sides.Q<Button>("take-o").clicked += () => ChooseSide(FiveInARowGame.TakeO);
            addPair.clicked += () => ChooseSide(FiveInARowGame.AddPair);
            for (int i = 0; i < MaxPlayers; i++)
            {
                var plate = new PlayerPlate("icon-trophy");
                plate.AddToClassList("plate--opponent");
                var badge = new MarkBadge();
                plate.Portrait.Add(badge);
                badges.Add(badge);
                Plates.Add(plate);
                root.Q("plates").Add(plate);
            }
            queueTitle.text = UiText.NextUp;
            place.clicked += board.Confirm;
            board.OnPlaced += square =>
            {
                if (You >= 0) match.Submit(You, square);
            };
            board.OnChoice += RefreshChoice;
            whole.clicked += board.ShowWhole;
            whole.style.display = DisplayStyle.None;
            board.OnZoomed += () => whole.style.display = board.IsZoomed ? DisplayStyle.Flex : DisplayStyle.None;
            area.Add(effects);
            area.RegisterCallback<GeometryChangedEvent>(_ => OnLayoutChanged());
        }

        /// <summary>The running match. Null before the first one.</summary>
        public FiveInARowMatch Match => match;

        private FiveInARowGame Game => match.Game;
        private FiveInARowState State => match.Game.State;
        private bool IsYourTurn => !timeline.IsBusy && State.Step == FiveInARowStep.Play && Game.Decider == You;

        public override void Begin(DraftRoom room, ulong seed)
        {
            List<bool> bots = TakeSeats(room);
            timeline.Clear();
            effects.Stop();
            endTimer = 0f;
            match = new FiveInARowMatch(FiveInARowMatch.ConfigFor(Ui.FiveInARowRules, room), bots, Ui.Timing, room.Speed, seed, soloPractice: Online == null);
            match.AimedSquare = seat => seat == You && IsYourTurn && !Ui.IsBusy ? board.Aim : -1;
            match.OnMoved += ShowMove;
            Follow(match);
            for (int seat = 0; seat < Players.Count; seat++) Plates[seat].Show(Players[seat], Players[seat].Seat);
            NewSheet();
            ShowMarks();
            Refresh();
        }

        // What is on the paper of a game that is running already.
        private void ShowMarks()
        {
            for (int square = 0; square < State.Board.Squares; square++)
            {
                if (State.Board[square] != FiveInARowBoard.Empty && square != State.LastSquare) board.ShowMark(square, State.Board[square], 1f);
            }
            if (State.LastSquare >= 0) board.ShowMark(State.LastSquare, State.Board[State.LastSquare], 1f);
            if (State.LineFrom >= 0) board.ShowLine(State.LineFrom, State.LineTo, 1f);
        }

        public override void Tick(float deltaTime)
        {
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
            // The next player only lights up when the last mark has been drawn.
            if (timeline.IsBusy) return;
            ShowLive(State.Step == FiveInARowStep.Play ? match.Decider : -1, match.TimeLeft, match.SecondsLeft);
            if (Ui.IsBusy || !IsYourTurn || Game.Choosing) return;
            Vector2Int step = GameInput.StepPressed;
            if (step != Vector2Int.zero) board.StepChoice(step);
            if (GameInput.ConfirmPressed) board.Confirm();
        }

        public override bool UsesArrows => true;

        public override void AskAgain() => isStale = true;

        public override void OnLayoutChanged()
        {
            Vector2 size = SizeOf(area);
            if (size == Vector2.zero || match == null) return;
            bool compact = Ui.Fit.IsCompact;
            layout.Compute(size, compact, compact ? 28f : 36f, State.Queue.Count);
            Place(board, layout.Board);
            Place(sides, layout.Controls);
            // Over the corner of the paper, so nobody who zoomed in by accident is stuck there.
            whole.style.top = layout.Board.y + WholeGap;
            whole.style.right = size.x - layout.Board.xMax + WholeGap;
            Place(controls, layout.Controls);
            Place(queueTitle, layout.QueueTitle);
            queueTitle.style.display = State.Queue.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            // You sit at the bottom while you play.
            int near = State.Playing[1] == You ? You : State.Playing[0];
            Seat(near, layout.Near, layout.Avatar, false);
            Seat(State.Playing[0] == near ? State.Playing[1] : State.Playing[0], layout.Far, layout.Avatar, false);
            for (int i = 0; i < State.Queue.Count; i++) Seat(State.Queue[i], layout.Queue[i], layout.QueueAvatar, layout.IsStacked);
            for (int seat = 0; seat < Players.Count; seat++) Plates[seat].EnableInClassList("plate--waiting", Game.MarkOf(seat) < 0 && State.Wins[seat] == 0);
        }

        private void Seat(int seat, Rect rect, float avatar, bool isBare)
        {
            Place(Plates[seat], rect);
            Plates[seat].SetAvatarSize(avatar);
            Plates[seat].EnableInClassList("plate--bare", isBare);
        }

        private void NewSheet()
        {
            board.Begin(Game.Config.Size, ColourOf(State.Playing[0]), ColourOf(State.Playing[1]));
            for (int seat = 0; seat < Players.Count; seat++)
                badges[PlaceOf(seat)].Show(State.Opening == OpeningStage.Normal ? Game.MarkOf(seat) : -1, ColourOf(seat));
            OnLayoutChanged();
        }

        private Color ColourOf(int seat) => UiPalette.Seat(Players[seat].Seat);

        // ---- What happened on the table ----

        private void ShowMove()
        {
            board.SetTurn(-1);
            foreach (FiveInARowEvent happened in Game.Events) AddMotion(happened);
            isStale = true;
            if (match.IsOver) endTimer = LastLook;
            if (!timeline.IsBusy) Refresh();
        }

        private void AddMotion(FiveInARowEvent happened)
        {
            int seat = happened.Seat;
            switch (happened.Kind)
            {
                case FiveInARowEventKind.Placed:
                    int mark = State.Board[happened.Square];
                    timeline.Then(() => Sound(SoundId.Mark, seat));
                    timeline.Add(MarkTime, amount => board.ShowMark(happened.Square, mark, amount));
                    break;
                case FiveInARowEventKind.SidesChosen:
                    NewSheet();
                    ShowMarks();
                    break;
                case FiveInARowEventKind.Won:
                    int from = State.LineFrom;
                    int to = State.LineTo;
                    timeline.Then(() => Sound(SoundId.Line));
                    timeline.Add(LineTime, amount => board.ShowLine(from, to, amount));
                    timeline.Then(() =>
                    {
                        Sound(SoundId.Home);
                        Plates[seat].Say(UiText.FiveShout);
                        Vector2 middle = (board.PointOf(from) + board.PointOf(to)) * 0.5f;
                        effects.Pop(effects.WorldToLocal(board.LocalToWorld(middle)), layout.Board.width * 0.22f, UiPalette.Gold, ColourOf(seat));
                    });
                    break;
                case FiveInARowEventKind.Drawn:
                    timeline.Then(() =>
                    {
                        Sound(SoundId.Refused);
                        Ui.Toast(UiText.RowDrawWhy);
                    });
                    break;
                case FiveInARowEventKind.NextGame:
                    timeline.Then(() => Sound(SoundId.CardDraw));
                    timeline.Add(SheetTime, amount => board.ShowNextSheet(amount, NewSheet));
                    break;
            }
        }

        private void ChooseSide(int action)
        {
            if (IsYourTurn && Game.Choosing && !Ui.IsBusy) match.Submit(You, action);
        }

        private void Refresh()
        {
            isStale = false;
            for (int seat = 0; seat < Players.Count; seat++) Plates[seat].SetNumber(State.Wins[seat] + "/" + Game.Config.WinsNeeded);
            bool picking = IsYourTurn && Game.Choosing;
            controls.style.display = picking ? DisplayStyle.None : DisplayStyle.Flex;
            sides.style.display = picking ? DisplayStyle.Flex : DisplayStyle.None;
            board.AllowEarlyMove = !Game.Choosing;
            addPair.style.display = State.Opening == OpeningStage.SecondChooses ? DisplayStyle.Flex : DisplayStyle.None;
            board.SetTurn(IsYourTurn && !Game.Choosing ? State.Turn : -1);
            RefreshChoice();
        }

        private void RefreshChoice()
        {
            if (match == null) return;
            bool canPlace = IsYourTurn && board.Choice >= 0;
            place.style.visibility = canPlace ? Visibility.Visible : Visibility.Hidden;
            if (canPlace)
            {
                int size = Game.Config.Size;
                place.text = "Place " + (char)('A' + board.Choice % size) + (board.Choice / size + 1);
            }
            status.text = canPlace ? UiText.TapAgain : StatusLine();
            status.EnableInClassList("table__turn--yours", IsYourTurn);
        }

        private string StatusLine()
        {
            if (State.Step != FiveInARowStep.Play)
                return State.GameWinner == FiveInARowState.None ? UiText.RowDraw : UiText.GameWon(Players[State.GameWinner].Name, State.GameWinner == You);
            if (Game.Decider == You)
            {
                if (Game.Choosing) return "Choose your side";
                if (State.Opening != OpeningStage.Normal) return State.Turn == 0 ? "Place X" : "Place O";
                return UiText.YourTurn;
            }
            int waiting = State.Queue.IndexOf(You);
            return waiting < 0 ? UiText.TurnOf(Players[Game.Decider].Name) : UiText.QueuePlace(waiting);
        }

        protected override void ShowResults()
        {
            var lines = new List<ResultLine>();
            for (int seat = 0; seat < Players.Count; seat++)
                lines.Add(new ResultLine(Players[seat], Game.PlaceOf(seat), Players[seat].Seat, UiText.GamesWon(State.Wins[seat])));
            Ui.ShowResults(lines);
        }
    }
}
