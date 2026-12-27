using System;
using System.Collections.Generic;
using BaseGame.Rules.FullMoon;

namespace BaseGame.Core
{
    /// <summary>What a line in the chat panel is.</summary>
    public enum RoomMessageKind { Text, Quick, Hidden, System }

    /// <summary>Who a chat line was for: everyone, or in Full Moon only the wolves or the players who are out.</summary>
    public enum ChatGroup { Everyone, Wolves, Ghosts }

    /// <summary>One line in the room's chat.</summary>
    public readonly struct RoomMessage
    {
        public RoomMessage(string senderId, string text, RoomMessageKind kind, int quick = -1, ChatGroup group = ChatGroup.Everyone)
        {
            Group = group;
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

        /// <summary>Who could read it.</summary>
        public ChatGroup Group { get; }
    }

    /// <summary>A real person in the room, as the room server describes them.</summary>
    [Serializable]
    public sealed class RoomPerson
    {
        public string id;
        public string name;
        public string avatar;
        public bool host;

        /// <summary>Wants the next game to start. The host does not have to say so.</summary>
        public bool ready;
        public bool voice;
        public bool muted;
    }

    /// <summary>The state of the connection to the room.</summary>
    public enum RoomStatus { Closed, Connecting, Open, Reconnecting }

    /// <summary>Why the room ended for you.</summary>
    public enum RoomEnd { OpenedElsewhere, Kicked, Full, Locked, SignIn, NoRoom, Error, CodeTaken, StaleListing, BadMessage }

    /// <summary>A line you sent was held back or changed, or an answer to something you asked for.</summary>
    public enum ChatNotice { TooFast, Shortened, NeedsAge, Night, NeedsPeople, TooLate, HostAsked, HostIsHere, SeatTaken, Spectators, PrivateDeal }

    /// <summary>
    /// The game's one connection to the room server: who is here, chat, and who is speaking.
    /// <see cref="Online.RoomLink"/> is the real one. The UI only sees this interface.
    /// </summary>
    public interface IRoomLink
    {
        event Action<RoomMessage> OnMessage;

        /// <summary>Raised with a player ID and whether that player is speaking now.</summary>
        event Action<string, bool> OnSpeakingChanged;

        /// <summary>Raised when <see cref="People"/>, <see cref="IsLocked"/> or <see cref="IsListed"/> changed.</summary>
        event Action OnPeopleChanged;
        event Action<RoomStatus> OnStatusChanged;
        event Action<ChatNotice> OnNotice;

        /// <summary>Raised when you are out of the room and will not reconnect.</summary>
        event Action<RoomEnd> OnEnded;

        RoomStatus Status { get; }
        IReadOnlyList<RoomPerson> People { get; }
        string YourId { get; }
        bool IsLocked { get; }

        /// <summary>Strangers can find this room in the list on the first screen.</summary>
        bool IsListed { get; }

        /// <param name="isJoining">The room must be there already. Otherwise the code opens a new one.</param>
        void Open(string code, string yourName, string avatar, bool isGrownUp, bool isJoining = false, bool fromList = false);
        void Close();

        /// <summary>Tells the server the answer to the age question changed.</summary>
        void SetGrownUp(bool isGrownUp);

        /// <param name="group">Who the player thinks can read it. The server refuses it when more people would.</param>
        void SendText(string text, ChatGroup group = ChatGroup.Everyone);
        void SendQuick(int quick, ChatGroup group = ChatGroup.Everyone);

        /// <summary>Host only: keeps new people out.</summary>
        void SetLocked(bool locked);

        /// <summary>Host only, 13 and over: puts the room in the list on the first screen, or takes it out.</summary>
        void SetListed(bool listed);

        /// <summary>Host only.</summary>
        void Kick(string playerId);

        /// <summary>Host only: somebody else becomes the host.</summary>
        void MakeHost(string playerId);

        /// <summary>You want the next game to start, or not yet.</summary>
        void SetReady(bool isReady);

        /// <summary>Asks the host whether they are still there. Without an answer, you become the host.</summary>
        void AskHost();

        /// <summary>You touched the game. That ends a bot that plays for you, and answers <see cref="OnHostAsked"/>.</summary>
        void SayHere();

        /// <summary>You are the host, and somebody asks whether you are still there: their name, and the seconds to answer.</summary>
        event Action<string, float> OnHostAsked;

        /// <summary>A game of Full Moon as you may see it, after every change.</summary>
        event Action<MoonView> OnMoon;

        /// <summary>A living player used one of Full Moon's talk buttons.</summary>
        event Action<MoonSaid> OnMoonSaid;

        /// <summary>No game of Full Moon is running in the room. If you still see one, you missed its end.</summary>
        event Action OnMoonOff;

        /// <summary>Host only: starts Full Moon for everyone in the room.</summary>
        /// <param name="bots">How many empty seats bots may fill.</param>
        void StartMoon(int bots, int talkSeconds);
        void PickInMoon(int target);
        void WantMoonVote();
        void SayInMoon(MoonLine line, int about);

        /// <summary>The host picked another game, setting or seat.</summary>
        event Action<RoomSetup> OnSetup;

        /// <summary>A game starts for everyone, or one was already running when you came in or came back.</summary>
        event Action<RoomTable> OnTable;
        event Action<TableMove> OnTableMove;

        /// <summary>Raised with a table's ID, a seat, and whether its player is gone now.</summary>
        event Action<string, int, bool> OnTableSeat;

        /// <summary>Raised with the ID of the player whose device moves the bots and the clock from now on.</summary>
        event Action<string> OnTableDriver;

        /// <summary>No such game is running. True when the host ended it.</summary>
        event Action<bool> OnTableOff;

        /// <summary>True once the server has told what the room looks like, so the host may change it.</summary>
        bool IsSettled { get; }

        /// <summary>Host only: shows everyone what you picked.</summary>
        void SendSetup(RoomSetup setup);
        void TakeSeat(int seat);

        /// <summary>Host only: starts a game for everyone in the room.</summary>
        /// <param name="build">Your version of the game.</param>
        void StartTable(RoomSetup setup, string build);

        /// <summary>Host only: ends the game for everyone.</summary>
        void StopTable();

        /// <param name="at">How many moves this device has seen.</param>
        /// <param name="isOwn">The player made it, so it counts even when another move came first.</param>
        /// <param name="late">The player's time was over after this many seconds, and the game moves for them. Otherwise 0.</param>
        void SendMove(string table, int at, bool isOwn, string move, int late);

        /// <summary>Tells the server that the game is over after this many moves.</summary>
        void FinishTable(string table, int moves);

        /// <summary>Handles what arrived since the last frame.</summary>
        void Tick(float deltaTime);
    }
}
