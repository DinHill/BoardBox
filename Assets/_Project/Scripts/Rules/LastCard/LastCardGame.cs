using System;
using System.Collections.Generic;

namespace BaseGame.Rules.LastCard
{
    /// <summary>
    /// The rules of Last Card (design doc: Last Card). It knows nothing about time, bots or the screen:
    /// it says which moves are legal, applies one, and lists what happened in <see cref="Events"/>.
    /// The same seed and moves always give the same game.
    /// </summary>
    public sealed class LastCardGame
    {
        private const int None = LastCardState.None;
        private const int ColourCount = 4;

        private readonly List<LastCardEvent> events = new List<LastCardEvent>();
        private readonly List<LastCardMove> history = new List<LastCardMove>();

        public LastCardGame(LastCardConfig config, int players, ulong seed)
        {
            if (players < 2) throw new ArgumentOutOfRangeException(nameof(players));
            Config = config ?? throw new ArgumentNullException(nameof(config));
            State = new LastCardState(players, new Pcg32(seed));
            State.Dealer = State.Random.Next(players);
            DealRound();
        }

        public LastCardConfig Config { get; }
        public LastCardState State { get; }

        /// <summary>What the last move did, in order. Cleared by the next move.</summary>
        public IReadOnlyList<LastCardEvent> Events => events;

        /// <summary>Every move so far.</summary>
        public IReadOnlyList<LastCardMove> History => history;

        public int Players => State.Hands.Length;
        public PlayingCard Top => State.Discard[State.Discard.Count - 1];
        public bool IsRoundOver => State.Step is LastCardStep.RoundOver or LastCardStep.GameOver;
        public bool IsGameOver => State.Step == LastCardStep.GameOver;

        // ---- Asking ----

        /// <summary>The seat <paramref name="steps"/> places on, in the direction of play.</summary>
        public int SeatAfter(int seat, int steps = 1) => ((seat + steps * State.Direction) % Players + Players) % Players;

        /// <summary>True when the card may go on the pile now, whoever's turn it is.</summary>
        public bool Fits(PlayingCard card)
        {
            if (State.Pending > 0) return CanStack(card);
            return card.IsWild || card.Colour == State.Colour || card.SameValue(Top);
        }

        /// <summary>True when a Wild Draw Four from this hand would break the colour limit.</summary>
        public bool WouldBluff(int seat) => Config.HasChallenge && State.Hands[seat].Exists(card => card.Colour == State.Colour);

        public bool IsLegal(LastCardMove move)
        {
            LastCardState s = State;
            if (move.Action == LastCardAction.NextRound) return s.Step == LastCardStep.RoundOver;
            if (IsRoundOver || move.Seat < 0 || move.Seat >= Players) return false;

            List<PlayingCard> hand = s.Hands[move.Seat];
            switch (move.Action)
            {
                case LastCardAction.CallLastCard:
                    return s.Exposed == move.Seat || (s.Called != move.Seat && s.Turn == move.Seat && CouldLeaveOne(hand.Count));
                case LastCardAction.Catch:
                    return s.Exposed != None && s.Exposed == move.Target && move.Target != move.Seat;
                case LastCardAction.JumpIn:
                    return Config.JumpIn && s.Step == LastCardStep.Turn && s.Turn != move.Seat && !move.Card.IsWild && move.Card.Equals(Top) && hand.Contains(move.Card);
            }

            if (move.Seat != s.Turn) return false;
            switch (s.Step)
            {
                case LastCardStep.Turn:
                    return move.Action switch
                    {
                        LastCardAction.Play => Fits(move.Card) && hand.Contains(move.Card),
                        LastCardAction.PlayTwo => Config.DoublePlay && !move.Card.IsWild && Fits(move.Card) && CountOf(hand, move.Card) >= 2,
                        LastCardAction.Draw => true,
                        LastCardAction.DrawAndKeep => s.Pending == 0,
                        _ => false
                    };
                case LastCardStep.DrawnCard:
                    return move.Action == LastCardAction.Keep || (move.Action == LastCardAction.Play && move.Card.Equals(s.Drawn));
                case LastCardStep.PickColour:
                    return move.Action == LastCardAction.PickColour && move.Colour != CardColour.Wild;
                case LastCardStep.PickSwap:
                    return move.Action == LastCardAction.PickSwap && move.Target >= 0 && move.Target < Players && move.Target != move.Seat;
                default:
                    return move.Action is LastCardAction.Draw or LastCardAction.Challenge;
            }
        }

