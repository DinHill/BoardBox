using UnityEngine;

namespace BaseGame.Gameplay
{
    /// <summary>
    /// Counts the last seconds of a decision aloud: one tick for each. A decision that is as short as that from the
    /// start does not tick, because then it would always tick.
    /// </summary>
    public sealed class LastSeconds
    {
        /// <summary>The first second that ticks.</summary>
        public const int From = 5;

        private int last;

        /// <summary>Call every frame. True when another second has begun and should be heard.</summary>
        /// <param name="left">The seconds left, or -1 while nothing is to be counted.</param>
        public bool Tick(float left)
        {
            if (left < 0f)
            {
                last = 0;
                return false;
            }
            if (left > From)
            {
                last = From + 1;
                return false;
            }
            int second = Mathf.CeilToInt(left);
            // More time than a moment ago: this is another, short decision.
            if (second > last) last = 0;
            if (second <= 0 || second >= last) return false;
            last = second;
            return true;
        }
    }
}
