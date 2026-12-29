using System;
using System.Collections.Generic;

namespace BaseGame.UI
{
    /// <summary>Plays the table's motions one after another. With Reduce motion on, each one jumps to its
    /// end, and only the pauses for reading stay.</summary>
    public sealed class Timeline
    {
        private readonly Queue<(float Seconds, Action<float> Show, bool Wait)> steps = new Queue<(float, Action<float>, bool)>();
        private float spent;

        public bool IsBusy => steps.Count > 0;

        /// <param name="show">Called with 0 to 1 while it plays, and always with 1 at the end.</param>
        public void Add(float seconds, Action<float> show)
        {
            if (UiMotion.Reduced) seconds = 0f;
            steps.Enqueue((seconds, show, false));
        }

        /// <summary>Time to read what just appeared. Reading is not motion, so Reduce motion does not shorten it.</summary>
        public void Wait(float seconds) => Wait(seconds, _ => { });

        /// <summary>Keep a timed reveal even when ordinary movement is skipped.</summary>
        public void Wait(float seconds, Action<float> show) => steps.Enqueue((seconds, show, true));

        /// <summary>Something that happens at once when its turn comes.</summary>
        public void Then(Action happen) => Add(0f, _ => happen());

        public void Tick(float deltaTime)
        {
            float previous = spent;
            spent += deltaTime;
            while (steps.Count > 0)
            {
                (float seconds, Action<float> show, bool wait) = steps.Peek();
                // Elapsed motion time must not eat into the next reading pause.
                if (UiMotion.Reduced && !wait) seconds = previous;
                previous = 0f;
                if (spent < seconds)
                {
                    show(spent / seconds);
                    return;
                }
                spent -= seconds;
                steps.Dequeue();
                show(1f);
            }
            spent = 0f;
        }

        public void Clear()
        {
            steps.Clear();
            spent = 0f;
        }
    }
}
