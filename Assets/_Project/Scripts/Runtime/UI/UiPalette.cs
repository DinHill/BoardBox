using BaseGame.Gameplay.Draft;
using UnityEngine;

namespace BaseGame.UI
{
    /// <summary>
    /// The Style guide's colour tokens for code that draws shapes itself. Everything else takes
    /// its colours from Styles/Tokens.uss: keep the two the same.
    /// </summary>
    public static class UiPalette
    {
        public static readonly Color Cream = Hex(0xFFF6E5);
        public static readonly Color CreamShade = Hex(0xF1E4CC);
        public static readonly Color Ink = Hex(0x1E2430);
        public static readonly Color Gold = Hex(0xF2B632);
        public static readonly Color Danger = Hex(0xC2373C);
        public static readonly Color FeltDark = Hex(0x174A3A);

        private static readonly Color[] Seats =
        {
            Hex(0xE5484D), Hex(0x2F7DE1), Hex(0x2FA84F), Hex(0xF5C518), Hex(0x8E5BD6), Hex(0xF08A24), Hex(0x1FA5A5), Hex(0xE85D9A)
        };

        /// <summary>The colour of a seat, 0 to 7.</summary>
        public static Color Seat(int seat) => Seats[Mathf.Clamp(seat, 0, Seats.Length - 1)];

        /// <summary>The face colour of a card. Wild cards are ink.</summary>
        public static Color Card(CardColour colour) => colour == CardColour.Wild ? Ink : Seats[(int)colour];

        private static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    }
}
