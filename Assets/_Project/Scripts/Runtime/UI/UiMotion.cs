namespace BaseGame.UI
{
    /// <summary>The Style guide's motion times, and whether the player asked for less motion.</summary>
    public static class UiMotion
    {
        public const int PanelMs = 220;
        public const int CardMs = 220;

        /// <summary>Set by the Reduce motion setting. Moves become instant.</summary>
        public static bool Reduced { get; set; }
    }
}