        /// <summary>Fills <paramref name="into"/> with every move this player may make now. Moves with equal cards are listed once.</summary>
        public void LegalMoves(int seat, List<LastCardMove> into)
        {
            into.Clear();
            void Try(LastCardMove move)
            {
                if (IsLegal(move)) into.Add(move);
            }

            var seen = new HashSet<PlayingCard>();
            foreach (PlayingCard card in State.Hands[seat])
            {
                if (!seen.Add(card)) continue;
                Try(new LastCardMove(seat, LastCardAction.Play, card));
                Try(new LastCardMove(seat, LastCardAction.PlayTwo, card));
                Try(new LastCardMove(seat, LastCardAction.JumpIn, card));
            }
            Try(new LastCardMove(seat, LastCardAction.Draw));
            Try(new LastCardMove(seat, LastCardAction.Keep));
            Try(new LastCardMove(seat, LastCardAction.Challenge));
            Try(new LastCardMove(seat, LastCardAction.CallLastCard));
            for (int colour = 0; colour < ColourCount; colour++) Try(new LastCardMove(seat, LastCardAction.PickColour, colour: (CardColour)colour));
            for (int target = 0; target < Players; target++)
            {
                Try(new LastCardMove(seat, LastCardAction.PickSwap, target: target));
                Try(new LastCardMove(seat, LastCardAction.Catch, target: target));
            }
        }

        /// <summary>The points of the cards in a hand.</summary>
        public int PointsIn(int seat)
        {
            int points = 0;
            foreach (PlayingCard card in State.Hands[seat]) points += PointsOf(card);
            return points;
        }

        /// <summary>A player's place after a round or a race: 1 is first, and equal results share a place.</summary>
        public int PlaceOf(int seat)
        {
            int mine = Rank(seat);
            int place = 1;
            for (int other = 0; other < Players; other++)
            {
                if (Rank(other) < mine) place++;
            }
            return place;
        }

        // ---- Playing ----

        /// <summary>Makes a move. False, and nothing changes, when it is not legal.</summary>
        public bool Apply(LastCardMove move)
        {
            if (!IsLegal(move)) return false;
            events.Clear();
            history.Add(move);
            LastCardState s = State;
            switch (move.Action)
            {
                case LastCardAction.Play:
                    Play(move.Seat, move.Card, 1);
                    break;
                case LastCardAction.PlayTwo:
                    Play(move.Seat, move.Card, 2);
                    break;
                case LastCardAction.JumpIn:
                    s.Turn = move.Seat;
                    s.Called = None;
                    Play(move.Seat, move.Card, 1);
                    break;
                case LastCardAction.Draw when s.Step == LastCardStep.Challenge:
                    TakePenalty(Config.WildDrawFour);
                    break;
                case LastCardAction.Draw when s.Pending > 0:
                    int total = s.Pending;
                    s.Pending = 0;
                    TakePenalty(total);
                    break;
                case LastCardAction.Draw:
                    DrawByChoice(false);
                    break;
                case LastCardAction.DrawAndKeep:
                    DrawByChoice(true);
                    break;
                case LastCardAction.Keep:
                    Remember(move.Seat, null);
                    BeginTurn(SeatAfter(move.Seat));
                    break;
                case LastCardAction.PickColour:
                    s.Colour = move.Colour;
                    Tell(LastCardEventKind.ColourPicked, move.Seat, card: new PlayingCard(move.Colour, CardKind.Wild));
                    FinishPlay(move.Seat);
                    break;
                case LastCardAction.PickSwap:
                    SwapHands(move.Seat, move.Target);
                    FinishPlay(move.Seat);
                    break;
                case LastCardAction.Challenge:
                    Challenge(move.Seat);
                    break;
                case LastCardAction.CallLastCard:
                    if (s.Exposed == move.Seat) s.Exposed = None;
                    else s.Called = move.Seat;
                    Tell(LastCardEventKind.Called, move.Seat);
                    break;
                case LastCardAction.Catch:
                    s.Exposed = None;
                    Tell(LastCardEventKind.Caught, move.Target, move.Seat, Config.MissedCall);
                    DrawCards(move.Target, Config.MissedCall);
                    break;
                case LastCardAction.NextRound:
                    s.Dealer = (s.Dealer + 1) % Players;
                    DealRound();
                    break;
            }
            return true;
        }

