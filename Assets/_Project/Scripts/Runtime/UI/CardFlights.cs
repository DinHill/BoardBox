using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>Where a flying card starts or ends.</summary>
    public readonly struct CardSpot
    {
        /// <param name="centre">In the flight layer's space.</param>
        /// <param name="lean">In degrees.</param>
        public CardSpot(Vector2 centre, float height, float lean = 0f)
        {
            Centre = centre;
            Height = height;
            Lean = lean;
        }

        public Vector2 Centre { get; }
        public float Height { get; }
        public float Lean { get; }
    }

    /// <summary>
    /// Cards on their way across the table. The cards are made once and reused. Flights that have to wait, for a
    /// deal of many cards, stand in a queue, so any number can be asked for at once.
    /// </summary>
    /// <typeparam name="TCard">The rules' own card.</typeparam>
    /// <typeparam name="TView">The element that shows it.</typeparam>
    public sealed class CardFlights<TCard, TView> where TCard : struct where TView : VisualElement, ICardView<TCard>, new()
    {
        private const int CardCount = 14;
        private const float Seconds = UiMotion.CardMs / 1000f;
        private const float Bow = 0.1f;

        private readonly List<TView> free = new List<TView>();
        private readonly List<Flight> flights = new List<Flight>();

        public CardFlights(VisualElement layer)
        {
            for (int i = 0; i < CardCount; i++)
            {
                var card = new TView { pickingMode = PickingMode.Ignore };
                card.AddToClassList("card--flying");
                card.style.display = DisplayStyle.None;
                layer.Add(card);
                free.Add(card);
            }
        }

        /// <summary>True while a card is in the air or waiting to leave.</summary>
        public bool IsBusy => flights.Count > 0;

        /// <summary>Sends one card.</summary>
        /// <param name="card">Null for a card that shows its back all the way.</param>
        /// <param name="turnsOver">True to leave face down and land face up.</param>
        /// <param name="landed">Always called, unless <see cref="Stop"/> comes first.</param>
        public void Fly(CardSpot from, CardSpot to, TCard? card, bool turnsOver, float delay, Action landed)
        {
            if (UiMotion.Reduced)
            {
                landed?.Invoke();
                return;
            }
            flights.Add(new Flight { From = from, To = to, Card = card, TurnsOver = turnsOver, Time = -delay, Landed = landed });
        }

        public void Tick(float deltaTime)
        {
            for (int i = 0; i < flights.Count; i++)
            {
                Flight flight = flights[i];
                if (UiMotion.Reduced)
                {
                    if (flight.View != null) Return(flight);
                    flights.RemoveAt(i--);
                    flight.Landed?.Invoke();
                    continue;
                }
                flight.Time += deltaTime;
                if (flight.Time < 0f) continue;
                if (flight.View == null)
                {
                    if (free.Count == 0)
                    {
                        flight.Time = 0f;
                        continue;
                    }
                    Leave(flight);
                }
                float amount = Mathf.Clamp01(flight.Time / Seconds);
                Show(flight, amount);
                if (amount < 1f) continue;
                Return(flight);
                flights.RemoveAt(i--);
                flight.Landed?.Invoke();
            }
        }

        /// <summary>Takes every card out of the air.</summary>
        public void Stop()
        {
            foreach (Flight flight in flights)
            {
                if (flight.View != null) Return(flight);
            }
            flights.Clear();
        }

        private void Leave(Flight flight)
        {
            flight.View = free[free.Count - 1];
            free.RemoveAt(free.Count - 1);
            flight.View.SetHeight(Mathf.Max(flight.From.Height, flight.To.Height));
            if (flight.Card.HasValue && !flight.TurnsOver) flight.View.Show(flight.Card.Value);
            else flight.View.ShowBack();
            flight.View.style.display = DisplayStyle.Flex;
        }

        private void Return(Flight flight)
        {
            flight.View.style.display = DisplayStyle.None;
            free.Add(flight.View);
            flight.View = null;
        }

        private static void Show(Flight flight, float amount)
        {
            TView view = flight.View;
            float eased = amount * amount * (3f - 2f * amount);
            Vector2 way = flight.To.Centre - flight.From.Centre;
            float lift = 4f * eased * (1f - eased);
            float rise = Mathf.Min(way.magnitude * Bow, view.Height * 0.6f);
            Vector2 at = flight.From.Centre + way * eased - new Vector2(0f, lift * rise);
            float scale = Mathf.Lerp(flight.From.Height, flight.To.Height, eased) * (1f + 0.08f * lift) / view.Height;
            float width = scale;
            if (flight.TurnsOver)
            {
                if (amount >= 0.5f && !view.IsFaceUp) view.Show(flight.Card.Value);
                width *= Mathf.Max(0.04f, Mathf.Abs(Mathf.Cos(amount * Mathf.PI)));
            }
            view.style.translate = new Translate(at.x - view.Width * 0.5f, at.y - view.Height * 0.5f);
            view.style.scale = new Scale(new Vector2(width, scale));
            view.style.rotate = new Rotate(Mathf.LerpAngle(flight.From.Lean, flight.To.Lean, eased) + 6f * lift * Mathf.Clamp(way.x / view.Height, -1f, 1f));
        }

        private sealed class Flight
        {
            public CardSpot From;
            public CardSpot To;
            public TCard? Card;
            public bool TurnsOver;
            public float Time;
            public Action Landed;
            public TView View;
        }
    }
}
