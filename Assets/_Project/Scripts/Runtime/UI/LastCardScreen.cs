using System.Collections.Generic;
using BaseGame.Core;
using BaseGame.Gameplay.Draft;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>The Last Card table: opponents, deck and pile, your hand, and cards flying between them.</summary>
    public sealed class LastCardScreen : UiScreen
    {
        private const int HandSize = 7;
        private const float TurnLength = 20f;
        private const int MaxPlayers = 8;
        private const int PreparedCards = 20;
        private const int FlightCount = 6;
        private const float EndPause = 1.4f;
        private const float PhoneHandCard = 170f;
        private const float DesktopHandCard = 220f;
        private const float PhonePileCard = 150f;
        private const float DesktopPileCard = 240f;
        private const float Lift = 24f;

        private readonly DraftTable table = new DraftTable(HandSize, TurnLength);
        private readonly List<DraftPlayer> players = new List<DraftPlayer>();
        private readonly List<PlayerPlate> plates = new List<PlayerPlate>();
        private readonly List<CardView> cards = new List<CardView>();
        private readonly Flight[] flights = new Flight[FlightCount];
        private readonly VisualElement opponents;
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
        private string markClass;
        private float endTimer;
        private bool pickerOpen;
        private Vector2 from;

        public LastCardScreen(UIService ui, VisualElement root) : base(ui, root)
        {
            opponents = root.Q("opponents");
            hand = root.Q("hand");
            flightLayer = root.Q("flights");
            direction = root.Q("direction");
            pileMark = root.Q("pile-mark");
            deckCount = root.Q<Label>("deck-count");
            turn = root.Q<Label>("turn");
            lastCard = root.Q<Button>("last-card");
            draw = root.Q<Button>("draw");

            VisualElement deck = root.Q("deck");
            deckCard = new CardView();
            deck.Insert(1, deckCard);
            deck.RegisterCallback<ClickEvent>(_ => DrawCard());
            VisualElement pile = root.Q("pile");
            pileUnder = new CardView();
            pileUnder.AddToClassList("table__pile-under");
            pileTop = new CardView();
            pileTop.AddToClassList("table__pile-top");
            pile.Insert(1, pileUnder);
            pile.Insert(2, pileTop);

            // Everything that appears during a game is made here, once.
            plates.Add(new PlayerPlate(false));
            root.Q("you").Add(plates[0]);
            for (int place = 1; place < MaxPlayers; place++)
            {
                var plate = new PlayerPlate(true);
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

            // Placed by code, so again whenever the room for them changes (first layout, chat panel, window).
            opponents.RegisterCallback<GeometryChangedEvent>(_ => LayOutOpponents());
            hand.RegisterCallback<GeometryChangedEvent>(_ => LayOutHand());

            draw.clicked += DrawCard;
            lastCard.clicked += () =>
            {
                ui.Link.SendQuick(UiText.LastCardQuick);
                ui.Toast("You called " + UiText.LastCard);
            };

            table.OnPlayed += HandlePlayed;
            table.OnDrawn += HandleDrawn;
            table.OnTurnChanged += Refresh;
            table.OnFinished += _ => endTimer = EndPause;
        }

        public override bool HasTopBar => true;
        public override string Title => UiText.GameName(BoardGame.LastCard);
        private float HandCard => Ui.IsPhone ? PhoneHandCard : DesktopHandCard;

        /// <summary>The running game, for tests and the screenshot tool.</summary>
        public DraftTable Table => table;

        /// <summary>Deals a new game to everyone in the room. You sit at place 0, the others follow by seat.</summary>
        public void Begin(DraftRoom room, int seed)
        {
            players.Clear();
            for (int i = 0; i < MaxPlayers; i++)
            {
                DraftPlayer player = room.AtSeat((room.You.Seat + i) % MaxPlayers);
                if (player != null) players.Add(player);
            }
            for (int place = 0; place < plates.Count; place++)
            {
                plates[place].style.display = place < players.Count ? DisplayStyle.Flex : DisplayStyle.None;
                if (place < players.Count) plates[place].Show(players[place]);
            }
            foreach (Flight flight in flights) flight.Stop();
            endTimer = 0f;
            table.Deal(players.Count, seed);
            pileUnder.ShowBack();
            pileTop.Show(table.Top);
            Refresh();
            OnLayoutChanged();
        }

        public override void OnHide() => ClosePicker();

        public override void ShowEmote(string playerId, string emote)
        {
            int place = players.FindIndex(player => player.Id == playerId);
            if (place >= 0) plates[place].ShowEmote(emote);
        }

        public override void Tick(float deltaTime)
        {
            foreach (Flight flight in flights) flight.Tick(deltaTime);

            if (table.IsFinished)
            {
                if (endTimer <= 0f) return;
                endTimer -= deltaTime;
                if (endTimer <= 0f) Ui.ShowResults(players, table.Counts);
                return;
            }

            table.Tick(deltaTime);
            for (int place = 0; place < players.Count; place++)
            {
                plates[place].SetLive(players[place].IsSpeaking && !players[place].IsMutedForMe, place == table.Turn ? table.TurnLeft : -1f);
            }
            if (!UiMotion.Reduced) direction.style.rotate = new Rotate(Time.unscaledTime * 24f * table.Direction % 360f);
            if (table.IsYourTurn && !Ui.IsBusy) ReadNumberKeys();
        }

        public override void OnLayoutChanged()
        {
            float pileHeight = Ui.IsPhone ? PhonePileCard : DesktopPileCard;
            deckCard.SetHeight(pileHeight);
            pileUnder.SetHeight(pileHeight);
            pileTop.SetHeight(pileHeight);
            foreach (CardView card in cards) card.SetHeight(HandCard);
            LayOutOpponents();
            LayOutHand();
        }

        // ---- Your moves ----

        private void PlayCard(int index)
        {
            if (index >= table.Hand.Count) return;
            if (!table.IsYourTurn)
            {
                if (!table.IsFinished) Ui.Toast(UiText.NotYourTurn);
                return;
            }
            if (!table.IsPlayable(table.Hand[index]))
            {
                Ui.Toast(UiText.NoMatch);
                return;
            }
            // Read before playing: the hand closes up straight away.
            from = CentreOf(cards[index]);
            table.Play(index);
            if (table.IsPickingColour) OpenPicker();
            Refresh();
        }

        private void DrawCard()
        {
            if (!table.Draw() && !table.IsFinished) Ui.Toast(UiText.NotYourTurn);
        }

        private void ReadNumberKeys()
        {
            int nth = 0;
            for (int i = 0; i < table.Hand.Count; i++)
            {
                if (!table.IsPlayable(table.Hand[i])) continue;
                if (GameInput.ChoicePressed(nth++, false))
                {
                    PlayCard(i);
                    return;
                }
            }
        }

        private void OpenPicker()
        {
            pickerOpen = true;
            Ui.Dialog.Show(UiText.PickColour, string.Empty, null, null, null, content: colourPicker);
        }

        private void ClosePicker()
        {
            if (!pickerOpen) return;
            pickerOpen = false;
            Ui.Dialog.Hide();
        }

        private VisualElement MakeColourPicker()
        {
            var row = new VisualElement();
            row.AddToClassList("colour-picker");
            for (int i = 0; i < 4; i++)
            {
                var colour = (CardColour)i;
                var button = new Button(() => table.PickColour(colour)) { tooltip = colour.ToString() };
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

        private void HandlePlayed(int place, DraftCard card)
        {
            if (place != 0) from = CentreOf(plates[place]);
            DraftCard before = pileTop.Card;
            void Land()
            {
                pileUnder.Show(before);
                pileTop.Show(card);
            }
            if (UiMotion.Reduced) Land();
            else Fly(from, CentreOf(pileTop), pileTop.Height, card, Land);
        }

        private void HandleDrawn(int place, int count)
        {
            if (UiMotion.Reduced) return;
            Vector2 to = CentreOf(place == 0 ? hand : plates[place]);
            for (int i = 0; i < count; i++) Fly(CentreOf(deckCard), to, deckCard.Height * 0.8f, null, null, i * 0.08f);
        }

        private void Fly(Vector2 start, Vector2 end, float height, DraftCard? card, System.Action landed, float delay = 0f)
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
            if (!table.IsPickingColour) ClosePicker();
            bool yours = table.IsYourTurn;
            turn.text = table.IsPickingColour ? UiText.PickColour : yours ? UiText.YourTurn : UiText.TurnOf(players[table.Turn].Name);
            turn.EnableInClassList("table__turn--yours", yours || table.IsPickingColour);
            deckCount.text = table.DeckCount.ToString();
            draw.EnableInClassList("btn--off", !yours);
            lastCard.style.display = table.Counts[0] is 1 or 2 ? DisplayStyle.Flex : DisplayStyle.None;
            for (int place = 0; place < players.Count; place++) plates[place].SetCards(table.Counts[place]);

            if (markClass != null) pileMark.RemoveFromClassList(markClass);
            markClass = CardView.MarkIcon(table.ColourInPlay);
            if (markClass != null) pileMark.AddToClassList(markClass);
            pileMark.style.unityBackgroundImageTintColor = UiPalette.Card(table.ColourInPlay);
            direction.EnableInClassList("table__direction--back", table.Direction < 0);
            LayOutHand();
        }

        // ---- Placing by code ----

        private void LayOutHand()
        {
            while (cards.Count < table.Hand.Count) AddHandCard();
            bool yours = table.IsYourTurn;
            int count = table.Hand.Count;
            float room = hand.resolvedStyle.width;
            if (float.IsNaN(room) || room <= 0f) room = 600f;
            float width = HandCard * 5f / 7f;
            float step = count > 1 ? Mathf.Min(width * 0.82f, (room - width) / (count - 1)) : 0f;
            float left = (room - (step * (count - 1) + width)) * 0.5f;
            float bend = Ui.IsPhone ? 1.2f : 1.8f;

            for (int i = 0; i < cards.Count; i++)
            {
                CardView card = cards[i];
                bool used = i < count;
                card.style.display = used ? DisplayStyle.Flex : DisplayStyle.None;
                if (!used) continue;
                float offset = i - (count - 1) * 0.5f;
                card.Show(table.Hand[i]);
                card.style.left = left + i * step;
                card.style.top = Lift + offset * offset * bend * 0.8f;
                card.style.rotate = new Rotate(offset * bend);
                card.EnableInClassList("card--playable", yours && table.IsPlayable(table.Hand[i]));
            }
        }

        private void LayOutOpponents()
        {
            float width = opponents.resolvedStyle.width;
            float height = opponents.resolvedStyle.height;
            if (float.IsNaN(width) || width <= 0f || players.Count < 2) return;

            int count = players.Count - 1;
            for (int i = 0; i < count; i++)
            {
                PlayerPlate plate = plates[i + 1];
                float x = (i + 0.5f) / count * width;
                float y = 0f;
                if (!Ui.IsPhone && count > 1)
                {
                    // An arc: the players at the ends sit lower, round the table.
                    float along = i / (count - 1f);
                    float side = Mathf.Abs(along - 0.5f) * 2f;
                    float inset = count > 3 ? 0.09f : 0.2f;
                    x = Mathf.Lerp(inset, 1f - inset, along) * width;
                    y = side * side * height * (count > 3 ? 0.8f : 0.4f);
                }
                plate.style.left = x;
                plate.style.top = y;
            }
        }

        private void AddHandCard()
        {
            int index = cards.Count;
            var card = new CardView(HandCard) { focusable = true };
            card.AddToClassList("card--hand");
            card.RegisterCallback<ClickEvent>(_ => PlayCard(index));
            card.RegisterCallback<NavigationSubmitEvent>(_ => PlayCard(index));
            cards.Add(card);
            hand.Add(card);
        }

        private Vector2 CentreOf(VisualElement element) => flightLayer.WorldToLocal(element.worldBound.center);

        /// <summary>A player's portrait, name and number of cards.</summary>
        private sealed class PlayerPlate : VisualElement
        {
            private readonly AvatarView avatar = new AvatarView();
            private readonly Label playerName = new Label();
            private readonly Label count = new Label();

            public PlayerPlate(bool isOpponent)
            {
                pickingMode = PickingMode.Ignore;
                AddToClassList("plate");
                if (isOpponent) AddToClassList("plate--opponent");
                playerName.AddToClassList("plate__name");
                playerName.enableRichText = false;
                count.AddToClassList("plate__count");
                var words = new VisualElement { pickingMode = PickingMode.Ignore };
                words.AddToClassList("plate__words");
                var number = new VisualElement();
                number.AddToClassList("plate__cards");
                var icon = new VisualElement();
                icon.AddToClassList("icon");
                icon.AddToClassList("icon-cards-three-fill");
                icon.AddToClassList("plate__cards-icon");
                number.Add(icon);
                number.Add(count);
                words.Add(playerName);
                words.Add(number);
                Add(avatar);
                Add(words);
            }

            public void Show(DraftPlayer player)
            {
                avatar.Avatar = player.Avatar;
                avatar.Seat = player.Seat;
                playerName.text = player.IsYou ? "You" : player.Name;
            }

            public void ShowEmote(string emote) => avatar.ShowEmote(emote);

            public void SetCards(int cards)
            {
                count.text = cards.ToString();
                EnableInClassList("plate--last", cards == 1);
            }

            public void SetLive(bool speaking, float timer)
            {
                avatar.Speaking = speaking;
                avatar.Timer = timer;
                EnableInClassList("plate--turn", timer >= 0f);
            }
        }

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

            public void Start(Vector2 startAt, Vector2 endAt, float height, DraftCard? card, System.Action onLanded, float delay)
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
