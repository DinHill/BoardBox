using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>
    /// Your cards. Each one keeps its own element, so the hand closes up and opens by sliding. A card is played by
    /// tapping it or by dragging it onto the table. The rules live elsewhere: this only says which card you chose.
    /// </summary>
    /// <typeparam name="TCard">The rules' own card.</typeparam>
    /// <typeparam name="TView">The element that shows it.</typeparam>
    public sealed class HandView<TCard, TView> where TView : VisualElement, ICardView<TCard>, new()
    {
        private const float MoveSeconds = UiMotion.CardMs / 1000f;
        private const float ShakeSeconds = 0.32f;
        private const float DragStart = 12f;
        private const float HoverScale = 1.06f;
        private const float DragScale = 1.08f;

        // A playable card rises by this part of the room above the hand. Hovering uses the rest.
        private const float PlayableLift = 0.78f;
        private const float RaisedLift = 1.2f;

        private readonly VisualElement area;
        private readonly TableLayout layout;
        private readonly List<HandCard> hand = new List<HandCard>();
        private readonly List<HandCard> spare = new List<HandCard>();
        private readonly List<HandCard> before = new List<HandCard>();
        private HandCard dragged;
        private int dragPointer = -1;
        private Vector2 grabbedAt;
        private Vector2 grabOffset;
        private bool isDragging;
        private Vector2? source;
        private float sourceHeight;
        private float sourceDelay;
        private float sourceStep;

        /// <param name="prepared">How many cards to make now, before the game starts.</param>
        public HandView(VisualElement area, TableLayout layout, int prepared)
        {
            this.area = area;
            this.layout = layout;
            for (int i = 0; i < prepared; i++) spare.Add(Make());
        }

        /// <summary>Raised with the position in the hand of the card the player chose.</summary>
        public event Action<int> OnChosen;

        /// <summary>Raised with the card under the mouse or with the keyboard on it, or -1.</summary>
        public event Action<int> OnPointedAt;

        /// <summary>True when the last card was chosen with a finger, which cannot point at a card first.</summary>
        public bool WasTouched { get; private set; }

        /// <summary>True when the last card was dragged onto the table.</summary>
        public bool WasDragged { get; private set; }

        /// <summary>The next new cards come from here instead of simply appearing.</summary>
        /// <param name="centre">In the hand's own space.</param>
        /// <param name="delay">Seconds before the first one leaves.</param>
        /// <param name="step">Seconds between one card and the next.</param>
        public void ComeFrom(Vector2 centre, float height, float delay, float step)
        {
            source = centre;
            sourceHeight = height;
            sourceDelay = delay;
            sourceStep = step;
        }

        /// <summary>Shows a hand. Cards that were already in it slide, new ones come from the last <see cref="ComeFrom"/>.</summary>
        public void Show(IReadOnlyList<TCard> cards, Func<TCard, bool> canPlay)
        {
            before.Clear();
            before.AddRange(hand);
            hand.Clear();
            for (int i = 0; i < cards.Count; i++)
            {
                HandCard known = Take(cards[i]);
                hand.Add(known);
            }
            foreach (HandCard gone in before) PutAway(gone);
            before.Clear();

            bool isNewOrder = false;
            int arrived = 0;
            for (int i = 0; i < cards.Count; i++)
            {
                HandCard card = hand[i];
                if (card == null)
                {
                    card = hand[i] = Bring(cards[i], arrived++);
                    isNewOrder = true;
                }
                if (card.Index != i) isNewOrder = true;
                card.Index = i;
                bool plays = canPlay(cards[i]);
                card.IsPlayable = plays;
                card.View.IsPlayable = plays;
            }
            source = null;
            if (isNewOrder)
            {
                foreach (HandCard card in hand) card.View.BringToFront();
                if (isDragging) dragged.View.BringToFront();
            }
            Aim();
        }

        /// <summary>Puts every card in its place at once, after the window or the table changed.</summary>
        public void Place()
        {
            foreach (HandCard card in hand) card.View.SetHeight(layout.HandCard);
            foreach (HandCard card in spare) card.View.SetHeight(layout.HandCard);
            Aim();
            foreach (HandCard card in hand)
            {
                if (card.Wait <= 0f) card.Finish();
            }
        }

        public void Tick(float deltaTime)
        {
            foreach (HandCard card in hand)
            {
                if (card == dragged && isDragging) continue;
                card.Tick(deltaTime);
            }
        }

        /// <summary>Where a card is now, in the hand's own space.</summary>
        public CardSpot SpotOf(int index)
        {
            HandCard card = hand[index];
            return new CardSpot(card.Centre, card.View.Height * card.Scale, card.Lean);
        }

        /// <summary>Raises one card and lowers the others, or lowers all with -1.</summary>
        public void Raise(int index)
        {
            bool isNewOrder = false;
            for (int i = 0; i < hand.Count; i++)
            {
                isNewOrder |= hand[i].IsRaised != (i == index);
                hand[i].IsRaised = i == index;
            }
            if (isNewOrder)
            {
                // The raised card lies on the others, so all of it can be read.
                foreach (HandCard card in hand) card.View.BringToFront();
                if (index >= 0 && index < hand.Count) hand[index].View.BringToFront();
            }
            Aim();
        }

        /// <summary>The card cannot be played: it shakes its head.</summary>
        public void Refuse(int index)
        {
            if (index < hand.Count && !UiMotion.Reduced) hand[index].ShakeLeft = ShakeSeconds;
        }

        // ---- Keeping cards and elements together ----

        // The element that already shows this card, or null.
        private HandCard Take(TCard card)
        {
            int found = before.FindIndex(one => EqualityComparer<TCard>.Default.Equals(one.Face, card));
            if (found < 0) return null;
            HandCard known = before[found];
            before.RemoveAt(found);
            return known;
        }

        private HandCard Bring(TCard card, int nth)
        {
            if (spare.Count == 0) spare.Add(Make());
            HandCard made = spare[spare.Count - 1];
            spare.RemoveAt(spare.Count - 1);
            made.View.SetHeight(layout.HandCard);
            made.View.style.display = DisplayStyle.Flex;
            made.Reset();
            made.Face = card;
            if (source.HasValue && !UiMotion.Reduced)
            {
                made.View.ShowBack();
                made.IsTurning = true;
                made.StartAt(source.Value, 0f, sourceHeight / Mathf.Max(1f, layout.HandCard));
                made.Wait = sourceDelay + nth * sourceStep;
                made.View.style.visibility = made.Wait > 0f ? Visibility.Hidden : Visibility.Visible;
            }
            else
            {
                made.View.Show(card);
                made.IsPlaced = false;
            }
            return made;
        }

        private void PutAway(HandCard card)
        {
            if (card == dragged) LetGo();
            card.View.style.display = DisplayStyle.None;
            card.View.IsPlayable = false;
            spare.Add(card);
        }

        private HandCard Make()
        {
            var card = new HandCard(new TView { focusable = true });
            TView view = card.View;
            if (layout.HandCard > 0f) view.SetHeight(layout.HandCard);
            view.AddToClassList("card--hand");
            view.style.display = DisplayStyle.None;
            view.RegisterCallback<PointerDownEvent>(down => Grab(card, down));
            view.RegisterCallback<PointerMoveEvent>(move => Drag(card, move));
            view.RegisterCallback<PointerUpEvent>(up => Drop(card, up));
            view.RegisterCallback<PointerCaptureOutEvent>(lost => { if (dragged == card && lost.pointerId == dragPointer) LetGo(); });
            view.RegisterCallback<PointerCancelEvent>(cancel =>
            {
                if (dragged != card || cancel.pointerId != dragPointer) return;
                LetGo();
                if (view.HasPointerCapture(cancel.pointerId)) view.ReleasePointer(cancel.pointerId);
            });
            view.RegisterCallback<PointerEnterEvent>(enter => Hover(card, enter.pointerType == UnityEngine.UIElements.PointerType.mouse));
            view.RegisterCallback<PointerLeaveEvent>(_ => Hover(card, false));
            // A finger or a click also gives the card the focus. That is no pointing: it would never end.
            view.RegisterCallback<FocusInEvent>(_ => { if (dragged != card) OnPointedAt?.Invoke(card.Index); });
            view.RegisterCallback<FocusOutEvent>(_ => OnPointedAt?.Invoke(-1));
            view.RegisterCallback<NavigationSubmitEvent>(_ =>
            {
                WasTouched = WasDragged = false;
                OnChosen?.Invoke(card.Index);
            });
            area.Add(view);
            return card;
        }

        // ---- Tapping and dragging ----

        private void Hover(HandCard card, bool isOver)
        {
            if (card.IsHovered == isOver) return;
            card.IsHovered = isOver;
            Aim();
            OnPointedAt?.Invoke(isOver ? card.Index : -1);
        }

        private void Grab(HandCard card, PointerDownEvent down)
        {
            if (dragged != null || down.button != 0) return;
            dragged = card;
            dragPointer = down.pointerId;
            isDragging = false;
            grabbedAt = PointIn(down.position);
            grabOffset = card.Centre - grabbedAt;
            card.View.CapturePointer(down.pointerId);
            down.StopPropagation();
        }

        private void Drag(HandCard card, PointerMoveEvent move)
        {
            if (dragged != card || dragPointer != move.pointerId) return;
            Vector2 at = PointIn(move.position);
            bool touch = move.pointerType == UnityEngine.UIElements.PointerType.touch;
            float distance = (at - grabbedAt).magnitude;
            if (!isDragging)
            {
                if (distance < (touch ? DragStart * 1.4f : DragStart)) return;
                isDragging = true;
                card.View.BringToFront();
            }
            // Reveal the card above the thumb progressively. The drop still uses the finger.
            float lift = touch ? Mathf.Min(layout.HandCard * 0.22f, distance * 0.4f) : 0f;
            card.Hold(at + grabOffset - Vector2.up * lift, DragScale);
        }

        private void Drop(HandCard card, PointerUpEvent up)
        {
            if (dragged != card || dragPointer != up.pointerId) return;
            bool wasDragging = isDragging;
            // Up on the table plays the card. Back over the hand it only slides home.
            bool isOnTable = PointIn(up.position).y < layout.Lift - layout.HandCard * 0.1f;
            int index = card.Index;
            WasTouched = up.pointerType != UnityEngine.UIElements.PointerType.mouse;
            WasDragged = wasDragging;
            if (!wasDragging || isOnTable) OnChosen?.Invoke(index);
            LetGo();
            if (card.View.HasPointerCapture(up.pointerId)) card.View.ReleasePointer(up.pointerId);
        }

        private void LetGo()
        {
            bool wasDragging = isDragging;
            dragged = null;
            dragPointer = -1;
            isDragging = false;
            if (!wasDragging) return;
            foreach (HandCard card in hand) card?.View.BringToFront();
            Aim();
        }

        private Vector2 PointIn(Vector3 panelPoint) => area.WorldToLocal((Vector2)panelPoint);

        // ---- Places ----

        private void Aim()
        {
            if (layout.HandCard <= 0f) return;
            for (int i = 0; i < hand.Count; i++)
            {
                HandCard card = hand[i];
                if (card == null || (card == dragged && isDragging)) continue;
                Vector2 corner = layout.HandCardAt(i, hand.Count, out float lean);
                float lift = card.IsRaised ? layout.Lift * RaisedLift : card.IsPlayable ? layout.Lift * (card.IsHovered ? 1f : PlayableLift) : card.IsHovered ? layout.Lift * 0.3f : 0f;
                var centre = new Vector2(corner.x + card.View.Width * 0.5f, corner.y + card.View.Height * 0.5f - lift);
                card.GoTo(centre, lean, card.IsRaised || (card.IsHovered && card.IsPlayable) ? HoverScale : 1f);
            }
        }

        /// <summary>One card of the hand and the slide it is on.</summary>
        private sealed class HandCard
        {
            private Vector2 fromCentre;
            private Vector2 toCentre;
            private float fromLean;
            private float toLean;
            private float fromScale = 1f;
            private float toScale = 1f;
            private float time;

            public HandCard(TView view) => View = view;

            public TView View { get; }
            public TCard Face { get; set; }
            public int Index { get; set; }
            public bool IsPlayable { get; set; }
            public bool IsHovered { get; set; }

            /// <summary>Chosen, and waiting for a second tap.</summary>
            public bool IsRaised { get; set; }

            /// <summary>False until the card has a place: then it appears there without a slide.</summary>
            public bool IsPlaced { get; set; }

            /// <summary>True while it comes from the deck and still has to show its face.</summary>
            public bool IsTurning { get; set; }
            public float Wait { get; set; }
            public float ShakeLeft { get; set; }
            public Vector2 Centre { get; private set; }
            public float Lean { get; private set; }
            public float Scale { get; private set; } = 1f;

            public void Reset()
            {
                Index = -1;
                Wait = 0f;
                ShakeLeft = 0f;
                time = MoveSeconds;
                IsHovered = IsRaised = IsTurning = false;
                IsPlaced = true;
                Scale = 1f;
                View.style.visibility = Visibility.Visible;
            }

            public void StartAt(Vector2 centre, float lean, float scale)
            {
                Centre = fromCentre = toCentre = centre;
                Lean = fromLean = toLean = lean;
                Scale = fromScale = toScale = scale;
            }

            public void GoTo(Vector2 centre, float lean, float scale)
            {
                if (IsPlaced && centre == toCentre && Mathf.Approximately(lean, toLean) && Mathf.Approximately(scale, toScale)) return;
                fromCentre = Centre;
                fromLean = Lean;
                fromScale = Scale;
                toCentre = centre;
                toLean = lean;
                toScale = scale;
                time = 0f;
                if (IsPlaced && !UiMotion.Reduced) return;
                IsPlaced = true;
                Finish();
            }

            /// <summary>Follows the finger.</summary>
            public void Hold(Vector2 centre, float scale)
            {
                Centre = toCentre = fromCentre = centre;
                Lean = toLean = fromLean = 0f;
                Scale = toScale = fromScale = scale;
                time = MoveSeconds;
                Apply(1f);
            }

            public void Finish()
            {
                time = MoveSeconds;
                Wait = 0f;
                Centre = toCentre;
                Lean = toLean;
                Scale = toScale;
                TurnUp();
                View.style.visibility = Visibility.Visible;
                Apply(1f);
            }

            public void Tick(float deltaTime)
            {
                if (UiMotion.Reduced && (Wait > 0f || time < MoveSeconds || ShakeLeft > 0f))
                {
                    ShakeLeft = 0f;
                    Finish();
                    return;
                }
                if (Wait > 0f)
                {
                    Wait -= deltaTime;
                    if (Wait > 0f) return;
                    // Carry only the part of this frame after the scheduled deal time.
                    deltaTime = -Wait;
                    Wait = 0f;
                    View.style.visibility = Visibility.Visible;
                    time = 0f;
                }
                bool isShaking = ShakeLeft > 0f;
                if (time >= MoveSeconds && !isShaking) return;
                ShakeLeft = Mathf.Max(0f, ShakeLeft - deltaTime);
                time = Mathf.Min(MoveSeconds, time + deltaTime);
                float amount = time / MoveSeconds;
                float eased = 1f - (1f - amount) * (1f - amount) * (1f - amount);
                Centre = Vector2.Lerp(fromCentre, toCentre, eased);
                Lean = Mathf.Lerp(fromLean, toLean, eased);
                Scale = Mathf.Lerp(fromScale, toScale, eased);
                float width = 1f;
                if (IsTurning)
                {
                    width = Mathf.Max(0.04f, Mathf.Abs(Mathf.Cos(amount * Mathf.PI)));
                    if (amount >= 0.5f) TurnUp(amount < 1f);
                }
                Apply(width);
            }

            private void TurnUp(bool isStillTurning = false)
            {
                View.Show(Face);
                IsTurning = isStillTurning;
            }

            private void Apply(float width)
            {
                float shake = ShakeLeft > 0f ? Mathf.Sin(ShakeLeft / ShakeSeconds * Mathf.PI * 6f) * 9f * (ShakeLeft / ShakeSeconds) : 0f;
                View.style.translate = new Translate(Centre.x - View.Width * 0.5f + shake, Centre.y - View.Height * 0.5f);
                View.style.rotate = new Rotate(Lean);
                View.style.scale = new Scale(new Vector2(Scale * width, Scale));
            }
        }
    }
}