        private void Play(int seat, PlayingCard card, int copies)
        {
            LastCardState s = State;
            List<PlayingCard> hand = s.Hands[seat];
            s.Exposed = None;
            s.PassesInARow = 0;
            s.Copies = copies;
            for (int i = 0; i < copies; i++)
            {
                hand.Remove(card);
                s.Discard.Add(card);
            }
            CardColour before = s.ColourBefore = s.Colour;
            if (!card.IsWild) s.Colour = card.Colour;
            Remember(seat, card.IsWild ? (CardColour?)null : card.Colour);
            Tell(LastCardEventKind.Played, seat, count: copies, card: card);

            if (hand.Count == 0)
            {
                WinRound(seat, card, copies);
                return;
            }
            if (card.IsWild)
            {
                s.Accused = seat;
                s.IsBluff = hand.Exists(other => other.Colour == before);
                s.Step = LastCardStep.PickColour;
                return;
            }
            if (Config.SevenZero && card.Kind == CardKind.Number)
            {
                if (card.Number == 7 && Players > 2)
                {
                    s.Step = LastCardStep.PickSwap;
                    return;
                }
                if (card.Number == 7) SwapHands(seat, SeatAfter(seat));
                if (card.Number == 0) PassHands(seat);
            }
            FinishPlay(seat);
        }

        // The card's effect, once any colour or swap has been chosen.
        private void FinishPlay(int seat)
        {
            LastCardState s = State;
            if (s.Hands[seat].Count == 1 && s.Called != seat) s.Exposed = seat;
            switch (Top.Kind)
            {
                case CardKind.Skip:
                    // Two players: two Skips still give one extra turn.
                    int skips = Players == 2 ? 1 : s.Copies;
                    for (int i = 1; i <= skips; i++) Tell(LastCardEventKind.Skipped, SeatAfter(seat, i));
                    BeginTurn(SeatAfter(seat, skips + 1));
                    break;
                case CardKind.Reverse:
                    if (s.Copies == 1)
                    {
                        s.Direction = -s.Direction;
                        Tell(LastCardEventKind.Reversed, seat);
                    }
                    BeginTurn(Players == 2 ? seat : SeatAfter(seat));
                    break;
                case CardKind.DrawTwo:
                    Penalise(seat, Config.DrawTwo * s.Copies);
                    break;
                case CardKind.WildDrawFour when Config.HasChallenge:
                    s.Turn = SeatAfter(seat);
                    s.Step = LastCardStep.Challenge;
                    break;
                case CardKind.WildDrawFour:
                    Penalise(seat, Config.WildDrawFour);
                    break;
                default:
                    BeginTurn(SeatAfter(seat));
                    break;
            }
        }

        private void Penalise(int seat, int cards)
        {
            int next = SeatAfter(seat);
            if (Config.Stacking)
            {
                State.Pending += cards;
                BeginTurn(next);
                return;
            }
            State.Turn = next;
            TakePenalty(cards);
        }

        private void TakePenalty(int cards)
        {
            int seat = State.Turn;
            DrawCards(seat, cards);
            Remember(seat, null);
            BeginTurn(SeatAfter(seat));
        }

