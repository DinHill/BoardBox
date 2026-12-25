using System;
using System.Collections.Generic;
using BaseGame.Data;
using BaseGame.Rules;
using UnityEngine;

namespace BaseGame.Gameplay
{
    /// <summary>
    /// Runs one game over time: turn timers, bots that think for a moment, and the safe move for a player
    /// whose time is up. The rules themselves are in BaseGame.Rules. Plain C#, so tests can drive it.
    /// With friends (<see cref="Connect"/>) every device runs the same match. No move counts before the server has given
    /// it a place among all moves, and one device looks after the bots and the clock.
    /// </summary>
    public abstract class BoardMatch
    {
        // How long the device that looks after the bots waits for a person's own device to say that their time is up.
        private const float WaitForPerson = 3f;

        // The clock closes things a moment later than it shows, so a tap in the last moment still arrives in time.
        private const float WaitForAll = 0.6f;

        // After this long the other devices step in for one that does not do its part.
        private const float WaitForDriver = 5f;

        // A move that did not come back is sent again.
        private const float SendAgain = 4f;

        private readonly bool[] bots;
        private readonly Pcg32 pauses;
        private readonly Queue<string> arrived = new Queue<string>();
        private readonly HashSet<string> yours = new HashSet<string>();
        private IMatchLine line;
        private int taken;
        private int sentAt = -1;
        private float sentFor;
        private int wantedAt = -1;
        private float wantedFor;
        private float yoursFor;
        private bool isTicking;
        private bool isPatient;
        private bool isCatchingUp;
        private long decision = -1;
        private float spent;
        private float thought;
        private float thinking;
        private float hold;
        private int late;

        protected BoardMatch(IReadOnlyList<bool> isBot, MatchTiming timing, TurnSpeed speed, ulong seed)
        {
            bots = new bool[isBot.Count];
            for (int seat = 0; seat < bots.Length; seat++) bots[seat] = isBot[seat];
            Timing = timing;
            Speed = timing.Factor(speed);
            // Its own generator: how long bots think never changes the cards or dice.
            pauses = new Pcg32(seed ^ 0x5DEECE66DUL);
        }

        /// <summary>Raised after every move, by anyone. The rules engine lists what happened.</summary>
        public event Action OnMoved;

        /// <summary>Raised with a person's seat when their time is over and the game moves for them.</summary>
        public event Action<int> OnTimeOver;

        public abstract bool IsOver { get; }

        /// <summary>The seat that has to decide now.</summary>
        public abstract int Decider { get; }

        /// <summary>The time left to decide, from 1 down to 0. Stays 1 without a timer.</summary>
        public virtual float TimeLeft => Limit > 0f ? Mathf.Clamp01(1f - spent / Limit) : IsAlmostIdle ? IdleLeft / Timing.IdleWarning : 1f;

        /// <summary>The seconds left before the game moves for the decider, or -1 without a timer.</summary>
        public virtual float SecondsLeft => Limit > 0f ? Mathf.Max(0f, Limit - spent) : IsAlmostIdle ? IdleLeft : -1f;

        // Without timers there is all the time in the world, but nobody can keep their friends waiting for ever.
        private float Allowed => Limit > 0f ? Limit : IsOnline ? Timing.IdleWait : 0f;
        private float IdleLeft => Mathf.Max(0f, Timing.IdleWait - spent);
        private bool IsAlmostIdle => IsOnline && IdleLeft <= Timing.IdleWarning;

        /// <summary>False while there is all the time in the world.</summary>
        public bool HasLimit => Limit > 0f;

        public int Players => bots.Length;

        /// <summary>True when friends play along on their own devices.</summary>
        public bool IsOnline => line != null;

        /// <summary>Moves that arrived and are not shown yet.</summary>
        public int Waiting => arrived.Count;
        protected MatchTiming Timing { get; }

        /// <summary>What Normal times are multiplied by. 0 means no timers.</summary>
        protected float Speed { get; }

        /// <summary>Changes whenever a new timer has to start.</summary>
        protected abstract long Decision { get; }

