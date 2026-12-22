using System;

namespace BaseGame.Core.Online
{
    /// <summary>
    /// Carries messages between the game and the room server, and reconnects by itself. In a browser the page does
    /// it (<see cref="WebTransport"/>). In the Editor and desktop builds it is a normal socket (<see cref="SocketTransport"/>).
    /// </summary>
    public interface IRoomTransport
    {
        /// <param name="hello">Makes the first message. Asked again for every reconnect.</param>
        void Open(string server, string code, Func<string> hello);
        void Send(string json);
        void Close();

        /// <summary>Takes the next message that arrived. False when there is none.</summary>
        bool TryRead(out string json);
    }
}
