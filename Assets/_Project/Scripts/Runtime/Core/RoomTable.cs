using System;

namespace BaseGame.Core
{
    /// <summary>What the host picked in the room, in the shape that travels to everyone (Setup in web/src/protocol.ts).</summary>
    [Serializable]
    public sealed class RoomSetup
    {
        public int game;

        /// <summary>The settings of the game in their order: the number of the choice, or 1 for a switch that is on.</summary>
        public int[] options = Array.Empty<int>();

        /// <summary>Empty for a free seat, "bot:ANIMAL:NAME NUMBER" for a bot, or a person's ID.</summary>
        public string[] seats = Array.Empty<string>();
    }

    /// <summary>One seat at an online table.</summary>
    [Serializable]
    public sealed class TableSeat
    {
        public string id;

        /// <summary>Empty for a bot.</summary>
        public string name;
        public string avatar;
        public bool bot;

        /// <summary>The person left, or is here and does nothing. A bot plays on until they come back.</summary>
        public bool away;
    }

    /// <summary>
    /// A game that everybody's device plays by itself, in step with the others. With the seed and the moves in the
    /// server's order, every device gets to the same place.
    /// </summary>
    [Serializable]
    public sealed class RoomTable
    {
        public string id;

        /// <summary>The build that started the game. Another build could have other rules.</summary>
        public string build;
        public string seed;
        public RoomSetup setup;
        public TableSeat[] seats = Array.Empty<TableSeat>();

        /// <summary>Whose device moves the bots and the clock.</summary>
        public string driver;

        /// <summary>Milliseconds since the start.</summary>
        public float age;
        public string[] moves = Array.Empty<string>();
    }

    /// <summary>One move at an online table.</summary>
    public readonly struct TableMove
    {
        public TableMove(string table, int at, string text)
        {
            Table = table;
            At = at;
            Text = text;
        }

        /// <summary>The table's ID.</summary>
        public string Table { get; }

        /// <summary>Its place among the moves of the game, from 0.</summary>
        public int At { get; }
        public string Text { get; }
    }
}