        /// <summary>Seconds for the decision that is open now. 0 for no limit.</summary>
        protected abstract float Limit { get; }

        /// <summary>The shortest time a bot has to wait now, on top of its thinking time.</summary>
        protected virtual float BotWait => 0f;

        /// <summary>Multiplies how long bots think, for example when no person is playing now.</summary>
        protected virtual float BotPace => 1f;

        public bool IsBot(int seat) => bots[seat];

        /// <summary>Lets a bot play a seat, or a person again: somebody left an online table or came back.</summary>
        public void SetBot(int seat, bool isBot) => bots[seat] = isBot;

        /// <summary>Joins an online table, after the moves that were made there already. Nothing is shown for those.</summary>
        public void Connect(IMatchLine table, IReadOnlyList<string> moves)
        {
            line = table ?? throw new ArgumentNullException(nameof(table));
            isCatchingUp = true;
            foreach (string move in moves) Take(move);
            isCatchingUp = false;
        }

        /// <summary>A move from the server. It is made when the table has shown the ones before it.</summary>
        public void Arrive(string move) => arrived.Enqueue(move);

        /// <summary>Waits before the next timer runs or bot moves, so the table can show what happened.</summary>
        public void Hold(float seconds) => hold = Mathf.Max(hold, seconds);

        public void Tick(float deltaTime)
        {
            if (IsOver) return;
            if (hold > 0f)
            {
                hold -= deltaTime;
                return;
            }
            if (arrived.Count > 0)
            {
                Take(arrived.Dequeue());
                return;
            }
            if (decision < 0) Restart();
            spent += deltaTime;
            thought += deltaTime;
            if (IsOnline)
            {
                wantedFor += deltaTime;
                sentFor += deltaTime;
                if ((yoursFor += deltaTime) >= SendAgain) yours.Clear();
                // What this device decided is on its way.
                if (sentAt == taken && sentFor < SendAgain) return;
            }
            isTicking = true;
            Act(deltaTime);
            isTicking = isPatient = false;
        }

        private void Act(float deltaTime)
        {
            if (TickExtra(deltaTime)) return;
            int seat = Decider;
            float wait = IsOnline ? PatienceFor(seat) : 0f;
            // From here on the waiting is done.
            isPatient = true;
            if (IsBot(seat))
            {
                if (thought >= Mathf.Max(thinking, BotWait) + wait) MoveBot(seat);
            }
            else if (Allowed > 0f && spent >= Allowed + wait) OnTimeUp();
        }

        /// <summary>For things that happen outside the decider's turn. True when it moved.</summary>
        protected virtual bool TickExtra(float deltaTime) => false;

        protected abstract void MoveBot(int seat);

        protected abstract void MoveSafely(int seat);

        protected virtual void OnTimeUp() => MoveForAbsent(Decider);

        /// <summary>The safe move for somebody whose time is over, and the news that it happened.</summary>
        protected void MoveForAbsent(int seat)
        {
            late = Mathf.Max(1, Mathf.RoundToInt(thought));
            MoveSafely(seat);
            late = 0;
            OnTimeOver?.Invoke(seat);
        }

        /// <summary>True on the device that looks after the bots, and always without friends.</summary>
        protected bool Drives => line == null || line.Drives;

        /// <summary>Makes a move that came from the server.</summary>
        protected abstract void Make(string move);

        /// <summary>Sends a move to the server instead of making it.</summary>
        /// <param name="seat">Who makes it, or -1 for the clock.</param>
        /// <param name="isReaction">It can be made next to others, for example a call that is a race.</param>
        protected void Send(int seat, bool isReaction, string move)
        {
            if (!isTicking)
            {
                // A second tap while the first one is on its way does nothing.
                if (!yours.Add(isReaction ? move : string.Empty)) return;
                yoursFor = 0f;
                line.Send(taken, seat >= 0 && seat == line.YourSeat, move, 0);
                return;
            }
            if (wantedAt != taken)
            {
                wantedAt = taken;
                wantedFor = 0f;
            }
            if (!isPatient && wantedFor < PatienceFor(seat)) return;
            sentAt = taken;
            sentFor = 0f;
            line.Send(taken, false, move, late);
        }

