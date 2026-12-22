using System;
using System.Collections.Generic;
using BaseGame.Core;
using BaseGame.Gameplay;
using BaseGame.Gameplay.Draft;
using BaseGame.Rules.BillionStreet;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>
    /// The Billion Street table: the board with the dice in the middle, a plate at each corner, and the questions
    /// about buying and building. <see cref="BillionStreetMatch"/> runs the game, <see cref="BoardLayout"/>
    /// decides where everything goes.
    /// </summary>
    public sealed class BillionStreetScreen : GameScreen
    {
        private const float RollTime = 0.9f;
        private const float HopTime = 0.12f;
        private const float LongestWalk = 1.8f;
        private const float ReadTime = 0.6f;
        private const float CardTime = 1.6f;

        private readonly BoardLayout layout = new BoardLayout();
        private readonly Timeline timeline = new Timeline();
        private readonly StreetBoardView board;
        private readonly VisualElement area;
        private readonly VisualElement middle;
        private readonly VisualElement dice;
        private readonly VisualElement chance;
        private readonly VisualElement extras;
        private readonly VisualElement controls;
        private readonly DieView[] dies;
        private readonly Label round;
        private readonly Label line;
        private readonly Label chanceName;
        private readonly Label chanceText;
        private readonly Label keeps;
        private readonly Label status;
        private readonly Button extra;
        private readonly Button roll;
        private BillionStreetMatch match;
        private Action onExtra;
        private float endTimer;
        private bool isStale;
        private bool isTravelling;

        // The open question belongs to a move. An open tile card does not, and may stay.
        private bool isAsking;

        public BillionStreetScreen(UIService ui, VisualElement root) : base(ui, root)
        {
            area = root.Q("area");
            board = root.Q<StreetBoardView>("board");
            middle = root.Q("middle");
            dice = root.Q("dice");
            chance = root.Q("chance");
            extras = root.Q("extras");
            controls = root.Q("controls");
            dies = new[] { root.Q<DieView>("die-1"), root.Q<DieView>("die-2") };
            round = root.Q<Label>("round");
            line = root.Q<Label>("line");
            chanceName = root.Q<Label>("chance-name");
            chanceText = root.Q<Label>("chance-text");
            keeps = root.Q<Label>("keeps");
            status = root.Q<Label>("status");
            extra = root.Q<Button>("extra");
            roll = root.Q<Button>("roll");
            for (int i = 0; i < BoardLayout.Corners; i++)
            {
                var plate = new PlayerPlate(null);
                plate.AddToClassList("plate--opponent");
                Plates.Add(plate);
                root.Q("plates").Add(plate);
            }
            roll.clicked += Roll;
            extra.clicked += () => onExtra?.Invoke();
            board.OnTileTapped += TapTile;
            area.RegisterCallback<GeometryChangedEvent>(_ => OnLayoutChanged());
        }

        /// <summary>The running game. Null before the first one.</summary>
        public BillionStreetMatch Match => match;

        private BillionStreetGame Game => match.Game;
        private BillionStreetState State => match.Game.State;
        private bool IsYours => !timeline.IsBusy && !match.IsOver && match.Decider == You;

        public override void Begin(DraftRoom room, ulong seed)
        {
            List<bool> bots = TakeSeats(room);
            timeline.Clear();
            Ui.Prompt.Hide();
            endTimer = 0f;
            isTravelling = isAsking = false;
            match = new BillionStreetMatch(BillionStreetMatch.ConfigFor(Ui.BillionStreetRules, room), bots, Ui.Timing, room.Speed, seed);
            match.OnMoved += ShowMove;

            var colours = new List<int>();
            var avatars = new List<string>();
            for (int seat = 0; seat < Players.Count; seat++)
            {
                colours.Add(Players[seat].Seat);
                avatars.Add(Players[seat].Avatar);
                Plates[seat].Show(Players[seat], Players[seat].Seat);
                Plates[seat].EnableInClassList("plate--out", false);
            }
            board.Set(Game, colours, avatars);
            line.text = string.Empty;
            ShowCard(false);
            Refresh();
            OnLayoutChanged();
        }

        public override void Tick(float deltaTime)
        {
            match.CountTime(deltaTime);
            ShowRound();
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
            if (Ui.Current != ScreenId.BillionStreet) return;
            ShowLive(match.Decider, match.TimeLeft);
            if (!Ui.IsBusy && !Ui.Prompt.IsOpen && GameInput.RollPressed) Roll();
        }

        public override void OnLayoutChanged()
        {
            Vector2 size = SizeOf(area);
            if (size == Vector2.zero || match == null) return;
            bool compact = Ui.Fit.IsCompact;
            layout.Compute(size, compact, compact ? 48f : 64f);
            Place(board, layout.Board);
            float inset = layout.Board.width / StreetBoardView.Width * (StreetBoardView.Corner + 0.12f);
            Place(middle, new Rect(layout.Board.x + inset, layout.Board.y + inset, layout.Board.width - inset * 2f, layout.Board.height - inset * 2f));
            Place(extras, layout.Left);
            Place(controls, layout.Right);
            // Two players sit across from each other.
            int step = Players.Count == 2 ? 2 : 1;
            for (int seat = 0; seat < Players.Count; seat++)
            {
                Place(Plates[seat], layout.Plates[seat * step]);
                Plates[seat].SetAvatarSize(layout.Avatar);
            }
        }

        private string NameOf(int seat) => seat == You ? "You" : Players[seat].Name;

        private string TileName(int tile) => Game.Config.Tiles[tile].Name;

        // ---- Your moves ----

        private void Submit(StreetAction action, int value = 0)
        {
            isAsking = false;
            isTravelling = false;
            if (!match.Submit(new BillionStreetMove(You, action, value))) Refresh();
        }

        private void Roll()
        {
            if (IsYours && State.Step == StreetStep.Roll && !isTravelling) Submit(StreetAction.Roll);
        }

        private void TapTile(int tile)
        {
            if (match == null || match.IsOver) return;
            string name = TileName(tile);
            if (!CanPick(tile))
            {
                // Tapping any tile shows its card.
                isAsking = false;
                Ui.Prompt.Show(name, StreetText.TileLine(Game, tile, NameOf), null, null, StreetText.Close, content: CardOf(tile, State.Level[tile]));
                return;
            }
            isAsking = true;
            switch (State.Step)
            {
                case StreetStep.Festival:
                    int rent = Game.RentOf(tile, false) * Game.Config.FestivalMultiplier;
                    Ui.Prompt.Show(StreetText.HostTitle(name), StreetText.HostHint(rent), StreetText.Host, () => Submit(StreetAction.Host, tile), StreetText.Back,
                        content: CardOf(tile, State.Level[tile]));
                    break;
                case StreetStep.Raise: AskSale(tile); break;
                default:
                    StreetAction action = State.Step == StreetStep.FreeTicket ? StreetAction.GoTo : StreetAction.Travel;
                    Ui.Prompt.Show(StreetText.GoTitle(name), StreetText.TileLine(Game, tile, NameOf), StreetText.Go, () => Submit(action, tile), StreetText.Back,
                        content: CardOf(tile, State.Level[tile]));
                    break;
            }
        }

        private bool IsPicking => IsYours && (isTravelling || State.Step is StreetStep.Festival or StreetStep.FreeTicket or StreetStep.Raise);

        private bool CanPick(int tile)
        {
            if (!IsPicking) return false;
            return State.Step switch
            {
                StreetStep.Roll => Game.IsLegal(new BillionStreetMove(You, StreetAction.Travel, tile)),
                StreetStep.Festival => Game.IsLegal(new BillionStreetMove(You, StreetAction.Host, tile)),
                StreetStep.FreeTicket => Game.IsLegal(new BillionStreetMove(You, StreetAction.GoTo, tile)),
                _ => Game.IsLegal(new BillionStreetMove(You, StreetAction.SellProperty, tile))
            };
        }

        private void AskSale(int tile)
        {
            int level = State.Level[tile];
            var content = new VisualElement();
            content.Add(CardOf(tile, level));
            string sellBuilding = StreetText.SellBuilding(level == BillionStreetState.Landmark, Game.BuildingSale(tile));
            string sellAll = StreetText.SellAll(Game.PropertySale(tile));
            string text = StreetText.Short(State.Debts[0].Amount - State.Cash[You]);
            if (level == 0)
            {
                Ui.Prompt.Show(StreetText.SellTitle(TileName(tile)), text, sellAll, () => Submit(StreetAction.SellProperty, tile), StreetText.Back, content: content);
                return;
            }
            var all = new Button(() =>
            {
                Ui.Prompt.Hide();
                Submit(StreetAction.SellProperty, tile);
            }) { text = sellAll };
            all.AddToClassList("btn");
            all.AddToClassList("btn--secondary");
            all.AddToClassList("street__sell-all");
            content.Add(all);
            Ui.Prompt.Show(StreetText.SellTitle(TileName(tile)), text, sellBuilding, () => Submit(StreetAction.SellBuilding, tile), StreetText.Back, content: content);
        }

        private void AskToBuy()
        {
            int tile = Game.CurrentTile;
            int price = Game.Config.Tiles[tile].Price;
            int most = Game.Config.Tiles[tile].IsCity ? Mathf.Min(BillionStreetGame.MaxHouses, (State.Cash[You] - price) / Game.HouseCost(tile)) : 0;
            AskForHouses(StreetText.BuyTitle(TileName(tile)), tile, 0, most, houses => StreetText.Buy(price + houses * Game.HouseCost(tile)), StreetAction.Buy);
        }

        private void AskToBuild()
        {
            int tile = Game.CurrentTile;
            bool isLandmark = State.Level[tile] == BillionStreetGame.MaxHouses;
            AskForHouses(StreetText.BuildTitle(TileName(tile), isLandmark), tile, 1, Game.MostBuildings(You),
                count => StreetText.Build(count * (isLandmark ? Game.LandmarkCost(tile) : Game.HouseCost(tile))), StreetAction.Build);
        }

        // Buying and building: the tile's rents, how many houses, and what it costs together.
        private void AskForHouses(string title, int tile, int least, int most, Func<int, string> textFor, StreetAction action)
        {
            int count = least;
            int level = State.Level[tile];
            var content = new VisualElement();
            var card = CardOf(tile, level + count);
            content.Add(card);
            if (most > least)
            {
                var names = new List<string>();
                for (int houses = least; houses <= most; houses++) names.Add(houses == 0 ? StreetText.NoHouse : "+" + houses);
                var row = new VisualElement();
                row.AddToClassList("street__houses");
                var label = new Label(StreetText.Houses);
                label.AddToClassList("street__houses-label");
                var pills = new SegmentedChoice();
                pills.SetChoices(names, 0);
                pills.OnPicked += index =>
                {
                    count = least + index;
                    card.Highlight(level + count);
                    Ui.Prompt.SetPrimary(textFor(count));
                };
                row.Add(label);
                row.Add(pills);
                content.Add(row);
            }
            isAsking = true;
            Ui.Prompt.Show(title, StreetText.YouHave(State.Cash[You]), textFor(count), () => Submit(action, count), StreetText.Skip, content: content, onSecondary: () => Submit(StreetAction.Skip));
        }

        private void AskToBuyOut()
        {
            int tile = Game.CurrentTile;
            isAsking = true;
            Ui.Prompt.Show(StreetText.BuyOutTitle(TileName(tile), NameOf(State.Owner[tile])), StreetText.YouHave(State.Cash[You]), StreetText.Buy(Game.BuyoutPrice(tile)),
                () => Submit(StreetAction.BuyOut), StreetText.Skip, content: CardOf(tile, State.Level[tile]), onSecondary: () => Submit(StreetAction.Skip));
        }

        private StreetTileCard CardOf(int tile, int level) =>
            Game.Config.Tiles[tile].IsProperty ? new StreetTileCard(Game, tile, level) : null;

        // ---- What happened on the table ----

        private void ShowMove()
        {
            if (isAsking) Ui.Prompt.Hide();
            isAsking = false;
            ShowNothingToDo();
            foreach (StreetEvent happened in Game.Events) AddMotion(happened);
            isStale = true;
            match.Hold(timeline.Left);
            if (match.IsOver) endTimer = EndPause;
            if (!timeline.IsBusy) Refresh();
        }

        private void AddMotion(StreetEvent happened)
        {
            int seat = happened.Seat;
            string text = StreetText.Line(happened, Game.Config, NameOf);
            switch (happened.Kind)
            {
                case StreetEventKind.Rolled:
                    timeline.Then(() => ShowCard(false));
                    timeline.Add(RollTime, amount =>
                    {
                        dies[0].ShowRoll(amount, happened.Amount);
                        dies[1].ShowRoll(amount, happened.Other);
                    });
                    break;
                case StreetEventKind.Moved: AddWalk(happened); break;
                case StreetEventKind.Drew:
                    (string name, string effect) = StreetText.Card((StreetCardKind)happened.Amount, Game.Config);
                    timeline.Then(() =>
                    {
                        chanceName.text = name;
                        chanceText.text = effect;
                        ShowCard(true);
                    });
                    timeline.Add(CardTime, _ => { });
                    break;
            }
            if (text != null) timeline.Then(() => line.text = text);
            switch (happened.Kind)
            {
                case StreetEventKind.Salary:
                case StreetEventKind.Received:
                    Pop(seat, happened.Amount);
                    break;
                case StreetEventKind.Sold:
                    Pop(seat, happened.Amount);
                    timeline.Then(() => board.Refresh());
                    break;
                case StreetEventKind.Paid:
                    Pop(seat, -happened.Amount);
                    if (happened.Other >= 0) Pop(happened.Other, happened.Amount);
                    timeline.Add(ReadTime, _ => { });
                    break;
                case StreetEventKind.BoughtOut:
                    Pop(seat, -happened.Amount);
                    Pop(happened.Other, happened.Amount);
                    timeline.Then(() => board.Refresh());
                    timeline.Add(ReadTime, _ => { });
                    break;
                case StreetEventKind.Bought:
                case StreetEventKind.Built:
                case StreetEventKind.Festival:
                case StreetEventKind.Typhoon:
                case StreetEventKind.Bankrupt:
                    timeline.Then(() => board.Refresh());
                    timeline.Add(ReadTime * 0.5f, _ => { });
                    break;
                case StreetEventKind.ShieldUsed:
                case StreetEventKind.ThreeDoubles:
                case StreetEventKind.WentToIsland:
                case StreetEventKind.StayedOnIsland:
                    timeline.Add(ReadTime, _ => { });
                    break;
            }
        }

        private void AddWalk(StreetEvent happened)
        {
            int seat = happened.Seat;
            int steps = Mathf.Abs(happened.Amount);
            if (steps == 0) timeline.Add(ReadTime, amount => board.ShowMove(seat, happened.Other, happened.Tile, amount));
            float hop = steps == 0 ? 0f : Mathf.Min(HopTime, LongestWalk / steps);
            int direction = happened.Amount < 0 ? -1 : 1;
            for (int i = 0; i < steps; i++)
            {
                int from = Wrap(happened.Other + i * direction);
                int to = Wrap(from + direction);
                timeline.Add(hop, amount => board.ShowMove(seat, from, to, amount));
            }
            timeline.Then(() => board.SetPawn(seat, happened.Tile));
        }

        private int Wrap(int tile) => (tile + Game.TileCount) % Game.TileCount;

        private void Pop(int seat, int amount) => timeline.Then(() => Plates[seat].Say(StreetText.Change(amount)));

        // A drawn card lies on the dice until the next roll.
        private void ShowCard(bool isShown)
        {
            chance.style.display = isShown ? DisplayStyle.Flex : DisplayStyle.None;
            dice.style.display = isShown ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private void ShowRound()
        {
            string text = StreetText.Round(State.Round, Game.Config.RoundCap);
            if (match.ClockLeft >= 0f) text += "  " + StreetText.Clock(match.ClockLeft);
            if (round.text != text) round.text = text;
        }

        private void ShowNothingToDo()
        {
            roll.EnableInClassList("btn--off", true);
            SetExtra(null, null);
        }

        private void SetExtra(string text, Action tapped)
        {
            onExtra = tapped;
            extra.text = text;
            extra.style.visibility = text != null ? Visibility.Visible : Visibility.Hidden;
        }

        private void Refresh()
        {
            isStale = false;
            ShowNothingToDo();
            ShowRound();
            board.Refresh(IsPicking ? CanPick : (Func<int, bool>)null);
            for (int seat = 0; seat < Players.Count; seat++)
            {
                bool isOut = State.IsOut[seat];
                board.SetPawn(seat, State.Position[seat]);
                Plates[seat].EnableInClassList("plate--out", isOut);
                Plates[seat].SetNumber(isOut ? StreetText.Out : StreetText.Coins(State.Cash[seat]));
                Plates[seat].SetSecond(isOut ? string.Empty : StreetText.Total(Game.Assets(seat), State.Kept[seat].Count));
            }
            keeps.text = StreetText.Keeps(State.Kept[You].Contains(StreetCardKind.RentShield), State.Kept[You].Contains(StreetCardKind.FreeFerry));
            if (match.IsOver)
            {
                status.text = string.Empty;
                return;
            }
            if (!IsYours)
            {
                status.text = match.Decider == You ? string.Empty : UiText.TurnOf(Players[match.Decider].Name);
                return;
            }
            ShowDecision();
        }

        private void ShowDecision()
        {
            switch (State.Step)
            {
                case StreetStep.Roll: ShowRoll(); break;
                case StreetStep.Buy:
                    status.text = UiText.YourTurn;
                    AskToBuy();
                    break;
                case StreetStep.Build:
                    status.text = UiText.YourTurn;
                    AskToBuild();
                    break;
                case StreetStep.BuyOut:
                    status.text = UiText.YourTurn;
                    AskToBuyOut();
                    break;
                case StreetStep.Festival: status.text = StreetText.PickHost; break;
                case StreetStep.FreeTicket: status.text = StreetText.PickTile; break;
                case StreetStep.Raise:
                    status.text = StreetText.Raise(State.Debts[0].Amount - State.Cash[You]);
                    SetExtra(StreetText.SellForMe, () => Submit(StreetAction.SellForMe));
                    break;
            }
        }

        private void ShowRoll()
        {
            if (isTravelling)
            {
                status.text = StreetText.PickTile;
                SetExtra(StreetText.Back, () => SetTravelling(false));
                return;
            }
            roll.EnableInClassList("btn--off", false);
            status.text = State.IsOnIsland[You] ? StreetText.Island : UiText.YourTurn;
            if (Game.IsLegal(new BillionStreetMove(You, StreetAction.UseFerry))) SetExtra(StreetText.UseFerry, () => Submit(StreetAction.UseFerry));
            else if (Game.IsLegal(new BillionStreetMove(You, StreetAction.PayIsland))) SetExtra(StreetText.Pay(Game.Config.IslandFee), () => Submit(StreetAction.PayIsland));
            else if (State.CanTravel[You] && State.Cash[You] >= Game.Config.TravelFee) SetExtra(StreetText.Travel(Game.Config.TravelFee), () => SetTravelling(true));
        }

        private void SetTravelling(bool isOn)
        {
            if (!IsYours) return;
            isTravelling = isOn;
            Refresh();
        }

        private void ShowResults()
        {
            var lines = new List<ResultLine>();
            for (int seat = 0; seat < Players.Count; seat++) lines.Add(new ResultLine(Players[seat], Game.PlaceOf(seat), Players[seat].Seat, StreetText.Result(Game, seat)));
            Ui.ShowResults(lines);
        }
    }
}
