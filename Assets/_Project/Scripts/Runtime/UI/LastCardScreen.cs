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

        // How each new card on the pile lies, so it looks like hands put it there.
        private static readonly float[] Leans = { 2f, -5f, 6f, -2f, 4f, -7f, 0f, -4f };

        // A finger needs a strip of card this wide, in browser pixels. On thinner ones the first tap only raises the card.
        private const float FingerStrip = 45f;

        // The table stays in view this long before the scoreboard covers it.
        private const float ScorePause = 1.3f;

        private const float TightPlate = 165f;
        private const float BigCard = 180f;

        private readonly TableLayout layout = new TableLayout();
        private readonly HandView<PlayingCard, CardView> hand;
        private readonly CardFlights<PlayingCard, CardView> flights;
        private readonly EffectsLayer effects = new EffectsLayer();
        private readonly TurnRing ring;
        private readonly DeckStack stack;
        private readonly ShoutLabel shout = new ShoutLabel();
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
        private readonly VisualElement drawnCard = new VisualElement();
        private readonly Button playOne;
        private readonly Button callFirst;
        private readonly VisualElement scores = new VisualElement();
        private readonly List<PlayingCard> sorted = new List<PlayingCard>();
        private readonly List<PlayingCard> noCards = new List<PlayingCard>();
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
        private int raised = -1;
        private float scoresIn;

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
            hand = new HandView<PlayingCard, CardView>(handPlace, layout, PreparedCards);
            hand.OnChosen += PlayCard;
            flights = new CardFlights<PlayingCard, CardView>(flightLayer);
            flightLayer.Add(effects);
            flightLayer.Add(shout);
            colourPicker = MakeColourPicker();
            playOne = PromptButton(UiText.OneCard, () =>
            {
                Ui.Prompt.Hide();
                PlayFromPrompt(LastCardAction.Play, twin);
            });
            callFirst = PromptButton(UiText.LastCard, CallLastCard);
            drawnCard.AddToClassList("drawn-card");
            drawnCard.Add(bigCard);
            drawnCard.Add(playOne);
            drawnCard.Add(callFirst);

            // Again whenever the space changes: first layout, chat panel, window.
            area.RegisterCallback<GeometryChangedEvent>(_ => OnLayoutChanged());

            draw.clicked += DrawCard;
            lastCard.clicked += CallLastCard;
        }

        /// <summary>The running game. Null before the first one.</summary>
        public LastCardMatch Match => match;

        private LastCardGame Game => match.Game;
        private LastCardState State => match.Game.State;
        
        // Whoever only watches sees nobody's cards.
        private List<PlayingCard> Hand => You >= 0 ? State.Hands[You] : noCards;
        private bool IsDealing => needsDeal || dealLeft > 0f;
        private bool IsYourTurn => !IsDealing && State.Turn == You && State.Step == LastCardStep.Turn;

        public override void Begin(DraftRoom room, ulong seed)
        {
            List<bool> bots = TakeSeats(room);
            for (int seat = 0; seat < Players.Count; seat++) Plates[seat].Show(Players[seat], Players[seat].Seat);
            flights.Stop();
            effects.Stop();
            endTimer = scoresIn = 0f;
            asked = Question.None;
            scoreTitle = UiText.Scores;
            Raise(-1);
            match = new LastCardMatch(LastCardMatch.ConfigFor(Ui.LastCardRules, room), bots, Ui.Timing, room.Speed, seed);
            match.OnMoved += ShowMove;
            Follow(match);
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

            if (scoresIn > 0f && (scoresIn -= deltaTime) <= 0f) Ask(Wanted());

            if (match.IsOver)
            {
                if (endTimer <= 0f) return;
                endTimer -= deltaTime;
                if (endTimer <= 0f) ShowResults();
                return;
            }

            match.Tick(deltaTime);
            ShowLive(Game.IsRoundOver || IsDealing ? -1 : match.Decider, match.TimeLeft, match.SecondsLeft);
            if (!Ui.IsBusy || Ui.CanAnswer) ReadKeys();
        }

        public override void AskAgain()
        {
            asked = Question.None;
            if (match != null && !match.IsOver) Ask(Wanted());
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
            Plates[Near].SetAvatarSize(layout.YourAvatar);
            for (int i = 0; i < layout.OpponentCount; i++)
            {
                PlayerPlate plate = Plates[SeatAt(i + 1)];
                Place(plate, layout.Opponents[i]);
                plate.SetAvatarSize(layout.Avatar);
                plate.EnableInClassList("plate--tight", layout.Opponents[i].width < TightPlate);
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
            Sound(SoundId.Shuffle);
            int players = Players.Count;
            int total = 0;
            for (int seat = 0; seat < players; seat++) total += State.Hands[seat].Count;
            float step = Mathf.Min(DealStep, LongestDeal / Mathf.Max(1, total));
            var deckSpot = new CardSpot(CentreOf(deckCard), deckCard.Height);
            hand.ComeFrom(handPlace.WorldToLocal(deckCard.worldBound.center), deckCard.Height, DealStart, step * players);
            for (int seat = 0; seat < players; seat++)
            {
                if (seat == You) continue;
                int receiver = seat;
                int cards = State.Hands[seat].Count;
                for (int i = 0; i < cards; i++)
                {
                    arriving[seat]++;
                    flights.Fly(deckSpot, PlateSpot(seat), null, false, DealStart + (i * players + PlaceOf(seat)) * step, () => Arrive(receiver));
                }
            }
            flights.Fly(deckSpot, PileSpot(Leans[lean]), Game.Top, true, DealStart + total * step, () =>
            {
                Sound(SoundId.CardPlay);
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
            if (IsDealing || index >= sorted.Count || Game.IsRoundOver) return;
            PlayingCard card = sorted[index];
            bool isThin = layout.HandStrip(sorted.Count) * Ui.Fit.Scale < FingerStrip;
            if (isThin && hand.WasTouched && !hand.WasDragged && raised != index && CanPlay(card))
            {
                Raise(index);
                turn.text = UiText.TapToRaise;
                return;
            }
            // Read before playing: the hand closes up straight away.
            CardSpot spot = hand.SpotOf(index);
            from = new CardSpot(flightLayer.WorldToLocal(handPlace.LocalToWorld(spot.Centre)), spot.Height, spot.Lean);
            if (match.Submit(new LastCardMove(You, LastCardAction.JumpIn, card))) return;
            if (IsPickingSwap) Refuse(index, UiText.PickSwap);
            else if (!IsYourTurn)
            {
                Raise(-1);
                hand.Refuse(index);
                Nudge(turn);
            }
            else if (!Game.Fits(card)) Refuse(index, State.Pending > 0 ? UiText.OnlyStack : UiText.NoMatch);
            else if (Game.IsLegal(new LastCardMove(You, LastCardAction.PlayTwo, card)))
            {
                twin = card;
                Ask(Question.PlayTwo);
            }
            else if (Move(LastCardAction.Play, card) && match.IsOnline) Raise(index);
        }

        private bool IsPickingSwap => State.Step == LastCardStep.PickSwap && State.Turn == You;

        private void Raise(int index)
        {
            raised = index;
            hand.Raise(index);
        }

        private void Refuse(int index, string why)
        {
            Raise(-1);
            hand.Refuse(index);
            Sound(SoundId.Refused);
            Ui.Toast(why);
        }

        private void DrawCard()
        {
            if (IsDealing) return;
            if (IsYourTurn && Move(LastCardAction.Draw)) return;
            if (IsPickingSwap) Ui.Toast(UiText.PickSwap);
            else Nudge(turn);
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
            // These two are a race, so a question on the table does not stop them.
            if (GameInput.CallPressed) CallLastCard();
            if (GameInput.CatchPressed && State.Exposed >= 0 && State.Exposed != You) Move(LastCardAction.Catch, target: State.Exposed);
            if (Ui.Prompt.IsOpen)
            {
                for (int i = 0; i < 4 && asked == Question.Colour; i++)
                {
                    if (GameInput.ChoicePressed(i, false)) Move(LastCardAction.PickColour, colour: (CardColour)i);
                }
                return;
            }
            if (IsPickingSwap)
            {
                for (int place = 1; place < Players.Count && IsPickingSwap; place++)
                {
                    if (GameInput.ChoicePressed(place - 1, false)) Move(LastCardAction.PickSwap, target: SeatAt(place));
                }
                return;
            }
            if (!IsYourTurn) return;
            if (GameInput.DrawPressed)
            {
                DrawCard();
                return;
            }
            int nth = 0;
            for (int i = 0; i < sorted.Count; i++)
            {
                if (!Game.Fits(sorted[i])) continue;
                if (GameInput.ChoicePressed(nth++, false))
                {
                    raised = i;
                    PlayCard(i);
                    return;
                }
            }
        }

        // ---- The game's questions to you ----

        private Question Wanted()
        {
            if (IsDealing) return Question.None;
            if (State.Step == LastCardStep.RoundOver) return scoresIn > 0f ? Question.None : Question.Scores;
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
                    playOne.style.display = DisplayStyle.None;
                    prompt.Show(UiText.DrewCard, string.Empty, UiText.PlayIt, () => PlayFromPrompt(LastCardAction.Play, State.Drawn), UiText.KeepIt,
                        content: drawnCard, onSecondary: () => Move(LastCardAction.Keep), secondaryCommits: true);
                    break;
                case Question.PlayTwo:
                    bigCard.Show(twin);
                    playOne.style.display = DisplayStyle.Flex;
                    prompt.Show(UiText.PlayTwo, string.Empty, UiText.BothCards, () => PlayFromPrompt(LastCardAction.PlayTwo, twin), UiText.Back,
                        content: drawnCard, onSecondary: () => asked = Question.None);
                    break;
                case Question.Challenge:
                    LastCardConfig rules = Game.Config;
                    prompt.Show(UiText.ChallengeTitle,
                        UiText.ChallengeText(Players[State.Accused].Name, State.ColourBefore, rules.WildDrawFour, rules.WildDrawFour + rules.LostChallengeExtra),
                        UiText.Challenge, () => Move(LastCardAction.Challenge), UiText.Draw(rules.WildDrawFour), onSecondary: () => Move(LastCardAction.Draw), secondaryCommits: true);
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
            // Eight rows are higher than a phone on its side.
            scores.EnableInClassList("scores--two", Players.Count > 4 && Ui.Fit.IsCompact && !Ui.Fit.IsUpright);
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

        private static Button PromptButton(string text, System.Action tapped)
        {
            var button = new Button(tapped) { text = text };
            button.RemoveFromClassList(Button.ussClassName);
            button.AddToClassList("btn");
            button.AddToClassList("btn--secondary");
            return button;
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
            Raise(-1);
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
                    ShowPlayed(seat, happened.Card, happened.Count);
                    break;
                case LastCardEventKind.ColourPicked:
                    shout.Show(UiText.ColourShout(happened.Card.Colour), UiPalette.Card(happened.Card.Colour));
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
                    Sound(SoundId.LastCard);
                    Plates[seat].Say(UiText.LastCard);
                    break;
                case LastCardEventKind.Caught:
                    Sound(SoundId.Capture);
                    Plates[seat].Say(UiText.Caught);
                    Plates[seat].Shake();
                    break;
                case LastCardEventKind.HandsSwapped:
                    Sound(SoundId.Shuffle);
                    Plates[seat].Say(UiText.Swapped);
                    Plates[happened.Target].Say(UiText.Swapped);
                    if (seat == You || happened.Target == You) TakeHandFrom(seat == You ? happened.Target : seat);
                    break;
                case LastCardEventKind.HandsPassed:
                    Sound(SoundId.Shuffle);
                    Ui.Toast(UiText.HandsPassed);
                    TakeHandFrom(SeatAt(State.Direction > 0 ? Players.Count - 1 : 1));
                    break;
                case LastCardEventKind.Reshuffled:
                    Sound(SoundId.Shuffle);
                    // Who won a challenge matters more.
                    if (!HasChallengeNews()) Ui.Toast(UiText.Reshuffled);
                    break;
                case LastCardEventKind.ChallengeWon:
                    Sound(SoundId.Vote);
                    Ui.Toast(UiText.ChallengeWon(NameOf(happened.Target), happened.Target == You, happened.Count));
                    break;
                case LastCardEventKind.ChallengeLost:
                    Sound(SoundId.Vote);
                    Ui.Toast(UiText.ChallengeLost(NameOf(seat), seat == You, happened.Count));
                    break;
                case LastCardEventKind.RoundWon:
                    // The last round leads to the results, which have their own.
                    if (!match.IsOver) Sound(You < 0 || seat == You ? SoundId.Win : SoundId.Lose);
                    WaitForScores();
                    scoreTitle = UiText.RoundWon(Players[seat].Name, Players[seat].IsYou, happened.Count);
                    break;
                case LastCardEventKind.RoundTied:
                    WaitForScores();
                    scoreTitle = UiText.RoundTie;
                    break;
            }
        }

        private void WaitForScores()
        {
            scoresIn = ScorePause;
            match.Hold(ScorePause);
        }

        private bool HasChallengeNews()
        {
            foreach (LastCardEvent happened in Game.Events)
            {
                if (happened.Kind is LastCardEventKind.ChallengeWon or LastCardEventKind.ChallengeLost) return true;
            }
            return false;
        }

        private string NameOf(int seat) => Players[seat].IsYou ? "You" : Players[seat].Name;

        private void ShowPlayed(int place, PlayingCard card, int copies)
        {
            for (int copy = 1; copy <= copies; copy++) ShowPlayed(place, card, (copy - 1) * DrawStep, copy == copies ? copies : 0);
        }

        // The last copy tells what they do together.
        private void ShowPlayed(int place, PlayingCard card, float delay, int landing)
        {
            float before = Leans[lean];
            lean = (lean + 1) % Leans.Length;
            float after = Leans[lean];
            flights.Fly(place == You ? from : PlateSpot(place), PileSpot(after), card, place != You, delay, () =>
            {
                pileUnder.Show(pileTop.Card);
                pileUnder.style.rotate = new Rotate(before);
                pileUnder.style.visibility = pileTop.parent.style.visibility = Visibility.Visible;
                pileTop.Show(card);
                pileTop.style.rotate = new Rotate(after);
                Sound(SoundId.CardPlay, place);
                if (landing > 0) ShowLanding(place, card, landing);
            });
        }

        // Cards that do something land with a splash and a word.
        private void ShowLanding(int place, PlayingCard card, int copies)
        {
            if (card.Kind == CardKind.Number) return;
            Sound(SoundId.SpecialCard, place);
            effects.Pop(CentreOf(pileTop), layout.PileCard * 0.85f, card.IsWild ? UiPalette.Gold : UiPalette.Card(card.Colour), UiPalette.Cream);
            string word = card.Kind switch
            {
                CardKind.Skip => UiText.SkipShout,
                CardKind.Reverse => UiText.ReverseShout,
                CardKind.DrawTwo => UiText.Drew(Game.Config.DrawTwo * copies),
                CardKind.WildDrawFour => UiText.Drew(Game.Config.WildDrawFour),
                _ => null
            };
            if (word != null) shout.Show(word, card.IsWild ? UiPalette.Gold : UiPalette.Card(card.Colour));
        }

        // A swapped hand comes from the player who had it.
        private void TakeHandFrom(int seat) =>
            hand.ComeFrom(handPlace.WorldToLocal(Plates[seat].Portrait.worldBound.center), layout.PileCard * 0.42f, 0f, DealStep);

        private void ShowDrawn(int place, int count)
        {
            // One card is an ordinary turn. More is news.
            if (count > 1) Plates[place].Say(UiText.Drew(count));
            // A short riffle leaves room for the next turn even after a large penalty.
            int heard = Mathf.Min(count, UiMotion.Reduced ? 1 : 4);
            for (int i = 0; i < heard; i++) Sound(SoundId.CardDraw, place, i * DrawStep);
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

        protected override void ShowResults()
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
            if (mustDraw && State.Pending == 0) turn.text = "Draw a card";
            draw.EnableInClassList("btn--primary", mustDraw);
            draw.EnableInClassList("btn--secondary", !mustDraw);
            draw.EnableInClassList("btn--off", !IsYourTurn);
            // It keeps its place while it is hidden: Draw must not slide under a finger that taps twice.
            bool canCall = Game.IsLegal(new LastCardMove(You, LastCardAction.CallLastCard));
            lastCard.style.visibility = canCall ? Visibility.Visible : Visibility.Hidden;
            lastCard.EnableInClassList("action-ready", canCall);
            callFirst.style.display = canCall ? DisplayStyle.Flex : DisplayStyle.None;
            bool isPickingSwap = IsPickingSwap;
            for (int i = 0; i < Players.Count; i++)
            {
                int seat = i;
                ShowCount(seat);
                if (seat != You && isPickingSwap) Plates[seat].SetTap(Players[seat].Name, () => Move(LastCardAction.PickSwap, target: seat));
                else if (seat != You && You >= 0 && State.Exposed == seat) Plates[seat].SetTap(UiText.Catch, () => Move(LastCardAction.Catch, target: seat));
                else Plates[seat].SetTap(null, null);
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
            sorted.Clear();
            if (!needsDeal) sorted.AddRange(Hand);
            sorted.Sort((a, b) => OrderOf(a).CompareTo(OrderOf(b)));
            hand.Show(sorted, CanPlay);
            Ask(Wanted());
        }

        // By colour and then by number, with the wild cards at the end.
        private static int OrderOf(PlayingCard card) => ((int)card.Colour * 6 + (int)card.Kind) * 10 + card.Number;

        private bool CanPlay(PlayingCard card) =>
            !IsDealing && ((IsYourTurn && Game.Fits(card)) || Game.IsLegal(new LastCardMove(You, LastCardAction.JumpIn, card)));

        private Vector2 CentreOf(VisualElement element) => flightLayer.WorldToLocal(element.worldBound.center);
    }
}
