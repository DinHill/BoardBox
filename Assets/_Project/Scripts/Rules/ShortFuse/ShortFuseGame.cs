using System.Collections.Generic;

namespace BaseGame.Rules.ShortFuse
{
    /// <summary>
    /// The rules of Short Fuse (design doc: Next games): play what you like, then draw one card. A Firecracker without a
    /// Water Bucket puts you out, and the last player left wins.
    /// </summary>
    public sealed class ShortFuseGame
    {
        public const int MinPlayers = 2;
        public const int MaxPlayers = 6;

        private readonly List<ShortFuseEvent> events = new List<ShortFuseEvent>();
        private readonly List<ShortFuseMove> history = new List<ShortFuseMove>();

        public ShortFuseGame(ShortFuseConfig config, int players, ulong seed)
        {
            Config = config;
            Players = players;
            ShortFuseState s = State = new ShortFuseState { Random = new Pcg32(seed), Hands = new List<FuseCard>[players], Known = new List<FuseCard>[players], Votes = new int[players] };
            int[] counts = players >= config.BigTable ? config.BigCounts : config.Counts;
            for (int kind = 0; kind < counts.Length; kind++) Add(s.Deck, (FuseCard)kind, counts[kind]);
            s.Random.Shuffle(s.Deck);
            for (int seat = 0; seat < players; seat++)
            {
                s.Hands[seat] = new List<FuseCard> { FuseCard.WaterBucket };
                s.Known[seat] = new List<FuseCard>();
                s.Votes[seat] = ShortFuseState.None;
                for (int i = 0; i < config.HandSize; i++) s.Hands[seat].Add(TakeTop());
                s.Hands[seat].Sort();
            }
            Add(s.Deck, FuseCard.Firecracker, players - 1);
            Add(s.Deck, FuseCard.WaterBucket, config.SpareBuckets[players - MinPlayers]);
            s.Random.Shuffle(s.Deck);
            s.Turn = s.Random.Next(players);
        }

        public ShortFuseConfig Config { get; }
        public ShortFuseState State { get; }
        public int Players { get; }
        public bool IsOver => State.Step == ShortFuseStep.GameOver;

        /// <summary>What the last move did.</summary>
        public IReadOnlyList<ShortFuseEvent> Events => events;
        public IReadOnlyList<ShortFuseMove> History => history;

        /// <summary>The seat that has to decide now. In the No Way window that is anyone, so it stays the player of the card.</summary>
        public int Decider => State.Step == ShortFuseStep.Give ? State.PendingTarget : State.Turn;

        /// <summary>Firecrackers still in the deck: one fewer than the players left. Everyone may know this.</summary>
        public int Firecrackers => Living - 1 - (State.Step == ShortFuseStep.Hide ? 1 : 0);
        public int Living => Players - State.Out.Count;

        public bool IsOut(int seat) => State.Out.Contains(seat);

        /// <summary>True for the five snacks, which only work as two of the same.</summary>
        public static bool IsSnack(FuseCard card) => card >= FuseCard.Cookie;

        /// <summary>True when the card is played at one other player.</summary>
        public static bool NeedsTarget(FuseCard card) => card == FuseCard.Gimme || IsSnack(card);

        /// <summary>The player who has the turn after this one.</summary>
        public int NextSeat(int seat)
        {
            do seat = (seat + 1) % Players; while (IsOut(seat));
            return seat;
        }

        /// <summary>1 for the winner, then the later you went out the better.</summary>
        public int PlaceOf(int seat)
        {
            int order = State.Out.IndexOf(seat);
            return order < 0 ? 1 : Players - order;
        }

        /// <summary>True when the cards in this hand allow playing this card, whoever it is meant for.</summary>
        public bool CanPlay(int seat, FuseCard card)
        {
            if (State.Step != ShortFuseStep.Turn || seat != State.Turn || card is FuseCard.Firecracker or FuseCard.WaterBucket or FuseCard.NoWay) return false;
            if (State.Hands[seat].FindAll(held => held == card).Count < (IsSnack(card) ? 2 : 1)) return false;
            if (!NeedsTarget(card)) return true;
            for (int other = 0; other < Players; other++)
            {
                if (CanTarget(seat, other)) return true;
            }
            return false;
        }

        /// <summary>True when a card can be taken from this player.</summary>
        public bool CanTarget(int seat, int target) => target >= 0 && target < Players && target != seat && !IsOut(target) && State.Hands[target].Count > 0;