        private void DrawByChoice(bool keep)
        {
            LastCardState s = State;
            int seat = s.Turn;
            s.Exposed = None;
            if (s.Deck.Count == 0 && s.Discard.Count <= 1)
            {
                Remember(seat, null);
                Tell(LastCardEventKind.Passed, seat);
                if (++s.PassesInARow >= Players) StopRound();
                else BeginTurn(SeatAfter(seat));
                return;
            }

            s.PassesInARow = 0;
            int drawn = 0;
            bool fits = false;
            while (TryTakeCard(out PlayingCard card))
            {
                s.Hands[seat].Add(card);
                s.Drawn = card;
                drawn++;
                fits = Fits(card);
                if (fits || keep || !Config.DrawUntilPlay) break;
            }
            Tell(LastCardEventKind.Drew, seat, count: drawn);
            if (fits && !keep)
            {
                s.Step = LastCardStep.DrawnCard;
                return;
            }
            Remember(seat, null);
            BeginTurn(SeatAfter(seat));
        }

        private void Challenge(int seat)
        {
            LastCardState s = State;
            if (s.IsBluff)
            {
                Tell(LastCardEventKind.ChallengeWon, seat, s.Accused, Config.WildDrawFour);
                DrawCards(s.Accused, Config.WildDrawFour);
                BeginTurn(seat);
                return;
            }
            int cards = Config.WildDrawFour + Config.LostChallengeExtra;
            Tell(LastCardEventKind.ChallengeLost, seat, s.Accused, cards);
            TakePenalty(cards);
        }

        // ---- Hands and cards ----

        private void SwapHands(int seat, int other)
        {
            List<PlayingCard>[] hands = State.Hands;
            (hands[seat], hands[other]) = (hands[other], hands[seat]);
            Tell(LastCardEventKind.HandsSwapped, seat, other);
        }

        private void PassHands(int seat)
        {
            List<PlayingCard>[] hands = State.Hands;
            var before = (List<PlayingCard>[])hands.Clone();
            for (int from = 0; from < Players; from++) hands[SeatAfter(from)] = before[from];
            Tell(LastCardEventKind.HandsPassed, seat);
        }

        private void DrawCards(int seat, int cards)
        {
            int drawn = 0;
            while (drawn < cards && TryTakeCard(out PlayingCard card))
            {
                State.Hands[seat].Add(card);
                drawn++;
            }
            if (drawn > 0) Tell(LastCardEventKind.Drew, seat, count: drawn);
            if (State.Exposed != None && State.Hands[State.Exposed].Count != 1) State.Exposed = None;
        }

        // Reshuffles the pile, except its top card, only when a card is needed and the deck is empty.
        private bool TryTakeCard(out PlayingCard card)
        {
            LastCardState s = State;
            card = default;
            if (s.Deck.Count == 0)
            {
                int under = s.Discard.Count - 1;
                if (under < 1) return false;
                s.Deck.AddRange(s.Discard.GetRange(0, under));
                s.Discard.RemoveRange(0, under);
                s.Random.Shuffle(s.Deck);
                Tell(LastCardEventKind.Reshuffled, None);
            }
            card = s.Deck[s.Deck.Count - 1];
            s.Deck.RemoveAt(s.Deck.Count - 1);
            return true;
        }

        // ---- Turns and rounds ----

        private void BeginTurn(int seat)
        {
            LastCardState s = State;
            s.Turn = seat;
            s.Step = LastCardStep.Turn;
            s.Called = None;
            if (++s.TurnsPlayed > Config.MaxTurns) StopRound();
        }

        private void DealRound()
        {
            LastCardState s = State;
            s.Deck.Clear();
            s.Discard.Clear();
            foreach (DeckLine line in Config.Deck)
            {
                bool isWild = line.Kind is CardKind.Wild or CardKind.WildDrawFour;
                for (int colour = 0; colour < (isWild ? 1 : ColourCount); colour++)
                {
                    for (int i = 0; i < line.Copies; i++) s.Deck.Add(new PlayingCard(isWild ? CardColour.Wild : (CardColour)colour, line.Kind, line.Number));
                }
            }
            s.Random.Shuffle(s.Deck);

            s.Direction = 1;
            s.Pending = 0;
            s.PassesInARow = 0;
            s.TurnsPlayed = 0;
            s.Exposed = s.Accused = s.Winner = None;
            s.Round++;
            foreach (List<PlayingCard> hand in s.Hands) hand.Clear();
            for (int seat = 0; seat < Players; seat++) Remember(seat, null, true);
            for (int i = 0; i < Config.HandSize * Players; i++)
            {
                TryTakeCard(out PlayingCard card);
                s.Hands[(s.Dealer + 1 + i) % Players].Add(card);
            }

            // The pile starts with a number: anything else goes back and the deck is shuffled again.
            while (s.Deck[s.Deck.Count - 1].Kind != CardKind.Number) s.Random.Shuffle(s.Deck);
            TryTakeCard(out PlayingCard first);
            s.Discard.Add(first);
            s.Colour = first.Colour;
            Tell(LastCardEventKind.RoundStarted, s.Dealer);
            BeginTurn((s.Dealer + 1) % Players);
        }

