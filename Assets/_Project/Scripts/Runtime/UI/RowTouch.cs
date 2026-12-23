using UnityEngine;

namespace BaseGame.UI
{
    /// <summary>
    /// What a finger or a wheel means on the Five in a Row paper. Squares are small on a phone and hands are not exact,
    /// so these rules forgive a little. Plain maths, so tests cover them.
    /// </summary>
    public static class RowTouch
    {
        private const float QuickTap = 0.35f;
        private const float EasySquare = 60f;
        private const float WheelZoom = 1.15f;
        private const float PinchSlop = 24f;

        /// <summary>True when this tap confirms the square that was chosen before.</summary>
        /// <param name="chosen">The square that waits for a second tap, or -1.</param>
        /// <param name="tapped">The square under the finger, or -1 next to the paper.</param>
        /// <param name="squares">How many squares the paper is wide.</param>
        /// <param name="squareSize">The width of a square on the screen, in layout pixels.</param>
        /// <param name="sinceLast">Seconds since the tap before.</param>
        public static bool Confirms(int chosen, int tapped, int squares, float squareSize, float sinceLast)
        {
            if (chosen < 0 || tapped < 0) return false;
            if (chosen == tapped) return true;
            // The second half of a quick double tap often lands on a neighbour. A slower tap there moves the choice.
            return sinceLast <= QuickTap && squareSize < EasySquare
                && Mathf.Abs(chosen % squares - tapped % squares) <= 1 && Mathf.Abs(chosen / squares - tapped / squares) <= 1;
        }

        /// <summary>
        /// How much the wheel changes the zoom. 1 without the Ctrl or Command key: a finger that brushes the wheel or the
        /// touchpad while it clicks must not move the paper.
        /// </summary>
        public static float WheelFactor(float delta, bool hasKey) => hasKey ? Mathf.Pow(WheelZoom, -Mathf.Clamp(delta, -1f, 1f)) : 1f;

        /// <summary>True once two fingers really move apart or together. Two quick taps can overlap for a moment.</summary>
        public static bool IsPinch(float distanceAtStart, float distance) => Mathf.Abs(distance - distanceAtStart) > PinchSlop;
    }
}
