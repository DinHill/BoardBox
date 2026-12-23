using BaseGame.Rules.LastCard;
using UnityEngine;

namespace BaseGame.UI
{
    /// <summary>
    /// The Style guide's colour tokens for code that draws shapes itself. Everything else takes
    /// its colours from Styles/Tokens.uss: keep the two the same.
    /// </summary>
    public static class UiPalette
    {
        public static readonly Color Cream = Hex(0xFFF4E2);
        public static readonly Color CreamLight = Hex(0xFFFAF1);
        public static readonly Color Wood = Hex(0x8C5333);
        public static readonly Color WoodDark = Hex(0x5E3320);
        public static readonly Color CreamShade = Hex(0xEFDCC4);
        public static readonly Color CreamEdge = Hex(0xD9C3A6);
        public static readonly Color Cloth = Hex(0x4A2B50);
        public static readonly Color Ink = Hex(0x2B1A33);
        public static readonly Color Gold = Hex(0xFFB938);
        public static readonly Color GoldDark = Hex(0xD88B14);
        public static readonly Color Danger = Hex(0xC2373C);
        public static readonly Color Plate = Hex(0x1D1024);

        private static readonly Color[] Seats =
        {
            Hex(0xEC5050), Hex(0x3C86EA), Hex(0x38B05A), Hex(0xF8C727), Hex(0x9A63E0), Hex(0xF08A24), Hex(0x1FA5A5), Hex(0xE85D9A)
        };

        /// <summary>The colour of a seat, 0 to 7.</summary>
        public static Color Seat(int seat) => Seats[Mathf.Clamp(seat, 0, Seats.Length - 1)];

        /// <summary>The face colour of a card. Wild cards are ink.</summary>
        public static Color Card(CardColour colour) => colour == CardColour.Wild ? Ink : Seats[(int)colour];

        private static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    }
}