        private void WinRound(int seat, PlayingCard card, int copies)
        {
            int cards = State.Pending;
            if (card.Kind == CardKind.DrawTwo) cards += Config.DrawTwo * copies;
            if (card.Kind == CardKind.WildDrawFour) cards += Config.WildDrawFour;
            State.Pending = 0;
            if (cards > 0) DrawCards(SeatAfter(seat), cards);
            EndRound(seat);
        }

        // Too many turns, or nobody can move: the fewest points wins, and a tie has no winner.
        private void StopRound()
        {
            int best = None;
            bool isTie = false;
            for (int seat = 0; seat < Players; seat++)
            {
                if (best != None && PointsIn(seat) == PointsIn(best)) isTie = true;
                if (best != None && PointsIn(seat) >= PointsIn(best)) continue;
                best = seat;
                isTie = false;
            }
            EndRound(isTie ? None : best);
        }

        private void EndRound(int winner)
        {
            LastCardState s = State;
            s.Winner = winner;
            s.Exposed = s.Called = None;
            s.Pending = 0;
            int gained = 0;
            for (int seat = 0; seat < Players; seat++)
            {
                if (seat != winner) gained += PointsIn(seat);
            }
            if (winner == None) Tell(LastCardEventKind.RoundTied, None);
            else
            {
                if (Config.IsRace) s.Scores[winner] += gained;
                Tell(LastCardEventKind.RoundWon, winner, count: gained);
            }
            bool isDone = !Config.IsRace || (winner != None && s.Scores[winner] >= Config.RaceTarget);
            s.Step = isDone ? LastCardStep.GameOver : LastCardStep.RoundOver;
        }

        // ---- Details ----

        // Lower is better. The winner comes before someone who is left with only zeros.
        private int Rank(int seat) => Config.IsRace ? -State.Scores[seat] : seat == State.Winner ? -1 : PointsIn(seat);

        private bool CanStack(PlayingCard card)
        {
            if (Top.Kind == CardKind.DrawTwo) return card.Kind == CardKind.DrawTwo || (Config.Mix && card.Kind == CardKind.WildDrawFour);
            return card.Kind == CardKind.WildDrawFour || (Config.Mix && card.Kind == CardKind.DrawTwo && card.Colour == State.Colour);
        }

        private bool CouldLeaveOne(int cards) =>
            (State.Step == LastCardStep.Turn || State.Step == LastCardStep.DrawnCard)
            && (cards == 2 || (Config.DoublePlay && cards == 3));

        private int PointsOf(PlayingCard card)
        {
            foreach (DeckLine line in Config.Deck)
            {
                if (line.Kind == card.Kind && line.Number == card.Number) return line.Points;
            }
            return 0;
        }

        private static int CountOf(List<PlayingCard> hand, PlayingCard card)
        {
            int count = 0;
            foreach (PlayingCard other in hand)
            {
                if (other.Equals(card)) count++;
            }
            return count;
        }

        private void Remember(int seat, CardColour? colour, bool isNewRound = false)
        {
            State.RecentColours[seat, 1] = isNewRound ? null : State.RecentColours[seat, 0];
            State.RecentColours[seat, 0] = colour;
        }

        private void Tell(LastCardEventKind kind, int seat, int target = None, int count = 0, PlayingCard card = default) =>
            events.Add(new LastCardEvent(kind, seat, target, count, card));
    }
}
