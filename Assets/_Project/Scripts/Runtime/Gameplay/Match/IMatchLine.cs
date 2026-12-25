namespace BaseGame.Gameplay
{
    /// <summary>What a match needs from an online table: where its moves go, and what this device has to look after.</summary>
    public interface IMatchLine
    {
        /// <summary>Your seat, or -1 when you only watch.</summary>
        int YourSeat { get; }

        /// <summary>True while this device moves the bots and the clock for everyone.</summary>
        bool Drives { get; }

        /// <summary>Sends a move. It counts once it comes back from the server, in its place among all moves.</summary>
        /// <param name="at">How many moves the match has seen.</param>
        /// <param name="isOwn">You made it yourself, so it counts even when another move came first.</param>
        /// <param name="late">The player's time was over after this many seconds, and the game moves for them. Otherwise 0.</param>
        void Send(int at, bool isOwn, string move, int late);

        /// <summary>The game is over after this many moves.</summary>
        void Finish(int moves);
    }
}
