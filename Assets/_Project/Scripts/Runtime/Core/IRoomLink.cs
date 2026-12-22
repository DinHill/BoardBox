using System;
using System.Collections.Generic;

namespace BaseGame.Core
{
    /// <summary>What a line in the chat panel is.</summary>
    public enum RoomMessageKind { Text, Quick, Hidden, System }

    /// <summary>One line in the room's chat.</summary>
    public readonly struct RoomMessage
    {
        public RoomMessage(string senderId, string text, RoomMessageKind kind, int quick = -1)
        {
            SenderId = senderId;
            Text = text;
            Kind = kind;
            Quick = quick;
        }

        /// <summary>The sender's player ID. Empty for system lines.</summary>
        public string SenderId { get; }

        /// <summary>What was said. Empty for quick chat and hidden lines.</summary>
        public string Text { get; }
        public RoomMessageKind Kind { get; }

        /// <summary>The quick chat number: a phrase first, then the emotes. -1 for other lines.</summary>
        public int Quick { get; }
    }

    /// <summary>A real person in the room, as the room server describes them.</summary>
    [Serializable]
    public sealed class RoomPerson
    {
        public string id;
        public string name;
        public string avatar;
        public bool host;
        public bool voice;
        public bool muted;
    }

    /// <summary>The state of the connection to the room.</summary>
    public enum RoomStatus { Closed, Connecting, Open, Reconnecting }

    /// <summary>Why the room ended for you.</summary>
    public enum RoomEnd { OpenedElsewhere, Kicked, Full, Locked, SignIn, Error }

    /// <summary>A line you sent was held back or changed.</summary>
    public enum ChatNotice { TooFast, Shortened, NeedsAge }

    /// <summary>
    /// The game's one connection to the room server: who is here, chat, and who is speaking.
    /// <see cref="Online.RoomLink"/> is the real one. The UI only sees this interface.
    /// </summary>
    public interface IRoomLink
    {
        event Action<RoomMessage> OnMessage;

        /// <summary>Raised with a player ID and whether that player is speaking now.</summary>
        event Action<string, bool> OnSpeakingChanged;

        /// <summary>Raised when <see cref="People"/> or <see cref="IsLocked"/> changed.</summary>
        event Action OnPeopleChanged;
        event Action<RoomStatus> OnStatusChanged;
        event Action<ChatNotice> OnNotice;

        /// <summary>Raised when you are out of the room and will not reconnect.</summary>
        event Action<RoomEnd> OnEnded;

        RoomStatus Status { get; }
        IReadOnlyList<RoomPerson> People { get; }
        string YourId { get; }
        bool IsLocked { get; }

        void Open(string code, string yourName, string avatar, bool isGrownUp);
        void Close();

        /// <summary>Tells the server the answer to the age question changed.</summary>
        void SetGrownUp(bool isGrownUp);
        void SendText(string text);
        void SendQuick(int quick);

        /// <summary>Host only: keeps new people out.</summary>
        void SetLocked(bool locked);

        /// <summary>Host only.</summary>
        void Kick(string playerId);

        /// <summary>Handles what arrived since the last frame.</summary>
        void Tick(float deltaTime);
    }
}
