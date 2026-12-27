using System;
using BaseGame.Rules.FullMoon;

namespace BaseGame.Core.Online
{
    /// <summary>
    /// Every message that can arrive, in one shape, because JsonUtility needs a fixed one. <see cref="t"/> says
    /// which it is, and only that message's fields are set. See web/src/protocol.ts and web/public/room-client.js.
    /// </summary>
    [Serializable]
    internal sealed class RoomEvent
    {
        public string t;
        public string id;
        public string secret;
        public RoomPerson[] people;
        public RoomPerson person;
        public bool joined;
        public bool kicked;
        public bool locked;
        public bool listed;
        public bool on;
        public string from;
        public string text;
        public int phrase = -1;
        public bool hidden;
        public string code;
        public string group;
        public MoonView moon;
        public int seat;
        public string line;
        public int about = -1;
        public RoomSetup setup;
        public RoomTable table;
        public int at;
        public string move;
        public string driver;
        public bool away;
        public bool stopped;
        public string by;
        public float ms;

        // Added on this side: the connection, voice, microphone and sound.
        public string state;
        public int reason;
        public bool muted;
        public string problem;

        /// <summary>Milliseconds this lay in the browser before the game read it.</summary>
        public float waited;
        public bool ok;
        public bool needed;
    }

    /// <summary>Every message the game sends, in one shape.</summary>
    [Serializable]
    internal sealed class RoomCommand
    {
        public string t;
        public string name;
        public string avatar;
        public bool grownUp;
        public string id;
        public string secret;
        public bool join;
        public bool fromList;
        public string text;
        public int phrase;
        public string group;
        public bool on;
        public int bots;
        public int talk;
        public int target;
        public string line;
        public int about;
        public RoomSetup setup;
        public string build;
        public int at;
        public bool own;
        public string move;
        public int late;
    }
}
