using System;
using System.Collections.Generic;
using BaseGame.Core;
using BaseGame.Gameplay.Draft;
using UnityEngine;

namespace BaseGame.Gameplay
{
    /// <summary>
    /// A game with friends, as the room server keeps it: who sits where, the seed, and every move so far. Every device
    /// plays the same match with it. The seats have the same order for everyone, so yours can be any of them.
    /// </summary>
    public sealed class OnlineTable : IMatchLine
    {
        private readonly IRoomLink link;
        private readonly List<string> moves = new List<string>();
        private readonly List<DraftPlayer> players = new List<DraftPlayer>();
        private readonly Func<double> clock;
        private readonly double startedAt;
        private string driver;

        /// <param name="clock">Seconds that also pass while the browser tab sleeps. Null for the real ones.</param>
        public OnlineTable(IRoomLink link, RoomTable table, Func<double> clock = null)
        {
            this.link = link ?? throw new ArgumentNullException(nameof(link));
            this.clock = clock ?? (() => Time.realtimeSinceStartupAsDouble);
            Id = table.id;
            Build = table.build;
            Setup = table.setup;
            Seed = ulong.TryParse(table.seed, out ulong seed) ? seed : 0UL;
            startedAt = this.clock() - table.age / 1000.0;
            YourSeat = -1;
            for (int i = 0; i < table.seats.Length; i++)
            {
                TableSeat seat = table.seats[i];
                bool isYou = !seat.bot && seat.id == link.YourId;
                if (isYou) YourSeat = i;
                players.Add(new DraftPlayer
                {
                    Id = seat.id,
                    Name = seat.bot ? DraftRoom.BotNameOf(seat.id) : seat.name,
                    Avatar = seat.avatar,
                    // The colour of the seat in the room.
                    Seat = Mathf.Max(0, Array.IndexOf(table.setup.seats, seat.id)),
                    IsYou = isYou,
                    IsBot = seat.bot,
                    IsAway = seat.away
                });
            }
            driver = table.driver;
            moves.AddRange(table.moves);
        }

        public string Id { get; }
        public string Build { get; }
        public RoomSetup Setup { get; }
        public ulong Seed { get; }

        /// <summary>The players in the order of their seats, the same on every device.</summary>
        public IReadOnlyList<DraftPlayer> Players => players;
        public int YourSeat { get; }
        public bool Drives => driver == link.YourId;

        /// <summary>You did nothing for too long, and a bot plays your seat until you touch the game.</summary>
        public bool IsBotInYourSeat => YourSeat >= 0 && players[YourSeat].IsAway;

        /// <summary>Seconds since the game started.</summary>
        public float Age => Mathf.Max(0f, (float)(clock() - startedAt));

        /// <summary>The match that follows this table. Null before <see cref="Attach"/>.</summary>
        public BoardMatch Match { get; private set; }

        /// <summary>The server knows this game no longer: it ended while you were away, or the host stopped it.</summary>
        public bool IsGone { get; set; }

        /// <summary>Raised with a seat whose player left, went quiet or came back.</summary>
        public event Action<int> OnSeatChanged;

        /// <summary>Brings a new match to where the game is now, and keeps it in step from here on.</summary>
        public void Attach(BoardMatch match)
        {
            Match = match ?? throw new ArgumentNullException(nameof(match));
            match.Connect(this, moves);
        }

        /// <summary>A move arrived from the server.</summary>
        public void Hear(TableMove move)
        {
            // One that this device has already, or for a game that is over.
            if (move.Table != Id || move.At != moves.Count) return;
            moves.Add(move.Text);
            Match?.Arrive(move.Text);
        }

        /// <summary>The whole table again, after the connection was lost for a moment.</summary>
        public void CatchUp(RoomTable table)
        {
            for (int at = moves.Count; at < table.moves.Length; at++) Hear(new TableMove(Id, at, table.moves[at]));
            for (int seat = 0; seat < players.Count && seat < table.seats.Length; seat++) SetAway(Id, seat, table.seats[seat].away);
            driver = table.driver;
        }

        /// <summary>Somebody left or does nothing, and a bot plays on, or they came back.</summary>
        public void SetAway(string table, int seat, bool isAway)
        {
            if (table != Id || seat < 0 || seat >= players.Count || players[seat].IsAway == isAway) return;
            players[seat].IsAway = isAway;
            Match?.SetBot(seat, isAway || players[seat].IsBot);
            OnSeatChanged?.Invoke(seat);
        }

        public void SetDriver(string playerId) => driver = playerId;

        public void Send(int at, bool isOwn, string move, int late) => link.SendMove(Id, at, isOwn, move, late);

        public void Finish(int count) => link.FinishTable(Id, count);
    }
}