        public bool IsLegal(ShortFuseMove move)
        {
            ShortFuseState s = State;
            int seat = move.Seat;
            if (IsOver || (seat < 0 && move.Action != ShortFuseAction.CloseWindow)) return false;
            switch (move.Action)
            {
                case ShortFuseAction.Play: return CanPlay(seat, move.Card) && (!NeedsTarget(move.Card) || CanTarget(seat, move.Target));
                case ShortFuseAction.Draw: return s.Step == ShortFuseStep.Turn && seat == s.Turn;
                case ShortFuseAction.NoWay:
                    // You cannot stop your own card, only a No Way on it.
                    return s.Step == ShortFuseStep.Window && !IsOut(seat) && seat != (s.LastNoWay >= 0 ? s.LastNoWay : s.Turn) && s.Hands[seat].Contains(FuseCard.NoWay);
                case ShortFuseAction.CloseWindow: return s.Step == ShortFuseStep.Window;
                case ShortFuseAction.Give: return s.Step == ShortFuseStep.Give && seat == s.PendingTarget && s.Hands[seat].Contains(move.Card);
                case ShortFuseAction.Hide: return s.Step == ShortFuseStep.Hide && seat == s.Turn && move.Target >= 0 && move.Target <= s.Deck.Count;
                default: return Config.HasGhosts && IsOut(seat) && s.Votes[seat] < 0 && move.Target >= 0 && move.Target < Players && !IsOut(move.Target);
            }
        }

        /// <summary>Makes a move. False when the rules do not allow it.</summary>
        public bool Apply(ShortFuseMove move)
        {
            if (!IsLegal(move)) return false;
            ShortFuseState s = State;
            events.Clear();
            history.Add(move);
            // A vote is on the side: it never touches the timer of the player whose turn it is.
            if (move.Action == ShortFuseAction.Vote)
            {
                s.Votes[move.Seat] = move.Target;
                return true;
            }
            s.DecisionNumber++;
            switch (move.Action)
            {
                case ShortFuseAction.Play: Play(move); break;
                case ShortFuseAction.Draw: Draw(move.Seat); break;
                case ShortFuseAction.NoWay:
                    Drop(move.Seat, FuseCard.NoWay);
                    s.IsCancelled = !s.IsCancelled;
                    s.LastNoWay = move.Seat;
                    Tell(ShortFuseEventKind.SaidNoWay, move.Seat, FuseCard.NoWay);
                    break;
                case ShortFuseAction.CloseWindow: CloseWindow(); break;
                case ShortFuseAction.Give:
                    Hand(move.Seat, s.Turn, move.Card);
                    s.Step = ShortFuseStep.Turn;
                    break;
                case ShortFuseAction.Hide: Hide(move.Seat, move.Target); break;
            }
            return true;
        }

        private void Play(ShortFuseMove move)
        {
            ShortFuseState s = State;
            Drop(move.Seat, move.Card);
            if (IsSnack(move.Card)) Drop(move.Seat, move.Card);
            s.Pending = move.Card;
            s.PendingTarget = NeedsTarget(move.Card) ? move.Target : ShortFuseState.None;
            s.IsCancelled = false;
            s.LastNoWay = ShortFuseState.None;
            s.Step = ShortFuseStep.Window;
            Tell(ShortFuseEventKind.Played, move.Seat, move.Card, s.PendingTarget);
        }

        private void CloseWindow()
        {
            ShortFuseState s = State;
            s.Step = ShortFuseStep.Turn;
            if (s.IsCancelled)
            {
                Tell(ShortFuseEventKind.Cancelled, s.Turn, s.Pending);
                return;
            }
            Tell(ShortFuseEventKind.Happened, s.Turn, s.Pending, s.PendingTarget);
            switch (s.Pending)
            {
                case FuseCard.PassTheBox:
                    int turns = Config.BoxTurns + (s.IsBoxed ? s.TurnsLeft : 0);
                    StartTurn(NextSeat(s.Turn));
                    s.TurnsLeft = turns;
                    s.IsBoxed = true;
                    break;
                case FuseCard.Tiptoe: EndTurn(); break;
                case FuseCard.Shake:
                    s.Random.Shuffle(s.Deck);
                    foreach (List<FuseCard> known in s.Known) known.Clear();
                    break;
                case FuseCard.Peek:
                    s.Known[s.Turn].Clear();
                    for (int i = 0; i < Config.PeekCount && i < s.Deck.Count; i++) s.Known[s.Turn].Add(s.Deck[s.Deck.Count - 1 - i]);
                    break;
                case FuseCard.Gimme:
                    // The target may have played their last No Way in this window.
                    if (s.Hands[s.PendingTarget].Count > 0) s.Step = ShortFuseStep.Give;
                    break;
                default:
                    List<FuseCard> from = s.Hands[s.PendingTarget];
                    if (from.Count > 0) Hand(s.PendingTarget, s.Turn, from[s.Random.Next(from.Count)]);
                    break;
            }
        }

