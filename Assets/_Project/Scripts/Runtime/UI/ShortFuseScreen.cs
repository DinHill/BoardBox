using System;
using System.Collections.Generic;
using BaseGame.Core;
using BaseGame.Gameplay;
using BaseGame.Gameplay.Draft;
using BaseGame.Rules.ShortFuse;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>
    /// The Short Fuse table: opponents, deck and pile inside a burning fuse, your hand, and the moment of truth when a
    /// Firecracker turns up. <see cref="ShortFuseMatch"/> runs the game, <see cref="TableLayout"/> decides where everything goes.
    /// </summary>
    public sealed class ShortFuseScreen : GameScreen
    {
        private enum Question { None, Peek, Hide }

        private const int MaxPlayers = ShortFuseGame.MaxPlayers;
        private const int PreparedCards = 16;
        private const int LayoutFrames = 2;
        private const float DealStart = 0.2f;
        private const float DealStep = 0.04f;
        private const float DealEnd = 0.45f;
        private const float TightPlate = 165f;
        private const float PeekCard = 180f;
        private const float RopeRoom = 14f;

        // A Firecracker lies open this long before anyone knows how it ends, and the end stays this long.
        private const float Suspense = 1.3f;
        private const float AfterSuspense = 0.9f;
        private const float DeckShakeSeconds = 0.5f;
        private const float TipGap = 10f;

        // Somebody with two turns has to mean the second draw: a double tap takes only one card.
        private const float DrawPause = 0.6f;

        private static readonly float[] Leans = { 2f, -5f, 6f, -2f, 4f, -7f, 0f, -4f };

        private readonly TableLayout layout = new TableLayout();
        private readonly HandView<FuseCard, FuseCardView> hand;
        private readonly CardFlights<FuseCard, FuseCardView> flights;
        private readonly EffectsLayer effects = new EffectsLayer();
        private readonly ShoutLabel shout = new ShoutLabel();
        private readonly int[] arriving = new int[MaxPlayers];
        private readonly VisualElement area;
        private readonly VisualElement deck;
        private readonly VisualElement pile;
        private readonly VisualElement badge;
        private readonly VisualElement turnPlace;
        private readonly VisualElement yourPlace;
        private readonly VisualElement actions;
        private readonly VisualElement leftProp;
        private readonly VisualElement rightProp;
        private readonly VisualElement handPlace;
        private readonly VisualElement flightLayer;
        private readonly VisualElement tip = new VisualElement { pickingMode = PickingMode.Ignore };
        private readonly Label tipName = new Label { pickingMode = PickingMode.Ignore };
        private readonly Label tipText = new Label { pickingMode = PickingMode.Ignore };
        private readonly FuseRope rope;
        private readonly DeckStack stack;
        private readonly FuseCardView deckCard = new FuseCardView();
        private readonly FuseCardView pileUnder = new FuseCardView();
        private readonly FuseCardView pileTop = new FuseCardView();
        private readonly FuseCardView stage = new FuseCardView { pickingMode = PickingMode.Ignore };
        private readonly Label deckCount;
        private readonly Label firecrackers;
        private readonly Label turn;
        private readonly Button noWay;
        private readonly Button draw;
        private readonly VisualElement peek = new VisualElement();
        private readonly VisualElement hide = new VisualElement();
        private readonly SliderInt depth = new SliderInt(0, 1);
        private readonly Label depthText = new Label();
        private ShortFuseMatch match;
        private Question asked;
        private bool isPeeking;
        private bool needsDeal;
        private int layoutFrames;
        private float dealLeft;
        private float stageLeft;
        private float stageRest;
        private Action stageEnds;
        private float deckShake;
        private float endTimer;
        private int lean;
        private int pointed = -1;
        private int selected = -1;
        private readonly List<FuseCard> noCards = new List<FuseCard>();
        private bool isAiming;
        private int shownCards;
        private CardSpot from;
        private CardSpot fromSecond;
        private float drawWait;
        private bool wasGiving;
        private bool wasWindow;
        private int shownWindow;

        public ShortFuseScreen(UIService ui, VisualElement root) : base(ui, root)
        {
            area = root.Q("area");
            deck = root.Q("deck");
            pile = root.Q("pile");
            badge = root.Q("badge");
            turnPlace = root.Q("turn-place");
            yourPlace = root.Q("you");
            actions = root.Q("actions");
            leftProp = root.Q("left-prop");
            rightProp = root.Q("right-prop");
            handPlace = root.Q("hand");
            flightLayer = root.Q("flights");
            rope = root.Q<FuseRope>("rope");
            stack = root.Q<DeckStack>("deck-stack");
            deckCount = root.Q<Label>("deck-count");
            firecrackers = root.Q<Label>("firecrackers");
            turn = root.Q<Label>("turn");
            noWay = root.Q<Button>("no-way");
            draw = root.Q<Button>("draw");

            deck.Insert(deck.IndexOf(stack) + 1, deckCard);
            deck.RegisterCallback<ClickEvent>(_ => DrawCard());
            VisualElement pileCards = root.Q("pile-cards");
            pileUnder.AddToClassList("table__pile-under");
            pileTop.AddToClassList("table__pile-top");
            pileCards.Add(pileUnder);
            pileCards.Add(pileTop);

            // Everything that appears during a game is made here, once.
            Plates.Add(new PlayerPlate("icon-cards-three-fill"));
            yourPlace.Add(Plates[0]);
            VisualElement opponents = root.Q("opponents");
            for (int place = 1; place < MaxPlayers; place++)
            {
                var plate = new PlayerPlate("icon-cards-three-fill", hasFan: true);
                plate.AddToClassList("plate--opponent");
                Plates.Add(plate);
                opponents.Add(plate);
            }
            hand = new HandView<FuseCard, FuseCardView>(handPlace, layout, PreparedCards);
            hand.OnChosen += Choose;
            hand.OnPointedAt += PointAt;
            flights = new CardFlights<FuseCard, FuseCardView>(flightLayer);
            stage.AddToClassList("card--flying");
            stage.style.display = DisplayStyle.None;
            flightLayer.Add(stage);
            flightLayer.Add(effects);
            tip.AddToClassList("fuse-tip");
            tipName.AddToClassList("fuse-tip__name");
            tipText.AddToClassList("fuse-tip__text");
            tip.Add(tipName);
            tip.Add(tipText);
            flightLayer.Add(tip);
            flightLayer.Add(shout);
            MakePeek();
            MakeHide();

            area.RegisterCallback<GeometryChangedEvent>(_ => OnLayoutChanged());
            draw.clicked += DrawCard;
            noWay.clicked += SayNoWay;
        }

        /// <summary>The running game. Null before the first one.</summary>
        public ShortFuseMatch Match => match;

        private ShortFuseGame Game => match.Game;
        private ShortFuseState State => match.Game.State;
        
        // Whoever only watches sees nobody's cards.
        private List<FuseCard> Hand => You >= 0 ? State.Hands[You] : noCards;

        /// <summary>Cards are being dealt, or a Firecracker lies open: nobody can do anything.</summary>
        private bool IsShowing => needsDeal || dealLeft > 0f || stageEnds != null;
        private bool IsYourTurn => !IsShowing && State.Step == ShortFuseStep.Turn && State.Turn == You;
        private bool IsGiving => !IsShowing && State.Step == ShortFuseStep.Give && State.PendingTarget == You;
        private bool CanSayNoWay => !IsShowing && Game.IsLegal(new ShortFuseMove(You, ShortFuseAction.NoWay));
        private bool CanVote => !IsShowing && !Game.IsOver && Game.Config.HasGhosts && Game.IsOut(You) && State.Votes[You] < 0;

        public override void Begin(DraftRoom room, ulong seed)
        {
            List<bool> bots = TakeSeats(room);
            for (int seat = 0; seat < Players.Count; seat++)
            {
                Plates[seat].Show(Players[seat], Players[seat].Seat);
                Plates[seat].RemoveFromClassList("plate--out");
            }
            flights.Stop();
            effects.Stop();
            endTimer = stageRest = stageLeft = deckShake = 0f;
            deck.style.rotate = new Rotate(0f);
            stageEnds = null;
            stage.style.display = DisplayStyle.None;
            isPeeking = isAiming = wasGiving = wasWindow = false;
            drawWait = 0f;
            asked = Question.None;
            Unselect();
            pointed = -1;
            match = new ShortFuseMatch(ShortFuseMatch.ConfigFor(Ui.ShortFuseRules, room), bots, Ui.Timing, room.Speed, seed);
            match.OnMoved += ShowMove;
            Follow(match);
            needsDeal = true;
            layoutFrames = 0;
            dealLeft = 0f;
            Array.Clear(arriving, 0, arriving.Length);
            pileTop.parent.style.visibility = pileUnder.style.visibility = Visibility.Hidden;
            // Not empty when you come into a game that is running.
            if (State.Discard.Count > 0) Lay(State.Discard[State.Discard.Count - 1], 0f, 0f);
            rope.Rest();
            Refresh();
            OnLayoutChanged();
        }

        public override void Tick(float deltaTime)
        {
            flights.Tick(deltaTime);
            hand.Tick(deltaTime);
            TickDeck(deltaTime);
            drawWait -= deltaTime;
            if (needsDeal)
            {
                // The places are only known after the layout has run.
                if (layoutFrames <= 0 || --layoutFrames > 0) return;
                Deal();
            }
            if (dealLeft > 0f && (dealLeft -= deltaTime) <= 0f)
            {
                dealLeft = 0f;
                Refresh();
            }
            TickStage(deltaTime);
            if (stageEnds != null) return;
            if (stageRest > 0f && (stageRest -= deltaTime) <= 0f) Ask();

            if (match.IsOver)
            {
                if (endTimer <= 0f) return;
                endTimer -= deltaTime;
                if (endTimer <= 0f) ShowResults();
                return;
            }
            match.Tick(deltaTime);
            if (match.IsOver || stageEnds != null) return;
            bool isWindow = State.Step == ShortFuseStep.Window;
            // In the No Way window the time belongs to everyone, so it only shows on the rope.
            ShowLive(IsShowing ? -1 : match.Decider, isWindow ? 1f : match.TimeLeft, isWindow ? -1f : match.SecondsLeft);
            if (match.HasLimit && !IsShowing) rope.Burn(match.TimeLeft, isWindow, deltaTime);
            else rope.Rest();
            if (isWindow && CanSayNoWay)
            {
                int remaining = Mathf.CeilToInt(match.SecondsLeft);
                if (remaining != shownWindow && remaining > 0)
                {
                    shownWindow = remaining;
                    turn.text = UiText.StopIt + " · " + remaining + "s";
                }
            }
            if (!Ui.IsBusy && !Ui.Prompt.IsOpen) ReadKeys();
        }

        public override void AskAgain()
        {
            asked = Question.None;
            if (match != null) Ask();
        }

        public override void OnLayoutChanged()
        {
            Vector2 size = SizeOf(area);
            if (size == Vector2.zero || match == null) return;
            layout.Compute(size, Players.Count - 1, Ui.Fit.IsCompact);
            deckCard.SetHeight(layout.PileCard);
            pileUnder.SetHeight(layout.PileCard);
            pileTop.SetHeight(layout.PileCard);
            Place(deck, layout.Deck);
            Place(badge, layout.Direction);
            Place(pile, layout.Pile);
            pileTop.parent.style.width = pileTop.Width;
            Place(turnPlace, layout.Turn);
            Place(yourPlace, layout.You);
            Place(handPlace, layout.Hand);
            Place(rope, RopePlace());
            Place(actions, layout.Actions);
            actions.EnableInClassList("table__actions--row", layout.IsUpright);
            Place(leftProp, layout.LeftProp);
            Place(rightProp, layout.RightProp);
            Plates[Near].SetAvatarSize(layout.YourAvatar);
            for (int i = 0; i < layout.OpponentCount; i++)
            {
                PlayerPlate plate = Plates[SeatAt(i + 1)];
                Place(plate, layout.Opponents[i]);
                plate.SetAvatarSize(layout.Avatar);
                plate.EnableInClassList("plate--tight", layout.Opponents[i].width < TightPlate);
            }
            Vector2 middle = layout.Direction.center;
            shout.style.left = middle.x;
            shout.style.top = middle.y;
            stage.SetHeight(layout.PileCard * 1.15f);
            PlaceStage(0f);
            hand.Place();
            ShowTip();
            if (needsDeal && layoutFrames <= 0) layoutFrames = LayoutFrames;
        }

        // Round the deck and the pile, with some cloth between.
        private Rect RopePlace()
        {
            float space = layout.PileCard * 0.17f;
            Rect piles = Rect.MinMaxRect(layout.Deck.xMin, layout.Deck.yMin, layout.Deck.xMin + (layout.Direction.center.x - layout.Deck.xMin) * 2f, layout.Deck.yMax);
            float beside = Mathf.Min(space * 2f, piles.x - RopeRoom);
            return new Rect(piles.x - beside, piles.y - space, piles.width + beside * 2f, piles.height + space * 2f);
        }

        // ---- Dealing ----

        private void Deal()
        {
            needsDeal = false;
            Sound(SoundId.Shuffle);
            int players = Players.Count;
            var deckSpot = new CardSpot(CentreOf(deckCard), deckCard.Height);
            hand.ComeFrom(handPlace.WorldToLocal(deckCard.worldBound.center), deckCard.Height, DealStart, DealStep * players);
            int most = 0;
            for (int seat = 0; seat < players; seat++)
            {
                int receiver = seat;
                most = Mathf.Max(most, State.Hands[seat].Count);
                for (int i = 0; seat != You && i < State.Hands[seat].Count; i++)
                {
                    arriving[seat]++;
                    flights.Fly(deckSpot, PlateSpot(seat), null, false, DealStart + (i * players + PlaceOf(seat)) * DealStep, () => Arrive(receiver));
                }
            }
            dealLeft = UiMotion.Reduced ? 0f : DealStart + most * players * DealStep + DealEnd;
            match.Hold(dealLeft);
            Refresh();
        }

        private void Arrive(int seat)
        {
            arriving[seat]--;
            ShowCount(seat);
        }

        // A plate counts a card when it has landed.
        private void ShowCount(int seat)
        {
            bool isOut = Game.IsOut(seat);
            int cards = needsDeal ? 0 : Mathf.Max(0, State.Hands[seat].Count - arriving[seat]);
            Plates[seat].SetNumber(isOut ? UiText.Out : cards.ToString());
            Plates[seat].SetFan(isOut ? 0 : cards);
            Plates[seat].EnableInClassList("plate--out", isOut);
        }

        private CardSpot PlateSpot(int seat) => new CardSpot(CentreOf(Plates[seat].Portrait), layout.PileCard * 0.42f);

        private CardSpot PileSpot(float cardLean) => new CardSpot(CentreOf(pileTop), layout.PileCard, cardLean);

        // ---- Your moves ----

        private void PointAt(int index)
        {
            pointed = index;
            ShowTip();
        }

        // A mouse shows what a card does before it is clicked. A finger cannot, so its first tap only shows it.
        private void Choose(int index)
        {
            if (IsShowing || index >= Hand.Count) return;
            FuseCard card = Hand[index];
            if (CanSayNoWay && card == FuseCard.NoWay)
            {
                SayNoWay();
                return;
            }
            if (selected == index && isAiming)
            {
                Unselect();
                Refresh();
                return;
            }
            // Nobody gives away their Water Bucket by accident.
            bool isPrecious = IsGiving && card == FuseCard.WaterBucket;
            bool isSure = (!hand.WasTouched && !isPrecious) || hand.WasDragged || selected == index;
            if (!CanUse(card))
            {
                if (isSure) Refuse(index, card);
                Select(hand.WasTouched && selected != index ? index : -1);
                return;
            }
            if (!isSure) Select(index);
            else if (IsGiving) Send(new ShortFuseMove(You, ShortFuseAction.Give, card), index);
            else Play(card, index);
        }

        private void Play(FuseCard card, int index)
        {
            int target = ShortFuseState.None;
            if (ShortFuseGame.NeedsTarget(card))
            {
                target = OnlyTarget();
                if (target < 0)
                {
                    Select(index);
                    isAiming = true;
                    ShowTip();
                    Refresh();
                    return;
                }
            }
            Send(new ShortFuseMove(You, ShortFuseAction.Play, card, target), index);
        }

        // The one player a card can be meant for, or -1 when there is a choice.
        private int OnlyTarget()
        {
            int only = -1;
            for (int seat = 0; seat < Players.Count; seat++)
            {
                if (!Game.CanTarget(You, seat)) continue;
                if (only >= 0) return -1;
                only = seat;
            }
            return only;
        }

        private void Aim(int seat)
        {
            if (!isAiming || selected < 0 || selected >= Hand.Count) return;
            Send(new ShortFuseMove(You, ShortFuseAction.Play, Hand[selected], seat), selected);
        }

        private void Send(ShortFuseMove move, int index)
        {
            // Read before the move: the hand closes up straight away.
            from = SpotIn(index);
            int second = Hand.FindIndex(index + 1, card => card == move.Card);
            if (second < 0) second = Hand.FindIndex(card => card == move.Card);
            fromSecond = SpotIn(second);
            Unselect();
            match.Submit(move);
        }

        private CardSpot SpotIn(int index)
        {
            CardSpot spot = hand.SpotOf(index);
            return new CardSpot(flightLayer.WorldToLocal(handPlace.LocalToWorld(spot.Centre)), spot.Height, spot.Lean);
        }

        private void SayNoWay()
        {
            if (!CanSayNoWay) return;
            int index = Hand.IndexOf(FuseCard.NoWay);
            Send(new ShortFuseMove(You, ShortFuseAction.NoWay, FuseCard.NoWay), index);
        }

        private void DrawCard()
        {
            if (IsShowing || (drawWait > 0f && State.Turn == You)) return;
            if (!IsYourTurn)
            {
                TellNotNow();
                return;
            }
            drawWait = DrawPause;
            Unselect();
            match.Submit(new ShortFuseMove(You, ShortFuseAction.Draw));
        }

        // Your own card waits for a No Way: then it is still your turn, but there is nothing to do.
        private void TellNotNow()
        {
            if (State.Step == ShortFuseStep.Window && State.Turn == You) Ui.Toast(UiText.WindowIsYours);
            else Nudge(turn);
        }

        private void Refuse(int index, FuseCard card)
        {
            hand.Refuse(index);
            Sound(SoundId.Refused);
            if (card == FuseCard.WaterBucket) Ui.Toast(UiText.BucketWaits);
            else if (card == FuseCard.NoWay) Ui.Toast(UiText.NoWayWaits);
            else if (!IsYourTurn) TellNotNow();
            else Ui.Toast(UiText.NeedsPair);
        }

        private bool CanUse(FuseCard card) => IsGiving || (IsYourTurn && Game.CanPlay(You, card)) || (card == FuseCard.NoWay && CanSayNoWay);

        private void Select(int index)
        {
            bool wasAiming = isAiming;
            isAiming = false;
            selected = index;
            hand.Raise(index);
            ShowTip();
            // The players can no longer be tapped.
            if (wasAiming) Refresh();
        }

        private void Unselect() => Select(-1);

        private void ReadKeys()
        {
            if (IsShowing) return;
            if (GameInput.CallPressed) SayNoWay();
            if (isAiming || CanVote)
            {
                int nth = 0;
                for (int place = 1; place < Players.Count; place++)
                {
                    int seat = SeatAt(place);
                    if (isAiming ? !Game.CanTarget(You, seat) : Game.IsOut(seat)) continue;
                    if (!GameInput.ChoicePressed(nth++, false)) continue;
                    if (isAiming) Aim(seat);
                    else Vote(seat);
                    return;
                }
                return;
            }
            if (IsYourTurn && GameInput.DrawPressed)
            {
                DrawCard();
                return;
            }
            int choice = 0;
            for (int i = 0; i < Hand.Count; i++)
            {
                if (!CanUse(Hand[i]) || !GameInput.ChoicePressed(choice++, false)) continue;
                if (IsGiving) Send(new ShortFuseMove(You, ShortFuseAction.Give, Hand[i]), i);
                else if (Hand[i] == FuseCard.NoWay) SayNoWay();
                else Play(Hand[i], i);
                return;
            }
        }

        private void Vote(int seat)
        {
            if (match.Submit(new ShortFuseMove(You, ShortFuseAction.Vote, target: seat))) Ui.Toast(UiText.VotedFor(Players[seat].Name));
        }

        // ---- What a card does, in a bubble over your hand ----

        private void ShowTip()
        {
            int index = selected >= 0 ? selected : pointed;
            bool isShown = match != null && !IsShowing && !isAiming && index >= 0 && index < Hand.Count && layout.HandCard > 0f;
            tip.EnableInClassList("fuse-tip--open", isShown);
            if (!isShown) return;
            FuseCard card = Hand[index];
            tipName.text = UiText.FuseName(card);
            tipText.text = UiText.FuseLine(card, Game.Config) + (selected == index && CanUse(card) ? "\n" + (IsGiving ? UiText.TapToGive : UiText.TapToPlay) : string.Empty);
            // Over the hand, or on an upright screen over the buttons.
            float bottom = layout.IsUpright ? Mathf.Min(layout.You.yMin, layout.Actions.yMin) : layout.Hand.yMin;
            tip.style.bottom = area.resolvedStyle.height - bottom + TipGap;
            float width = Ui.Fit.IsCompact ? 250f : 320f;
            float middle = layout.Hand.x + layout.HandCardAt(index, Hand.Count, out _).x + layout.HandCard * 0.36f;
            tip.style.width = width;
            tip.style.left = Mathf.Clamp(middle - width * 0.5f, 0f, Mathf.Max(0f, area.resolvedStyle.width - width));
        }

        // ---- The game's questions to you ----

        private void MakePeek()
        {
            peek.AddToClassList("row");
            peek.AddToClassList("fuse-preview");
            peek.RegisterCallback<GeometryChangedEvent>(change =>
            {
                if (change.newRect.width <= 0f) return;
                // Narrow phones show three cards above two. Leave room for the prompt and action on short screens.
                int columns = change.newRect.width < 600f ? 3 : 5;
                float maxHeight = Ui.Fit.IsCompact && !Ui.Fit.IsUpright ? 124f : PeekCard;
                float height = Mathf.Min(maxHeight, Mathf.Floor((change.newRect.width / columns - 13f) * 7f / 5f));
                foreach (VisualElement child in peek.Children()) ((FuseCardView)child).SetHeight(Mathf.Max(1f, height));
            });
            for (int i = 0; i < 5; i++)
            {
                var card = new FuseCardView();
                card.SetHeight(PeekCard);
                card.AddToClassList("fuse-peek");
                peek.Add(card);
            }
        }

        private void MakeHide()
        {
            hide.AddToClassList("fuse-hide");
            var row = new VisualElement();
            row.AddToClassList("row");
            row.Add(DepthButton(UiText.Top, 0f));
            row.Add(DepthButton(UiText.Middle, 0.5f));
            row.Add(DepthButton(UiText.Bottom, 1f));
            depth.AddToClassList("slider");
            depth.RegisterValueChangedCallback(_ => depthText.text = UiText.CardsAbove(depth.value));
            depthText.AddToClassList("h3");
            hide.Add(row);
            hide.Add(depth);
            hide.Add(depthText);
        }

        private Button DepthButton(string text, float part)
        {
            var button = new Button(() => depth.value = Mathf.RoundToInt(depth.highValue * part)) { text = text };
            button.AddToClassList("btn");
            button.AddToClassList("btn--secondary");
            return button;
        }

        private void Ask()
        {
            if (isPeeking && !IsYourTurn) isPeeking = false;
            Question question = IsShowing || Game.IsOver ? Question.None
                : State.Step == ShortFuseStep.Hide && State.Turn == You ? stageRest > 0f ? Question.None : Question.Hide
                : isPeeking ? Question.Peek : Question.None;
            if (question == asked) return;
            asked = question;
            if (question == Question.Peek)
            {
                List<FuseCard> known = State.Known[You];
                for (int i = 0; i < peek.childCount; i++)
                {
                    peek[i].style.display = i < known.Count ? DisplayStyle.Flex : DisplayStyle.None;
                    if (i < known.Count) ((FuseCardView)peek[i]).Show(known[i]);
                }
                Ui.Prompt.Show(UiText.PeekTitle(known.Count), UiText.PeekText, UiText.GotIt, () =>
                {
                    isPeeking = false;
                    asked = Question.None;
                }, null, content: peek);
            }
            else if (question == Question.Hide)
            {
                depth.highValue = State.Deck.Count;
                depth.SetValueWithoutNotify(State.Deck.Count / 2);
                depthText.text = UiText.CardsAbove(depth.value);
                Ui.Prompt.Show(UiText.HideTitle, UiText.HideText, UiText.HideIt, () => match.Submit(new ShortFuseMove(You, ShortFuseAction.Hide, target: depth.value)), null, content: hide);
            }
            else Ui.Prompt.Hide();
        }

        // ---- What happened on the table ----

        private void ShowMove()
        {
            foreach (ShortFuseEvent happened in Game.Events) ShowEvent(happened);
            Refresh();
        }

        private void ShowEvent(ShortFuseEvent happened)
        {
            int seat = happened.Seat;
            FuseCard card = happened.Card;
            switch (happened.Kind)
            {
                case ShortFuseEventKind.Played:
                    if (ShortFuseGame.IsSnack(card)) Discard(seat, card, fromSecond, 0f, null);
                    Discard(seat, card, from, ShortFuseGame.IsSnack(card) ? 0.1f : 0f, UiText.FuseShout(card));
                    if (happened.Target >= 0) Plates[happened.Target].Say(UiText.Picked);
                    break;
                case ShortFuseEventKind.SaidNoWay:
                    Plates[seat].Say(UiText.NoWay);
                    Discard(seat, card, from, 0f, State.IsCancelled ? UiText.NoWayShout : UiText.YesWayShout);
                    break;
                case ShortFuseEventKind.Cancelled:
                    Sound(SoundId.Refused);
                    Plates[seat].Say(UiText.Stopped);
                    Plates[seat].Shake();
                    break;
                case ShortFuseEventKind.Happened:
                    ShowHappened(seat, card);
                    break;
                case ShortFuseEventKind.Drew:
                    // What you saw is not on top any more.
                    if (seat == You) isPeeking = false;
                    Sound(SoundId.CardDraw, seat);
                    ShowArrival(seat, new CardSpot(CentreOf(deckCard), deckCard.Height), null);
                    break;
                case ShortFuseEventKind.Took:
                    // Also when it was yours.
                    Sound(SoundId.CardDraw, happened.Target == You ? You : seat);
                    ShowTaken(seat, happened.Target, card);
                    break;
                case ShortFuseEventKind.Gift:
                    AfterStage(() =>
                    {
                        Sound(SoundId.Home, seat);
                        Ui.Toast(UiText.GhostGift(NameOf(seat), seat == You));
                        ShowArrival(seat, PileSpot(0f), card);
                    });
                    break;
                case ShortFuseEventKind.FoundFirecracker:
                    ShowFirecracker(seat);
                    break;
                case ShortFuseEventKind.Hidden:
                    Plates[seat].Say(UiText.Hidden);
                    flights.Fly(PlateSpot(seat), new CardSpot(CentreOf(deckCard), deckCard.Height), null, false, 0f, null);
                    break;
                case ShortFuseEventKind.TurnStarted:
                    ChimeAgain(seat);
                    if (State.TurnsLeft > 1) Plates[seat].Say(UiText.Turns(State.TurnsLeft));
                    break;
            }
        }

        // While a Firecracker lies open, other news would give away how it ends.
        private void AfterStage(Action show)
        {
            if (stageEnds == null)
            {
                show();
                return;
            }
            Action end = stageEnds;
            stageEnds = () =>
            {
                end();
                show();
            };
        }

        private string NameOf(int seat) => Players[seat].IsYou ? "You" : Players[seat].Name;

        // A card lands on the pile, with a splash and a word.
        private void Discard(int seat, FuseCard card, CardSpot yours, float delay, string word)
        {
            float before = Leans[lean];
            lean = (lean + 1) % Leans.Length;
            float after = Leans[lean];
            flights.Fly(seat == You ? yours : PlateSpot(seat), PileSpot(after), card, seat != You, delay, () =>
            {
                Lay(card, before, after);
                Sound(SoundId.CardPlay, seat);
                if (word == null) return;
                Sound(SoundId.SpecialCard, seat);
                effects.Pop(CentreOf(pileTop), layout.PileCard * 0.85f, FuseCardView.ColourOf(card), UiPalette.Gold);
                shout.Show(word, FuseCardView.ColourOf(card));
            });
        }

        private void Lay(FuseCard card, float before, float after)
        {
            bool isFirst = pileTop.parent.style.visibility == Visibility.Hidden;
            pileUnder.Show(pileTop.Card);
            pileUnder.style.rotate = new Rotate(before);
            pileUnder.style.visibility = isFirst ? Visibility.Hidden : Visibility.Visible;
            pileTop.parent.style.visibility = Visibility.Visible;
            pileTop.Show(card);
            pileTop.style.rotate = new Rotate(after);
        }

        private void ShowHappened(int seat, FuseCard card)
        {
            if (card == FuseCard.Shake)
            {
                Sound(SoundId.Shuffle);
                deckShake = UiMotion.Reduced ? 0f : DeckShakeSeconds;
                effects.Pop(CentreOf(deckCard), layout.PileCard * 0.8f, UiPalette.Seat(5), UiPalette.Cream);
            }
            else if (card == FuseCard.Peek)
            {
                if (seat == You) isPeeking = true;
                else Plates[seat].Say(UiText.Peeks);
            }
        }

        private void ShowArrival(int seat, CardSpot start, FuseCard? open)
        {
            if (seat == You)
            {
                hand.ComeFrom(handPlace.WorldToLocal(flightLayer.LocalToWorld(start.Centre)), start.Height, 0f, 0f);
                return;
            }
            arriving[seat]++;
            flights.Fly(start, PlateSpot(seat), open, false, 0f, () => Arrive(seat));
        }

        // Only the two players of a card that changes hands see which one it is.
        private void ShowTaken(int seat, int target, FuseCard card)
        {
            Plates[target].Shake();
            if (target != You)
            {
                ShowArrival(seat, PlateSpot(target), null);
                return;
            }
            // A given card leaves from its place, a stolen one from the middle of your hand.
            bool isGiven = Game.History[Game.History.Count - 1].Action == ShortFuseAction.Give && from.Height > 0f;
            ShowArrival(seat, isGiven ? from : new CardSpot(CentreOf(handPlace), layout.HandCard), card);
            Ui.Toast(UiText.Lost(NameOf(seat), card));
        }

        // ---- A Firecracker ----

        private void ShowFirecracker(int seat)
        {
            bool isSaved = State.Step == ShortFuseStep.Hide;
            CardSpot bucket = seat == You ? new CardSpot(CentreOf(handPlace), layout.HandCard) : PlateSpot(seat);
            stageLeft = Suspense;
            stageEnds = () => EndFirecracker(seat, isSaved, bucket);
            // The match does not run during the suspense, so only what follows counts.
            match.Hold(AfterSuspense);
            Unselect();
            Sound(SoundId.Fuse);
            Plates[seat].Say(UiText.UhOh);
            var middle = new CardSpot(layout.Direction.center, stage.Height);
            flights.Fly(new CardSpot(CentreOf(deckCard), deckCard.Height), middle, FuseCard.Firecracker, true, 0f, () =>
            {
                if (stageEnds == null) return;
                stage.Show(FuseCard.Firecracker);
                stage.style.display = DisplayStyle.Flex;
                PlaceStage(0f);
                effects.Pop(middle.Centre, stage.Height, UiPalette.Danger, UiPalette.Gold);
            });
        }

        private void EndFirecracker(int seat, bool isSaved, CardSpot bucket)
        {
            stage.style.display = DisplayStyle.None;
            Sound(isSaved ? SoundId.Splash : SoundId.Boom);
            Vector2 middle = layout.Direction.center;
            if (isSaved)
            {
                effects.Pop(middle, stage.Height * 1.1f, UiPalette.Seat(1), UiPalette.Cream);
                from = bucket;
                Discard(seat, FuseCard.WaterBucket, bucket, 0f, null);
                shout.Show(UiText.SavedShout, UiPalette.Seat(1));
                Plates[seat].Say(UiText.Saved);
            }
            else
            {
                effects.Pop(middle, stage.Height * 1.7f, UiPalette.Danger, UiPalette.Gold);
                effects.Pop(CentreOf(Plates[seat].Portrait), layout.PileCard, UiPalette.Danger, UiPalette.Gold);
                shout.Show(UiText.BoomShout, UiPalette.Danger);
                Plates[seat].Say(UiText.Out);
                Plates[seat].Shake();
                if (seat == You && Ui.Settings.Vibration) Ui.Page.Vibrate(200);
            }
            if (!Game.IsOver) return;
            endTimer = EndPause + AfterSuspense;
            int winner = Game.NextSeat(seat);
            effects.Pop(CentreOf(Plates[winner].Portrait), layout.PileCard, UiPalette.Gold, UiPalette.Seat(Players[winner].Seat));
            rope.Rest();
        }

        private void TickStage(float deltaTime)
        {
            if (stageEnds == null) return;
            stageLeft -= deltaTime;
            PlaceStage(UiMotion.Reduced ? 0f : 1f - Mathf.Clamp01(stageLeft / Suspense));
            if (stageLeft > 0f) return;
            Action end = stageEnds;
            stageEnds = null;
            stageRest = AfterSuspense;
            end();
            Refresh();
        }

        // The card trembles more and more.
        private void PlaceStage(float tension)
        {
            // A slow wind-up followed by a quick shiver as the fuse runs out.
            float phase = Suspense * tension * (24f + 20f * tension);
            float shake = Mathf.Sin(phase) * tension * tension * 6f;
            float pulse = tension * (0.055f + 0.025f * Mathf.Sin(phase * 0.5f));
            stage.style.scale = new Scale(Vector2.one * (1f + pulse));
            Vector2 at = layout.Direction.center;
            stage.style.translate = new Translate(at.x - stage.Width * 0.5f + shake, at.y - stage.Height * 0.5f);
            stage.style.rotate = new Rotate(shake * 0.5f);
        }

        private void TickDeck(float deltaTime)
        {
            if (deckShake <= 0f) return;
            deckShake = UiMotion.Reduced ? 0f : Mathf.Max(0f, deckShake - deltaTime);
            float left = deckShake / DeckShakeSeconds;
            deck.style.rotate = new Rotate(Mathf.Sin(left * Mathf.PI * 8f) * 7f * left);
        }

        protected override void ShowResults()
        {
            var lines = new List<ResultLine>();
            for (int seat = 0; seat < Players.Count; seat++)
                lines.Add(new ResultLine(Players[seat], Game.PlaceOf(seat), Players[seat].Seat, Game.IsOut(seat) ? UiText.Out : UiText.LastStanding));
            Ui.ShowResults(lines);
        }

        private void Refresh()
        {
            // While a Firecracker lies open, the table keeps looking as it did: nobody knows yet how it ends.
            if (stageEnds != null)
            {
                ShowTip();
                turn.text = UiText.Firecracker;
                turn.RemoveFromClassList("table__turn--yours");
                deckCount.text = State.Deck.Count.ToString();
                draw.AddToClassList("btn--off");
                noWay.style.visibility = Visibility.Hidden;
                Ask();
                return;
            }
            // A raised card belongs to what you could do a moment ago.
            bool isWindow = State.Step == ShortFuseStep.Window;
            if ((isWindow && !wasWindow) || (IsGiving && !wasGiving)) Unselect();
            // Three seconds to stop a card: worth a sound of its own.
            if (isWindow && !wasWindow && CanSayNoWay) Sound(SoundId.Warning);
            wasWindow = isWindow;
            wasGiving = IsGiving;
            if (Hand.Count != shownCards) pointed = -1;
            if (selected >= Hand.Count || Hand.Count != shownCards || (isAiming && !IsYourTurn)) Unselect();
            shownCards = Hand.Count;

            bool isQuiet = IsShowing || Game.IsOver;
            turn.style.visibility = isQuiet ? Visibility.Hidden : Visibility.Visible;
            turn.text = isQuiet ? string.Empty : TurnText();
            shownWindow = -1;
            turn.EnableInClassList("table__turn--yours", IsYourTurn || IsGiving || CanSayNoWay);
            noWay.EnableInClassList("action-ready", CanSayNoWay);
            deckCount.text = State.Deck.Count.ToString();
            stack.Count = State.Deck.Count;
            firecrackers.text = Mathf.Max(0, Game.Firecrackers).ToString();
            bool isOut = You < 0 || Game.IsOut(You);
            draw.style.display = isOut ? DisplayStyle.None : DisplayStyle.Flex;
            draw.EnableInClassList("btn--off", !IsYourTurn);
            // It keeps its place while it is hidden: Draw must not slide under a finger that taps twice.
            noWay.style.visibility = CanSayNoWay ? Visibility.Visible : Visibility.Hidden;
            for (int i = 0; i < Players.Count; i++)
            {
                int seat = i;
                ShowCount(seat);
                if (isAiming && Game.CanTarget(You, seat)) Plates[seat].SetTap(Players[seat].Name, () => Aim(seat));
                else if (CanVote && !Game.IsOut(seat)) Plates[seat].SetTap(Players[seat].Name, () => Vote(seat));
                else Plates[seat].SetTap(null, null);
            }
            hand.Show(needsDeal ? Array.Empty<FuseCard>() : (IReadOnlyList<FuseCard>)Hand, CanUse);
            ShowTip();
            Ask();
        }

        private string TurnText()
        {
            if (State.Step == ShortFuseStep.Window) return CanSayNoWay ? UiText.StopIt : UiText.AnyoneStops;
            if (IsGiving) return UiText.GiveTo(Players[State.Turn].Name);
            if (isAiming) return UiText.TakeFrom;
            if (CanVote) return UiText.PickHelped;
            if (State.Step == ShortFuseStep.Give) return UiText.Gives(Players[State.PendingTarget].Name);
            if (State.Turn != You) return UiText.TurnOf(Players[State.Turn].Name);
            return State.TurnsLeft > 1 ? UiText.YourTurns(State.TurnsLeft) : UiText.YourTurn;
        }

        private Vector2 CentreOf(VisualElement element) => flightLayer.WorldToLocal(element.worldBound.center);
    }
}
