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
    public sealed class LastCardScreen : GameScreen
    {
        // The arrows of the ring stick out a little.
        private const float ArrowRoom = 18f;
        private enum Question { None, Colour, Drawn, Challenge, PlayTwo, Scores }

        private const int MaxPlayers = 8;
        private const int PreparedCards = 20;
        // A deal: one card every 40 ms, a little faster when many players would make it long.
        private const float DealStart = 0.2f;
        private const float DealStep = 0.04f;
        private const float LongestDeal = 1.7f;
        private const float DealEnd = 0.45f;
        private const float DrawStep = 0.09f;
        private const int LayoutFrames = 2;
        private const int ShoutMs = 800;

        // How each new card on the pile lies, so it looks like hands put it there.
        private static readonly float[] Leans = { 2f, -5f, 6f, -2f, 4f, -7f, 0f, -4f };

        private const float TightPlate = 165f;
        private const float BigCard = 180f;

        private readonly TableLayout layout = new TableLayout();
        private readonly HandView hand;
        private readonly CardFlights flights;
        private readonly EffectsLayer effects = new EffectsLayer();
        private readonly TurnRing ring;
        private readonly DeckStack stack;
        private readonly Label shout = new Label { pickingMode = PickingMode.Ignore };
        private readonly IVisualElementScheduledItem hideShout;
        private readonly int[] arriving = new int[MaxPlayers];
        private readonly VisualElement area;
        private readonly VisualElement deck;
        private readonly VisualElement pile;
        private readonly VisualElement turnPlace;
        private readonly VisualElement yourPlace;
        private readonly VisualElement actions;
        private readonly VisualElement leftProp;
        private readonly VisualElement rightProp;
        private readonly VisualElement handPlace;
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
        private CardSpot from;
        private bool needsDeal;
        private int layoutFrames;
        private float dealLeft;
        private int lean;

        public LastCardScreen(UIService ui, VisualElement root) : base(ui, root)
        {
            area = root.Q("area");
            turnPlace = root.Q("turn-place");
            yourPlace = root.Q("you");
            actions = root.Q("actions");
            leftProp = root.Q("left-prop");
            rightProp = root.Q("right-prop");
            VisualElement opponents = root.Q("opponents");
            handPlace = root.Q("hand");
            ring = root.Q<TurnRing>("ring");
            stack = root.Q<DeckStack>("deck-stack");
            flightLayer = root.Q("flights");
            direction = root.Q("direction");
            pileMark = root.Q("pile-mark");
            deckCount = root.Q<Label>("deck-count");
            turn = root.Q<Label>("turn");
            lastCard = root.Q<Button>("last-card");
            draw = root.Q<Button>("draw");

            deck = root.Q("deck");
            deckCard = new CardView();
            deck.Insert(deck.IndexOf(stack) + 1, deckCard);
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
            Plates.Add(new PlayerPlate("icon-cards-three-fill"));
            yourPlace.Add(Plates[0]);
            for (int place = 1; place < MaxPlayers; place++)
            {
                var plate = new PlayerPlate("icon-cards-three-fill", hasFan: true);
                plate.AddToClassList("plate--opponent");
                Plates.Add(plate);
                opponents.Add(plate);
            }
            hand = new HandView(handPlace, layout, PreparedCards);
            hand.OnChosen += PlayCard;
            flights = new CardFlights(flightLayer);
            flightLayer.Add(effects);
            shout.AddToClassList("table__shout");
            flightLayer.Add(shout);
            hideShout = shout.schedule.Execute(() => shout.RemoveFromClassList("table__shout--open"));
            hideShout.Pause();
            colourPicker = MakeColourPicker();

            // Again whenever the space changes: first layout, chat panel, window.
            area.RegisterCallback<GeometryChangedEvent>(_ => OnLayoutChanged());

            draw.clicked += DrawCard;
            lastCard.clicked += CallLastCard;
        }

        /// <summary>The running game. Null before the first one.</summary>
        public LastCardMatch Match => match;

        private LastCardGame Game => match.Game;
        private LastCardState State => match.Game.State;
        private List<PlayingCard> Hand => State.Hands[You];
        private bool IsDealing => needsDeal || dealLeft > 0f;
        private bool IsYourTurn => !IsDealing && State.Turn == You && State.Step == LastCardStep.Turn;

        public override void Begin(DraftRoom room, ulong seed)
        {
            List<bool> bots = TakeSeats(room);
            for (int place = 0; place < Players.Count; place++) Plates[place].Show(Players[place], Players[place].Seat);
            flights.Stop();
            effects.Stop();
            endTimer = 0f;
            match = new LastCardMatch(LastCardMatch.ConfigFor(Ui.LastCardRules, room), bots, Ui.Timing, room.Speed, seed);
            match.OnMoved += ShowMove;
            PrepareDeal();
            Refresh();
            OnLayoutChanged();
        }

        public override void Tick(float deltaTime)
        {
            flights.Tick(deltaTime);
            hand.Tick(deltaTime);
            ring.Tick(deltaTime);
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

            if (match.IsOver)
            {
                if (endTimer <= 0f) return;
                endTimer -= deltaTime;
                if (endTimer <= 0f) ShowResults();
                return;
            }

            match.Tick(deltaTime);
            ShowLive(Game.IsRoundOver ? -1 : match.Decider, match.TimeLeft);
            if (!Ui.IsBusy && !Ui.Prompt.IsOpen) ReadKeys();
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
            Place(direction, layout.Direction);
            Place(pile, layout.Pile);
            pileTop.parent.style.width = pileTop.Width;
            Place(turnPlace, layout.Turn);
            Place(yourPlace, layout.You);
            Place(handPlace, layout.Hand);
            Place(ring, RingPlace());
            Place(actions, layout.Actions);
            actions.EnableInClassList("table__actions--row", layout.IsUpright);
            Place(leftProp, layout.LeftProp);
            Place(rightProp, layout.RightProp);
            Plates[0].SetAvatarSize(layout.YourAvatar);
            for (int i = 0; i < layout.OpponentCount; i++)
            {
                Place(Plates[i + 1], layout.Opponents[i]);
                Plates[i + 1].SetAvatarSize(layout.Avatar);
                Plates[i + 1].EnableInClassList("plate--tight", layout.Opponents[i].width < TightPlate);
            }
            shout.style.left = layout.Direction.center.x;
            shout.style.top = layout.Direction.center.y;
            hand.Place();
            if (needsDeal && layoutFrames <= 0) layoutFrames = LayoutFrames;
        }

        // Round the deck and the pile, with some cloth between.
        private Rect RingPlace()
        {
            float space = layout.PileCard * 0.3f;
            Rect piles = Rect.MinMaxRect(layout.Deck.xMin, layout.Deck.yMin, layout.Pile.xMax, layout.Deck.yMax);
            // A narrow phone has less cloth beside the piles.
            float beside = Mathf.Min(space * 1.7f, piles.x - ArrowRoom);
            return new Rect(piles.x - beside, piles.y - space * 0.75f, piles.width + beside * 2f, piles.height + space * 1.5f);
        }

        // ---- Dealing ----

        private void PrepareDeal()
        {
            needsDeal = true;
            layoutFrames = 0;
            dealLeft = 0f;
            for (int seat = 0; seat < arriving.Length; seat++) arriving[seat] = 0;
            pileTop.parent.style.visibility = pileUnder.style.visibility = Visibility.Hidden;
        }

        // Round the table, one card at a time, and then the first card of the pile.
        private void Deal()
        {
            needsDeal = false;
            int players = Players.Count;
            int total = 0;
            for (int seat = 0; seat < players; seat++) total += State.Hands[seat].Count;
            float step = Mathf.Min(DealStep, LongestDeal / Mathf.Max(1, total));
            var deckSpot = new CardSpot(CentreOf(deckCard), deckCard.Height);
            hand.ComeFrom(handPlace.WorldToLocal(deckCard.worldBound.center), deckCard.Height, DealStart, step * players);
            for (int seat = 1; seat < players; seat++)
            {
                int receiver = seat;
                int cards = State.Hands[seat].Count;
                for (int i = 0; i < cards; i++)
                {
                    arriving[seat]++;
                    flights.Fly(deckSpot, PlateSpot(seat), null, false, DealStart + (i * players + seat) * step, () => Arrive(receiver));
                }
            }
            flights.Fly(deckSpot, PileSpot(Leans[lean]), Game.Top, true, DealStart + total * step, () =>
            {
                pileTop.Show(Game.Top);
                pileTop.style.rotate = new Rotate(Leans[lean]);
                pileTop.parent.style.visibility = Visibility.Visible;
            });
            dealLeft = UiMotion.Reduced ? 0f : DealStart + total * step + DealEnd;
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
            int cards = needsDeal ? 0 : Mathf.Max(0, State.Hands[seat].Count - arriving[seat]);
            Plates[seat].SetNumber(cards.ToString(), !IsDealing && cards == 1);
            Plates[seat].SetFan(cards);
        }

        private CardSpot PlateSpot(int seat) => new CardSpot(CentreOf(Plates[seat].Portrait), layout.PileCard * 0.42f);

        private CardSpot PileSpot(float cardLean) => new CardSpot(CentreOf(pileTop), layout.PileCard, cardLean);

        // ---- Your moves ----

        private void PlayCard(int index)
        {
            if (IsDealing || index >= Hand.Count || Game.IsRoundOver) return;
            PlayingCard card = Hand[index];
            // Read before playing: the hand closes up straight away.
            CardSpot spot = hand.SpotOf(index);
            from = new CardSpot(flightLayer.WorldToLocal(handPlace.LocalToWorld(spot.Centre)), spot.Height, spot.Lean);
            if (match.Submit(new LastCardMove(You, LastCardAction.JumpIn, card))) return;
            if (!IsYourTurn) Refuse(index, UiText.NotYourTurn);
            else if (!Game.Fits(card)) Refuse(index, UiText.NoMatch);
            else if (Game.IsLegal(new LastCardMove(You, LastCardAction.PlayTwo, card)))
            {
                twin = card;
                Ask(Question.PlayTwo);
            }
            else Move(LastCardAction.Play, card);
        }

        private void Refuse(int index, string why)
        {
            hand.Refuse(index);
            Ui.Toast(why);
        }

        private void DrawCard()
        {
            if (IsDealing) return;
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
            if (IsDealing) return Question.None;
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
                        UiText.ChallengeText(Players[State.Accused].Name, rules.WildDrawFour, rules.WildDrawFour + rules.LostChallengeExtra),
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
            from = new CardSpot(CentreOf(handPlace), layout.HandCard);
            asked = Question.None;
            Move(action, card);
        }

        private void FillScores()
        {
            scores.Clear();
            var order = new List<int>();
            for (int seat = 0; seat < Players.Count; seat++) order.Add(seat);
            order.Sort((a, b) => State.Scores[a] != State.Scores[b] ? State.Scores[b].CompareTo(State.Scores[a]) : a.CompareTo(b));
            foreach (int seat in order)
            {
                var row = new VisualElement();
                row.AddToClassList("row");
                row.AddToClassList("score");
                row.Add(new AvatarView { Avatar = Players[seat].Avatar, Seat = Players[seat].Seat });
                var who = new Label(Players[seat].IsYou ? "You" : Players[seat].Name) { enableRichText = false };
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
            if (!match.IsOver) return;
            endTimer = EndPause;
            if (State.Winner >= 0) effects.Pop(CentreOf(Plates[State.Winner].Portrait), layout.PileCard, UiPalette.Gold, UiPalette.Seat(Players[State.Winner].Seat));
        }

        private void ShowEvent(LastCardEvent happened)
        {
            int seat = happened.Seat;
            switch (happened.Kind)
            {
                case LastCardEventKind.RoundStarted:
                    flights.Stop();
                    PrepareDeal();
                    layoutFrames = 1;
                    break;
                case LastCardEventKind.Played:
                    ShowPlayed(seat, happened.Card);
                    break;
                case LastCardEventKind.Drew:
                    ShowDrawn(seat, happened.Count);
                    break;
                case LastCardEventKind.Passed:
                    Plates[seat].Say(UiText.Passed);
                    break;
                case LastCardEventKind.Skipped:
                    Plates[seat].Say(UiText.Skipped);
                    Plates[seat].Shake();
                    break;
                case LastCardEventKind.Reversed:
                    Plates[seat].Say(UiText.Reversed);
                    break;
                case LastCardEventKind.Called:
                    Plates[seat].Say(UiText.LastCard);
                    break;
                case LastCardEventKind.Caught:
                    Plates[seat].Say(UiText.Caught);
                    Plates[seat].Shake();
                    break;
                case LastCardEventKind.HandsSwapped:
                    Plates[seat].Say(UiText.Swapped);
                    Plates[happened.Target].Say(UiText.Swapped);
                    if (seat == You || happened.Target == You) TakeHandFrom(seat == You ? happened.Target : seat);
                    break;
                case LastCardEventKind.HandsPassed:
                    Ui.Toast(UiText.HandsPassed);
                    TakeHandFrom(State.Direction > 0 ? Players.Count - 1 : 1);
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
                    scoreTitle = UiText.RoundWon(Players[seat].Name, Players[seat].IsYou, happened.Count);
                    break;
                case LastCardEventKind.RoundTied:
                    scoreTitle = UiText.RoundTie;
                    break;
            }
        }

        private string NameOf(int seat) => Players[seat].IsYou ? "You" : Players[seat].Name;

        private void ShowPlayed(int place, PlayingCard card)
        {
            float before = Leans[lean];
            lean = (lean + 1) % Leans.Length;
            float after = Leans[lean];
            flights.Fly(place == You ? from : PlateSpot(place), PileSpot(after), card, place != You, 0f, () =>
            {
                pileUnder.Show(pileTop.Card);
                pileUnder.style.rotate = new Rotate(before);
                pileUnder.style.visibility = pileTop.parent.style.visibility = Visibility.Visible;
                pileTop.Show(card);
                pileTop.style.rotate = new Rotate(after);
                ShowLanding(card);
            });
        }

        // Cards that do something land with a splash and a word.
        private void ShowLanding(PlayingCard card)
        {
            if (card.Kind == CardKind.Number) return;
            effects.Pop(CentreOf(pileTop), layout.PileCard * 0.85f, card.IsWild ? UiPalette.Gold : UiPalette.Card(card.Colour), UiPalette.Cream);
            string word = card.Kind switch
            {
                CardKind.Skip => UiText.SkipShout,
                CardKind.Reverse => UiText.ReverseShout,
                CardKind.DrawTwo => UiText.Drew(Game.Config.DrawTwo),
                CardKind.WildDrawFour => UiText.Drew(Game.Config.WildDrawFour),
                _ => null
            };
            if (word != null) Shout(word, card.IsWild ? UiPalette.Gold : UiPalette.Card(card.Colour));
        }

        private void Shout(string word, Color colour)
        {
            shout.text = word;
            shout.style.color = UiPalette.Cream;
            shout.style.unityTextOutlineColor = Color.Lerp(colour, UiPalette.Ink, 0.55f);
            shout.AddToClassList("table__shout--open");
            hideShout.ExecuteLater(ShoutMs);
        }

        // A swapped hand comes from the player who had it.
        private void TakeHandFrom(int seat) =>
            hand.ComeFrom(handPlace.WorldToLocal(Plates[seat].Portrait.worldBound.center), layout.PileCard * 0.42f, 0f, DealStep);

        private void ShowDrawn(int place, int count)
        {
            // One card is an ordinary turn. More is news.
            if (count > 1) Plates[place].Say(UiText.Drew(count));
            if (place == You)
            {
                hand.ComeFrom(handPlace.WorldToLocal(deckCard.worldBound.center), deckCard.Height, 0f, DrawStep);
                return;
            }
            for (int i = 0; i < count; i++)
            {
                arriving[place]++;
                flights.Fly(new CardSpot(CentreOf(deckCard), deckCard.Height), PlateSpot(place), null, false, i * DrawStep, () => Arrive(place));
            }
        }

        private void ShowResults()
        {
            var lines = new List<ResultLine>();
            for (int seat = 0; seat < Players.Count; seat++)
            {
                int place = Game.PlaceOf(seat);
                string detail = Game.Config.IsRace ? UiText.Points(State.Scores[seat])
                    : seat == State.Winner ? "Winner" : UiText.Cards(State.Hands[seat].Count) + ", " + UiText.Points(Game.PointsIn(seat));
                lines.Add(new ResultLine(Players[seat], place, Players[seat].Seat, detail));
            }
            Ui.ShowResults(lines);
        }

        private void Refresh()
        {
            bool isQuiet = Game.IsRoundOver || IsDealing;
            bool yours = State.Turn == You && !isQuiet;
            bool canAnswer = State.Pending > 0 && Hand.Exists(Game.Fits);
            turn.text = isQuiet ? string.Empty : yours
                ? State.Pending > 0 ? canAnswer ? UiText.Answer(State.Pending) : UiText.MustDraw(State.Pending) : UiText.YourTurn
                : State.Pending > 0 ? UiText.TurnOf(Players[State.Turn].Name, State.Pending) : UiText.TurnOf(Players[State.Turn].Name);
            turn.style.visibility = isQuiet ? Visibility.Hidden : Visibility.Visible;
            turn.EnableInClassList("table__turn--yours", yours);
            deckCount.text = State.Deck.Count.ToString();
            stack.Count = State.Deck.Count;
            draw.text = UiText.Draw(yours ? State.Pending : 0);
            // With nothing to play, drawing is the move to make.
            bool mustDraw = IsYourTurn && !Hand.Exists(Game.Fits);
            draw.EnableInClassList("btn--primary", mustDraw);
            draw.EnableInClassList("btn--secondary", !mustDraw);
            draw.EnableInClassList("btn--off", !IsYourTurn);
            lastCard.style.display = Game.IsLegal(new LastCardMove(You, LastCardAction.CallLastCard)) ? DisplayStyle.Flex : DisplayStyle.None;
            bool isPickingSwap = State.Step == LastCardStep.PickSwap && State.Turn == You;
            for (int place = 0; place < Players.Count; place++)
            {
                int seat = place;
                ShowCount(seat);
                if (place == You) continue;
                if (isPickingSwap) Plates[place].SetTap(Players[seat].Name, () => Move(LastCardAction.PickSwap, target: seat));
                else if (State.Exposed == seat) Plates[place].SetTap(UiText.Catch, () => Move(LastCardAction.Catch, target: seat));
                else Plates[place].SetTap(null, null);
            }
            if (isPickingSwap) turn.text = UiText.PickSwap;

            if (markClass != null) pileMark.RemoveFromClassList(markClass);
            markClass = CardView.MarkIcon(State.Colour);
            if (markClass != null) pileMark.AddToClassList(markClass);
            pileMark.style.display = markClass != null && !IsDealing ? DisplayStyle.Flex : DisplayStyle.None;
            pileMark.style.unityBackgroundImageTintColor = UiPalette.Card(State.Colour);
            direction.EnableInClassList("table__direction--back", State.Direction < 0);
            ring.Direction = State.Direction;
            ring.Colour = markClass != null && !IsDealing ? UiPalette.Card(State.Colour) : UiPalette.Gold;
            hand.Show(needsDeal ? System.Array.Empty<PlayingCard>() : (IReadOnlyList<PlayingCard>)Hand, CanPlay);
            Ask(Wanted());
        }

        private bool CanPlay(PlayingCard card) =>
            !IsDealing && ((IsYourTurn && Game.Fits(card)) || Game.IsLegal(new LastCardMove(You, LastCardAction.JumpIn, card)));

        private Vector2 CentreOf(VisualElement element) => flightLayer.WorldToLocal(element.worldBound.center);
    }
}