        private void Draw(int seat)
        {
            ShortFuseState s = State;
            FuseCard card = TakeTop();
            foreach (List<FuseCard> known in s.Known)
            {
                if (known.Count > 0) known.RemoveAt(0);
            }
            if (card != FuseCard.Firecracker)
            {
                Receive(seat, card);
                Tell(ShortFuseEventKind.Drew, seat, card);
                EndTurn();
                return;
            }
            Tell(ShortFuseEventKind.FoundFirecracker, seat, card);
            if (s.Hands[seat].Contains(FuseCard.WaterBucket))
            {
                Drop(seat, FuseCard.WaterBucket);
                s.Step = ShortFuseStep.Hide;
                Tell(ShortFuseEventKind.Saved, seat, FuseCard.WaterBucket);
                return;
            }
            s.Discard.AddRange(s.Hands[seat]);
            s.Hands[seat].Clear();
            s.Out.Add(seat);
            Tell(ShortFuseEventKind.Out, seat);
            if (Living > 1)
            {
                StartTurn(NextSeat(seat));
                return;
            }
            s.Step = ShortFuseStep.GameOver;
            Tell(ShortFuseEventKind.Won, NextSeat(seat));
        }

        private void Hide(int seat, int above)
        {
            ShortFuseState s = State;
            s.Deck.Insert(s.Deck.Count - above, FuseCard.Firecracker);
            for (int other = 0; other < Players; other++)
            {
                if (other != seat) s.Known[other].Clear();
                else if (above <= s.Known[seat].Count) s.Known[seat].Insert(above, FuseCard.Firecracker);
            }
            Tell(ShortFuseEventKind.Hidden, seat);
            EndTurn();
        }

        private void EndTurn()
        {
            if (State.TurnsLeft > 1)
            {
                State.TurnsLeft--;
                State.Step = ShortFuseStep.Turn;
                Tell(ShortFuseEventKind.TurnStarted, State.Turn);
            }
            else StartTurn(NextSeat(State.Turn));
        }

        private void StartTurn(int seat)
        {
            ShortFuseState s = State;
            bool isNewRound = seat <= s.Turn;
            s.Turn = seat;
            s.TurnsLeft = 1;
            s.IsBoxed = false;
            s.TurnsTaken++;
            s.Step = ShortFuseStep.Turn;
            Tell(ShortFuseEventKind.TurnStarted, seat);
            if (!isNewRound) return;
            s.Round++;
            CountVotes();
        }

        // The living player with the most votes gets a random card back. Buckets stay in the pile.
        private void CountVotes()
        {
            ShortFuseState s = State;
            var votes = new int[Players];
            int most = 0;
            for (int ghost = 0; ghost < Players; ghost++)
            {
                int target = s.Votes[ghost];
                s.Votes[ghost] = ShortFuseState.None;
                if (target >= 0 && !IsOut(target) && ++votes[target] > most) most = votes[target];
            }
            List<FuseCard> gifts = s.Discard.FindAll(card => card != FuseCard.WaterBucket);
            if (most == 0 || gifts.Count == 0) return;
            var chosen = new List<int>();
            for (int seat = 0; seat < Players; seat++)
            {
                if (votes[seat] == most) chosen.Add(seat);
            }
            int lucky = chosen[s.Random.Next(chosen.Count)];
            FuseCard gift = gifts[s.Random.Next(gifts.Count)];
            s.Discard.Remove(gift);
            Receive(lucky, gift);
            Tell(ShortFuseEventKind.Gift, lucky, gift);
        }

        private void Hand(int from, int to, FuseCard card)
        {
            State.Hands[from].Remove(card);
            Receive(to, card);
            Tell(ShortFuseEventKind.Took, to, card, from);
        }

        // Hands stay in order, so two of the same lie side by side.
        private void Receive(int seat, FuseCard card)
        {
            State.Hands[seat].Add(card);
            State.Hands[seat].Sort();
        }

        private void Drop(int seat, FuseCard card)
        {
            State.Hands[seat].Remove(card);
            State.Discard.Add(card);
        }

        private FuseCard TakeTop()
        {
            FuseCard card = State.Deck[State.Deck.Count - 1];
            State.Deck.RemoveAt(State.Deck.Count - 1);
            return card;
        }

        private void Tell(ShortFuseEventKind kind, int seat, FuseCard card = default, int target = ShortFuseState.None) => events.Add(new ShortFuseEvent(kind, seat, card, target));

        private static void Add(List<FuseCard> to, FuseCard card, int count)
        {
            for (int i = 0; i < count; i++) to.Add(card);
        }
    }
}
