using System.Collections.Generic;
using BaseGame.Core;
using BaseGame.Gameplay;
using BaseGame.Gameplay.Draft;
using BaseGame.Rules.LastCard;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>
    /// The Last Card table: opponents, deck and pile, your hand, the game's questions, and cards flying
    /// between them. <see cref="LastCardMatch"/> runs the game, <see cref="TableLayout"/> decides where everything goes.
    /// </summary>
    public sealed class LastCardScreen : UiScreen
    {
        private enum Question { None, Colour, Drawn, Challenge, PlayTwo, Scores }

        private const int You = 0;
        private const int MaxPlayers = 8;
        private const int PreparedCards = 20;
        private const int FlightCount = 6;
        private const float EndPause = 1.4f;
        private const float FirstCardHeight = 200f;
        private const float TightPlate = 165f;
        private const float BigCard = 180f;

        private readonly List<DraftPlayer> players = new List<DraftPlayer>();
        private readonly List<PlayerPlate> plates = new List<PlayerPlate>();
        private readonly List<CardView> cards = new List<CardView>();
        private readonly Flight[] flights = new Flight[FlightCount];
        private readonly TableLayout layout = new TableLayout();
        private readonly VisualElement area;
        private readonly VisualElement deck;
        private readonly VisualElement pile;
        private readonly VisualElement turnPlace;
        private readonly VisualElement yourPlace;
        private readonly VisualElement actions;
        private readonly VisualElement leftProp;
        private readonly VisualElement rightProp;
        private readonly VisualElement hand;
        private readonly VisualElement flightLayer;
        private readonly VisualElement direction;
        private readonly VisualElement pileMark;
        private readonly CardView deckCard;
        private readonly CardView pileUnder;
        private readonly CardView pileTop;
        private readonly Label deckCount;
        private readonly Label turn;
        private readonly Button lastCard;
        private readonly Button draw;
        private readonly VisualElement colourPicker;
        private readonly CardView bigCard = new CardView(BigCard);
        private readonly VisualElement scores = new VisualElement();
        private LastCardMatch match;
        private string markClass;
        private float endTimer;
        private Question asked;
        private string scoreTitle;
        private PlayingCard twin;
        private Vector2 from;

        public LastCardScreen(UIService ui, VisualElement root) : base(ui, root)
        {
            area = root.Q("area");
            turnPlace = root.Q("turn-place");
            yourPlace = root.Q("you");
            actions = root.Q("actions");
            leftProp = root.Q("left-prop");
            rightProp = root.Q("right-prop");
            VisualElement opponents = root.Q("opponents");
            hand = root.Q("hand");
            flightLayer = root.Q("flights");
            direction = root.Q("direction");
            pileMark = root.Q("pile-mark");
            deckCount = root.Q<Label>("deck-count");
            turn = root.Q<Label>("turn");
            lastCard = root.Q<Button>("last-card");
            draw = root.Q<Button>("draw");

            deck = root.Q("deck");
            deckCard = new CardView();
            deck.Insert(1, deckCard);
            deck.RegisterCallback<ClickEvent>(_ => DrawCard());
            pile = root.Q("pile");
            VisualElement pileCards = root.Q("pile-cards");
            pileUnder = new CardView();
            pileUnder.AddToClassList("table__pile-under");
            pileTop = new CardView();
            pileTop.AddToClassList("table__pile-top");
            pileCards.Add(pileUnder);
            pileCards.Add(pileTop);

            // Everything that appears during a game is made here, once.
            plates.Add(new PlayerPlate("icon-cards-three-fill"));
            yourPlace.Add(plates[0]);
            for (int place = 1; place < MaxPlayers; place++)
            {
                var plate = new PlayerPlate("icon-cards-three-fill");
                plate.AddToClassList("plate--opponent");
                plates.Add(plate);
                opponents.Add(plate);
            }
            for (int i = 0; i < PreparedCards; i++) AddHandCard();
            for (int i = 0; i < flights.Length; i++)
            {
                flights[i] = new Flight();
                flightLayer.Add(flights[i].Card);
            }
            colourPicker = MakeColourPicker();

            // Again whenever the space changes: first layout, chat panel, window.
            area.RegisterCallback<GeometryChangedEvent>(_ => OnLayoutChanged());

            draw.clicked += DrawCard;
            lastCard.clicked += CallLastCard;
        }

        public override bool HasTopBar => true;
        public override bool IsAtTable => true;

        /// <summary>The running game. Null before the first one.</summary>
        public LastCardMatch Match => match;

        private LastCardGame Game => match.Game;
        private LastCardState State => match.Game.State;
        private List<PlayingCard> Hand => State.Hands[You];
        private bool IsYourTurn => State.Turn == You && State.Step == LastCardStep.Turn;

        /// <summary>Deals a new game to everyone in the room. You sit at place 0, the others follow by seat.</summary>
        public void Begin(DraftRoom room, ulong seed)
        {
            players.Clear();
            var bots = new List<bool>();
            for (int i = 0; i < MaxPlayers; i++)
            {
                DraftPlayer player = room.AtSeat((room.You.Seat + i) % MaxPlayers);
                if (player == null) continue;
                players.Add(player);
                // The pretend friends play by themselves too.
                bots.Add(!player.IsYou);
            }
            for (int place = 0; place < plates.Count; place++)
            {
                plates[place].style.display = place < players.Count ? DisplayStyle.Flex : DisplayStyle.None;
                if (place < players.Count) plates[place].Show(players[place], players[place].Seat);
            }
            foreach (Flight flight in flights) flight.Stop();
            endTimer = 0f;
            match = new LastCardMatch(LastCardMatch.ConfigFor(Ui.LastCardRules, room), bots, Ui.Timing, room.Speed, seed);
            match.OnMoved += ShowMove;
            pileUnder.ShowBack();
            pileTop.Show(Game.Top);
            Refresh();
            OnLayoutChanged();
        }

        public override void OnHide() => Ui.Prompt.Hide();

        public override void ShowEmote(string playerId, string emote)
        {
            int place = players.FindIndex(player => player.Id == playerId);
            if (place >= 0) plates[place].ShowEmote(emote);
        }

        public override void Tick(float deltaTime)
        {
            foreach (Flight flight in flights) flight.Tick(deltaTime);

            if (match.IsOver)
            {
                if (endTimer <= 0f) return;
                endTimer -= deltaTime;
                if (endTimer <= 0f) ShowResults();
                return;
            }

            match.Tick(deltaTime);
            for (int place = 0; place < players.Count; place++)
            {
                bool isTheirTurn = place == match.Decider && !Game.IsRoundOver;
                plates[place].SetLive(players[place].IsSpeaking && !players[place].IsMutedForMe, isTheirTurn ? match.TimeLeft : -1f);
            }
            if (!UiMotion.Reduced) direction.style.rotate = new Rotate(Time.unscaledTime * 24f * State.Direction % 360f);
            if (!Ui.IsBusy && !Ui.Prompt.IsOpen) ReadKeys();
        }

        public override void OnLayoutChanged()
        {
            var size = new Vector2(area.resolvedStyle.width, area.resolvedStyle.height);
            if (float.IsNaN(size.x) || size.x <= 0f || size.y <= 0f || players.Count == 0) return;
            layout.Compute(size, players.Count - 1, Ui.Fit.IsCompact);

            deckCard.SetHeight(layout.PileCard);
            pileUnder.SetHeight(layout.PileCard);
            pileTop.SetHeight(layout.PileCard);
            foreach (CardView card in cards) card.SetHeight(layout.HandCard);
            Place(deck, layout.Deck);
            Place(direction, layout.Direction);
            Place(pile, layout.Pile);
            pileTop.parent.style.width = pileTop.Width;
            Place(turnPlace, layout.Turn);
            Place(yourPlace, layout.You);
            Place(hand, layout.Hand);
            Place(actions, layout.Actions);
            actions.EnableInClassList("table__actions--row", layout.IsUpright);
            Place(leftProp, layout.LeftProp);
            Place(rightProp, layout.RightProp);
            plates[0].SetAvatarSize(layout.YourAvatar);
            for (int i = 0; i < layout.OpponentCount; i++)
            {
                Place(plates[i + 1], layout.Opponents[i]);
                plates[i + 1].SetAvatarSize(layout.Avatar);
                plates[i + 1].EnableInClassList("plate--tight", layout.Opponents[i].width < TightPlate);
            }
            LayOutHand();
        }

        // ---- Your moves ----

        private void PlayCard(int index)
        {
            if (index >= Hand.Count || Game.IsRoundOver) return;
            PlayingCard card = Hand[index];
            // Read before playing: the hand closes up straight away.
            from = CentreOf(cards[index]);
            if (match.Submit(new LastCardMove(You, LastCardAction.JumpIn, card))) return;
            if (!IsYourTurn) Ui.Toast(UiText.NotYourTurn);
            else if (!Game.Fits(card)) Ui.Toast(UiText.NoMatch);
            else if (Game.IsLegal(new LastCardMove(You, LastCardAction.PlayTwo, card)))
            {
                twin = card;
                Ask(Question.PlayTwo);
            }
            else Move(LastCardAction.Play, card);
        }

        private void DrawCard()
        {
            if (!IsYourTurn || !Move(LastCardAction.Draw)) Ui.Toast(UiText.NotYourTurn);
        }

        private void CallLastCard()
        {
            if (!Move(LastCardAction.CallLastCard)) return;
            Ui.Link.SendQuick(UiText.LastCardQuick);
        }

        private bool Move(LastCardAction action, PlayingCard card = default, CardColour colour = default, int target = LastCardState.None) =>
            match.Submit(new LastCardMove(You, action, card, colour, target));

        private void ReadKeys()
        {
            if (GameInput.CallPressed) CallLastCard();
            if (!IsYourTurn) return;
            if (GameInput.DrawPressed)
            {
                DrawCard();
                return;
            }
            int nth = 0;
            for (int i = 0; i < Hand.Count; i++)
            {
                if (!Game.Fits(Hand[i])) continue;
                if (GameInput.ChoicePressed(nth++, false))
                {
                    PlayCard(i);
                    return;
                }
            }
        }

        // ---- The game's questions to you ----

        private Question Wanted()
        {
            if (State.Step == LastCardStep.RoundOver) return Question.Scores;
            if (State.Turn != You) return Question.None;
            return State.Step switch
            {
                LastCardStep.PickColour => Question.Colour,
                LastCardStep.DrawnCard => Question.Drawn,
                LastCardStep.Challenge => Question.Challenge,
                LastCardStep.Turn when asked == Question.PlayTwo && Game.IsLegal(new LastCardMove(You, LastCardAction.PlayTwo, twin)) => Question.PlayTwo,
                _ => Question.None
            };
        }

        private void Ask(Question question)
        {
            if (question == asked) return;
            asked = question;
            DialogView prompt = Ui.Prompt;
            switch (question)
            {
                case Question.Colour:
                    prompt.Show(UiText.PickColour, string.Empty, null, null, null, content: colourPicker);
                    break;
                case Question.Drawn:
                    bigCard.Show(State.Drawn);
                    prompt.Show(UiText.DrewCard, string.Empty, UiText.PlayIt, () => PlayFromPrompt(LastCardAction.Play, State.Drawn), UiText.KeepIt,
                        content: bigCard, onSecondary: () => Move(LastCardAction.Keep));
                    break;
                case Question.PlayTwo:
                    bigCard.Show(twin);
                    prompt.Show(UiText.PlayTwo, string.Empty, UiText.BothCards, () => PlayFromPrompt(LastCardAction.PlayTwo, twin), UiText.OneCard,
                        content: bigCard, onSecondary: () => PlayFromPrompt(LastCardAction.Play, twin));
                    break;
                case Question.Challenge:
                    LastCardConfig rules = Game.Config;
                    prompt.Show(UiText.ChallengeTitle,
                        UiText.ChallengeText(players[State.Accused].Name, rules.WildDrawFour, rules.WildDrawFour + rules.LostChallengeExtra),
                        UiText.Challenge, () => Move(LastCardAction.Challenge), UiText.Draw(rules.WildDrawFour), onSecondary: () => Move(LastCardAction.Draw));
                    break;
                case Question.Scores:
                    FillScores();
                    prompt.Show(scoreTitle, string.Empty, UiText.NextRound, () => match.Submit(new LastCardMove(LastCardState.None, LastCardAction.NextRound)), null,
                        content: scores);
                    break;
                default:
                    prompt.Hide();
                    break;
            }
        }

        private void PlayFromPrompt(LastCardAction action, PlayingCard card)
        {
            from = CentreOf(hand);
            asked = Question.None;
            Move(action, card);
        }

        private void FillScores()
        {
            scores.Clear();
            var order = new List<int>();
            for (int seat = 0; seat < players.Count; seat++) order.Add(seat);
            order.Sort((a, b) => State.Scores[a] != State.Scores[b] ? State.Scores[b].CompareTo(State.Scores[a]) : a.CompareTo(b));
            foreach (int seat in order)
            {
                var row = new VisualElement();
                row.AddToClassList("row");
                row.AddToClassList("score");
                row.Add(new AvatarView { Avatar = players[seat].Avatar, Seat = players[seat].Seat });
                var who = new Label(players[seat].IsYou ? "You" : players[seat].Name) { enableRichText = false };
                who.AddToClassList("h3");
                who.AddToClassList("grow");
                row.Add(who);
                var points = new Label(State.Scores[seat] + " / " + Game.Config.RaceTarget);
                points.AddToClassList("h3");
                row.Add(points);
                scores.Add(row);
            }
        }

        private VisualElement MakeColourPicker()
        {
            var row = new VisualElement();
            row.AddToClassList("colour-picker");
            for (int i = 0; i < 4; i++)
            {
                var colour = (CardColour)i;
                var button = new Button(() => Move(LastCardAction.PickColour, colour: colour)) { tooltip = colour.ToString() };
                button.RemoveFromClassList(Button.ussClassName);
                button.AddToClassList("colour-picker__button");
                button.style.backgroundColor = UiPalette.Card(colour);
                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.AddToClassList("icon");
                icon.AddToClassList(CardView.MarkIcon(colour));
                button.Add(icon);
                row.Add(button);
            }
            return row;
        }

        // ---- What happened on the table ----

        private void ShowMove()
        {
            foreach (LastCardEvent happened in Game.Events) ShowEvent(happened);
            Refresh();
            if (match.IsOver) endTimer = EndPause;
        }

        private void ShowEvent(LastCardEvent happened)
        {
            int seat = happened.Seat;
            switch (happened.Kind)
            {
                case LastCardEventKind.RoundStarted:
                    pileUnder.ShowBack();
                    pileTop.Show(Game.Top);
                    break;
                case LastCardEventKind.Played:
                    ShowPlayed(seat, happened.Card);
                    break;
                case LastCardEventKind.Drew:
                    ShowDrawn(seat, happened.Count);
                    break;
                case LastCardEventKind.Passed:
                    plates[seat].Say(UiText.Passed);
                    break;
                case LastCardEventKind.Skipped:
                    plates[seat].Say(UiText.Skipped);
                    break;
                case LastCardEventKind.Reversed:
                    plates[seat].Say(UiText.Reversed);
                    break;
                case LastCardEventKind.Called:
                    plates[seat].Say(UiText.LastCard);
                    break;
                case LastCardEventKind.Caught:
                    plates[seat].Say(UiText.Caught);
                    break;
                case LastCardEventKind.HandsSwapped:
                    plates[seat].Say(UiText.Swapped);
                    plates[happened.Target].Say(UiText.Swapped);
                    break;
                case LastCardEventKind.HandsPassed:
                    Ui.Toast(UiText.HandsPassed);
                    break;
                case LastCardEventKind.Reshuffled:
                    Ui.Toast(UiText.Reshuffled);
                    break;
                case LastCardEventKind.ChallengeWon:
                    Ui.Toast(UiText.ChallengeWon(NameOf(happened.Target), happened.Count));
                    break;
                case LastCardEventKind.ChallengeLost:
                    Ui.Toast(UiText.ChallengeLost(NameOf(seat), happened.Count));
                    break;
                case LastCardEventKind.RoundWon:
                    scoreTitle = UiText.RoundWon(players[seat].Name, players[seat].IsYou, happened.Count);
                    break;
                case LastCardEventKind.RoundTied:
                    scoreTitle = UiText.RoundTie;
                    break;
            }
        }

        private string NameOf(int seat) => players[seat].IsYou ? "You" : players[seat].Name;

        private void ShowPlayed(int place, PlayingCard card)
        {
            if (place != You) from = CentreOf(plates[place]);
            PlayingCard before = pileTop.Card;
            void Land()
            {
                pileUnder.Show(before);
                pileTop.Show(card);
            }
            if (UiMotion.Reduced) Land();
            else Fly(from, CentreOf(pileTop), pileTop.Height, card, Land);
        }

        private void ShowDrawn(int place, int count)
        {
            // One card is an ordinary turn. More is news.
            if (count > 1) plates[place].Say(UiText.Drew(count));
            if (UiMotion.Reduced) return;
            Vector2 to = CentreOf(place == You ? hand : plates[place]);
            for (int i = 0; i < count; i++) Fly(CentreOf(deckCard), to, deckCard.Height * 0.8f, null, null, i * 0.08f);
        }

        private void ShowResults()
        {
            var lines = new List<ResultLine>();
            for (int seat = 0; seat < players.Count; seat++)
            {
                int place = Game.PlaceOf(seat);
                string detail = Game.Config.IsRace ? UiText.Points(State.Scores[seat])
                    : seat == State.Winner ? "Winner" : UiText.Cards(State.Hands[seat].Count) + ", " + UiText.Points(Game.PointsIn(seat));
                lines.Add(new ResultLine(players[seat], place, players[seat].Seat, detail));
            }
            Ui.ShowResults(lines);
        }

        private void Fly(Vector2 start, Vector2 end, float height, PlayingCard? card, System.Action landed, float delay = 0f)
        {
            foreach (Flight flight in flights)
            {
                if (flight.IsActive) continue;
                flight.Start(start, end, height, card, landed, delay);
                return;
            }
            landed?.Invoke();
        }

        private void Refresh()
        {
            bool yours = State.Turn == You && !Game.IsRoundOver;
            bool canAnswer = State.Pending > 0 && Hand.Exists(Game.Fits);
            turn.text = Game.IsRoundOver ? string.Empty : yours
                ? State.Pending > 0 ? canAnswer ? UiText.Answer(State.Pending) : UiText.MustDraw(State.Pending) : UiText.YourTurn
                : State.Pending > 0 ? UiText.TurnOf(players[State.Turn].Name, State.Pending) : UiText.TurnOf(players[State.Turn].Name);
            turn.style.visibility = Game.IsRoundOver ? Visibility.Hidden : Visibility.Visible;
            turn.EnableInClassList("table__turn--yours", yours);
            deckCount.text = State.Deck.Count.ToString();
            draw.text = UiText.Draw(yours ? State.Pending : 0);
            draw.EnableInClassList("btn--off", !IsYourTurn);
            lastCard.style.display = Game.IsLegal(new LastCardMove(You, LastCardAction.CallLastCard)) ? DisplayStyle.Flex : DisplayStyle.None;
            bool isPickingSwap = State.Step == LastCardStep.PickSwap && State.Turn == You;
            for (int place = 0; place < players.Count; place++)
            {
                int seat = place;
                int left = State.Hands[seat].Count;
                plates[place].SetNumber(left.ToString(), left == 1);
                if (place == You) continue;
                if (isPickingSwap) plates[place].SetTap(players[seat].Name, () => Move(LastCardAction.PickSwap, target: seat));
                else if (State.Exposed == seat) plates[place].SetTap(UiText.Catch, () => Move(LastCardAction.Catch, target: seat));
                else plates[place].SetTap(null, null);
            }
            if (isPickingSwap) turn.text = UiText.PickSwap;

            if (markClass != null) pileMark.RemoveFromClassList(markClass);
            markClass = CardView.MarkIcon(State.Colour);
            if (markClass != null) pileMark.AddToClassList(markClass);
            pileMark.style.unityBackgroundImageTintColor = UiPalette.Card(State.Colour);
            direction.EnableInClassList("table__direction--back", State.Direction < 0);
            LayOutHand();
            Ask(Wanted());
        }

        // ---- Placing by code ----

        private void LayOutHand()
        {
            if (match == null) return;
            while (cards.Count < Hand.Count) AddHandCard();
            int count = Hand.Count;
            for (int i = 0; i < cards.Count; i++)
            {
                CardView card = cards[i];
                bool used = i < count;
                card.style.display = used ? DisplayStyle.Flex : DisplayStyle.None;
                if (!used) continue;
                Vector2 at = layout.HandCardAt(i, count, out float lean);
                card.Show(Hand[i]);
                card.style.left = at.x;
                card.style.top = at.y;
                card.style.rotate = new Rotate(lean);
                card.EnableInClassList("card--playable", CanPlay(Hand[i]));
            }
        }

        private bool CanPlay(PlayingCard card) =>
            (IsYourTurn && Game.Fits(card)) || Game.IsLegal(new LastCardMove(You, LastCardAction.JumpIn, card));

        private static void Place(VisualElement element, Rect rect)
        {
            element.style.left = rect.x;
            element.style.top = rect.y;
            element.style.width = rect.width;
            element.style.height = rect.height;
        }

        private void AddHandCard()
        {
            int index = cards.Count;
            var card = new CardView(layout.HandCard > 0f ? layout.HandCard : FirstCardHeight) { focusable = true };
            card.AddToClassList("card--hand");
            card.RegisterCallback<ClickEvent>(_ => PlayCard(index));
            card.RegisterCallback<NavigationSubmitEvent>(_ => PlayCard(index));
            cards.Add(card);
            hand.Add(card);
        }

        private Vector2 CentreOf(VisualElement element) => flightLayer.WorldToLocal(element.worldBound.center);

        /// <summary>A card on its way from one place to another. Reused.</summary>
        private sealed class Flight
        {
            private Vector2 start;
            private Vector2 end;
            private float time;
            private System.Action landed;

            public Flight()
            {
                Card.AddToClassList("card--flying");
                Stop();
            }

            public CardView Card { get; } = new CardView();
            public bool IsActive { get; private set; }

            public void Start(Vector2 startAt, Vector2 endAt, float height, PlayingCard? card, System.Action onLanded, float delay)
            {
                start = startAt;
                end = endAt;
                time = -delay;
                landed = onLanded;
                IsActive = true;
                Card.SetHeight(height);
                if (card.HasValue) Card.Show(card.Value);
                else Card.ShowBack();
                Place(0f);
                Card.style.display = delay > 0f ? DisplayStyle.None : DisplayStyle.Flex;
            }

            public void Tick(float deltaTime)
            {
                if (!IsActive) return;
                time += deltaTime;
                if (time < 0f) return;
                Card.style.display = DisplayStyle.Flex;
                float amount = Mathf.Clamp01(time * 1000f / UiMotion.CardMs);
                Place(1f - (1f - amount) * (1f - amount));
                if (amount < 1f) return;
                System.Action done = landed;
                Stop();
                done?.Invoke();
            }

            public void Stop()
            {
                IsActive = false;
                landed = null;
                Card.style.display = DisplayStyle.None;
            }

            private void Place(float amount)
            {
                Vector2 at = Vector2.Lerp(start, end, amount);
                Card.style.translate = new Translate(at.x - Card.Width * 0.5f, at.y - Card.Height * 0.5f);
            }
        }
    }
}
