namespace BaseGame.Core
{
    /// <summary>
    /// Every sound of the game (design doc: Style guide, Sound and music). The clips are in Assets/_Project/Audio, made by
    /// tools/audio/make_sounds.py, and <see cref="BaseGame.Data.SoundSet"/> says which clip belongs to which name.
    /// New ones go at the end: the asset keeps the numbers.
    /// </summary>
    public enum SoundId
    {
        Tap,

        /// <summary>That does not work now.</summary>
        Refused,
        CardDraw,
        CardPlay,
        Shuffle,

        /// <summary>A card that does something.</summary>
        SpecialCard,

        /// <summary>Somebody called their last card.</summary>
        LastCard,
        Die,
        Dice,

        /// <summary>A piece lands on a square.</summary>
        Step,
        Capture,

        /// <summary>Something good was reached: a horse is home, a landmark stands, five are in a row.</summary>
        Home,
        CoinGain,
        CoinPay,
        Build,
        YourTurn,

        /// <summary>One of the last seconds, or something to be quick about.</summary>
        Warning,
        Chat,
        Joined,
        Left,
        Win,
        Lose,

        /// <summary>A pencil draws a mark on paper.</summary>
        Mark,
        Line,
        Fuse,
        Boom,
        Splash,
        Night,
        Day,
        Vote
    }

    /// <summary>The two quiet loops, or none.</summary>
    public enum MusicId { None, Room, Game }
}
