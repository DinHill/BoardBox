using System;
using System.Collections.Generic;

namespace BaseGame.Rules
{
    /// <summary>
    /// The random generator of every game: small, seeded, and the same on every device. All shuffles and
    /// dice come from it, so a seed and a list of moves always replay to the same end.
    /// </summary>
    public sealed class Pcg32
    {
        private const ulong Multiplier = 6364136223846793005UL;
        private const ulong Increment = 1442695040888963407UL;

        private ulong state;

        public Pcg32(ulong seed)
        {
            state = 0UL;
            NextBits();
            state += seed;
            NextBits();
        }

        /// <summary>A whole number from 0 to <paramref name="limit"/> - 1, each as likely as the others.</summary>
        public int Next(int limit)
        {
            if (limit <= 0) throw new ArgumentOutOfRangeException(nameof(limit));
            uint range = (uint)limit;
            // Numbers under the threshold would make some results a little more likely.
            uint threshold = (uint)(-(int)range) % range;
            uint bits;
            do bits = NextBits(); while (bits < threshold);
            return (int)(bits % range);
        }

        /// <summary>One six-sided die: 1 to 6.</summary>
        public int RollDie() => Next(6) + 1;

        public void Shuffle<T>(IList<T> items)
        {
            for (int i = items.Count - 1; i > 0; i--)
            {
                int other = Next(i + 1);
                (items[i], items[other]) = (items[other], items[i]);
            }
        }

        private uint NextBits()
        {
            ulong old = state;
            state = unchecked(old * Multiplier + Increment);
            uint shifted = (uint)(((old >> 18) ^ old) >> 27);
            int turn = (int)(old >> 59);
            return (shifted >> turn) | (shifted << (-turn & 31));
        }
    }
}