        // Everyone could make a bot's move, so everybody but one device waits.
        private float PatienceFor(int seat)
        {
            if (seat >= 0 && seat == line.YourSeat && !IsBot(seat)) return 0f;
            if (!line.Drives) return WaitForDriver;
            return seat < 0 ? WaitForAll : IsBot(seat) ? 0f : WaitForPerson;
        }

        private void Take(string move)
        {
            taken++;
            yours.Clear();
            Make(move);
            if (IsOver) line.Finish(taken);
        }

        /// <summary>How much of the running timer is used, in seconds.</summary>
        protected float Spent
        {
            get => spent;
            set => spent = value;
        }

        /// <summary>How long the decider has been deciding.</summary>
        protected float Thought => thought;

        /// <summary>Call after every move that was made.</summary>
        protected void AfterMove()
        {
            thought = 0f;
            thinking = Mathf.Lerp(Timing.BotShortest, Timing.BotLongest, pauses.Next(101) / 100f) * BotPace;
            if (Decision != decision) Restart();
            if (!isCatchingUp) OnMoved?.Invoke();
        }

        private void Restart()
        {
            decision = Decision;
            spent = 0f;
            thought = 0f;
            if (thinking <= 0f) thinking = Timing.BotLongest;
        }
    }

    /// <summary>A match with its own kind of moves: made at once on this device, or sent to an online table first.</summary>
    public abstract class BoardMatch<TMove> : BoardMatch where TMove : struct
    {
        protected BoardMatch(IReadOnlyList<bool> isBot, MatchTiming timing, TurnSpeed speed, ulong seed) : base(isBot, timing, speed, seed) { }

        /// <summary>Makes a move for a player. False when the rules do not allow it.</summary>
        public bool Submit(TMove move)
        {
            if (!IsOnline) return Play(move);
            if (!IsLegal(move)) return false;
            Send(SeatOf(move), IsReaction(move), Decision + " " + string.Join(" ", Write(move)));
            return true;
        }

        /// <summary>Makes a move by the rules, and calls <see cref="BoardMatch.AfterMove"/>. False when it is not allowed.</summary>
        protected abstract bool Play(TMove move);

        protected abstract bool IsLegal(TMove move);

        /// <summary>Who makes the move, or -1 for the clock.</summary>
        protected abstract int SeatOf(TMove move);

        /// <summary>True for a move of the clock, that no player may make.</summary>
        protected virtual bool IsClock(TMove move) => false;

        /// <summary>True for a move that belongs to no turn, so it still counts when another move came first.</summary>
        protected virtual bool IsReaction(TMove move) => false;

        /// <summary>The move as numbers, the seat first.</summary>
        protected abstract int[] Write(TMove move);

        /// <summary>The move that <see cref="Write"/> wrote. False when the numbers are none.</summary>
        protected abstract bool TryRead(int[] numbers, out TMove move);

        /// <summary>For what the sender decided along with a move.</summary>
        protected virtual void AfterMake(int[] numbers) { }

        protected sealed override void Make(string text)
        {
            string[] parts = text.Split(' ');
            var numbers = new int[parts.Length - 1];
            if (!long.TryParse(parts[0], out long meant)) return;
            for (int i = 0; i < numbers.Length; i++)
            {
                if (!int.TryParse(parts[i + 1], out numbers[i])) return;
            }
            // Other people's devices send this: nothing in it can be taken for granted. All devices refuse the same moves.
            if (!TryRead(numbers, out TMove move)) return;
            int seat = SeatOf(move);
            if (seat != numbers[0] || seat < -1 || seat >= Players || IsClock(move) != (seat < 0)) return;
            // Too late: it was meant for something that is decided already.
            if (!IsReaction(move) && meant != Decision) return;
            if (Play(move)) AfterMake(numbers);
        }
    }
}
