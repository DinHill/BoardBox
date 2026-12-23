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
    /// </summary>
    public abstract class BoardMatch
    {
        private readonly bool[] bots;
        private readonly Pcg32 pauses;
        private long decision = -1;
        private float spent;
        private float thought;
        private float thinking;
        private float hold;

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

        /// <summary>Raised with a person's seat when their time is over, just after the game moved for them.</summary>
        public event Action<int> OnTimeOver;

        public abstract bool IsOver { get; }

        /// <summary>The seat that has to decide now.</summary>
        public abstract int Decider { get; }

        /// <summary>The time left to decide, from 1 down to 0. Stays 1 without a timer.</summary>
        public virtual float TimeLeft => Limit > 0f ? Mathf.Clamp01(1f - spent / Limit) : 1f;

        /// <summary>False while there is all the time in the world.</summary>
        public bool HasLimit => Limit > 0f;

        public int Players => bots.Length;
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
            if (decision < 0) Restart();
            spent += deltaTime;
            thought += deltaTime;
            if (TickExtra(deltaTime)) return;
            if (IsBot(Decider))
            {
                if (thought >= Mathf.Max(thinking, BotWait)) MoveBot(Decider);
            }
            else if (Limit > 0f && spent >= Limit) OnTimeUp();
        }

        /// <summary>For things that happen outside the decider's turn. True when it moved.</summary>
        protected virtual bool TickExtra(float deltaTime) => false;

        protected abstract void MoveBot(int seat);

        protected abstract void MoveSafely(int seat);

        protected virtual void OnTimeUp() => MoveForAbsent(Decider);

        /// <summary>The safe move for somebody whose time is over, and the news that it happened.</summary>
        protected void MoveForAbsent(int seat)
        {
            MoveSafely(seat);
            OnTimeOver?.Invoke(seat);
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
            OnMoved?.Invoke();
        }

        private void Restart()
        {
            decision = Decision;
            spent = 0f;
            thought = 0f;
            if (thinking <= 0f) thinking = Timing.BotLongest;
        }
    }
}
