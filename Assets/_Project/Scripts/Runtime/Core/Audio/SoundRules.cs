using System.Collections.Generic;
using UnityEngine;

namespace BaseGame.Core
{
    /// <summary>What decides whether and how loud a sound plays, without anything that makes noise.</summary>
    public sealed class SoundRules
    {
        private readonly Dictionary<SoundId, double> nextAt = new Dictionary<SoundId, double>();

        /// <summary>From a slider (0 to 1) to a loudness. Ears hear steps of a square as even.</summary>
        public static float Loudness(float slider) => Mathf.Clamp01(slider) * Mathf.Clamp01(slider);

        /// <summary>False when the same sound has only just started: ten coins at once are one jingle.</summary>
        /// <param name="at">When it would start, in seconds.</param>
        public bool MayPlay(SoundId id, double at, float gap)
        {
            if (nextAt.TryGetValue(id, out double next) && at < next && at > next - gap * 2.0) return false;
            nextAt[id] = at + gap;
            return true;
        }
    }
}
