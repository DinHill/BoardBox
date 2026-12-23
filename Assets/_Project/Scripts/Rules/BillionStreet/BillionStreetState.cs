using System.Collections.Generic;

namespace BaseGame.Rules.BillionStreet
{
    /// <summary>What the game waits for.</summary>
    public enum StreetStep { Roll, Buy, Build, BuyOut, Festival, FreeTicket, Raise, Trade, Auction, GameOver }

    /// <summary>What happens once every debt is paid.</summary>
    public enum StreetAfterDebt { Finish, OfferBuyout, LeaveIsland }

    public enum StreetWin { None, Side, Groups, Resorts, LastPlayer, Cap }

    /// <summary>Money a player owes. The creditor is a seat, or <see cref="BillionStreetState.Bank"/>.</summary>
    public readonly struct StreetDebt
    {
        public StreetDebt(int seat, int creditor, int amount)
        {
            Seat = seat;
            Creditor = creditor;
            Amount = amount;
        }

        public int Seat { get; }
        public int Creditor { get; }
        public int Amount { get; }
    }

    /// <summary>One trade offer: what the active player gives and what they want for it.</summary>
    public sealed class StreetTrade
    {
        public int To;
        public int[] Gives = System.Array.Empty<int>();
        public int[] Wants = System.Array.Empty<int>();
        public int GivesCash;
        public int WantsCash;
    }

    /// <summary>Everything about one game, in plain data. Only <see cref="BillionStreetGame"/> changes it; tests set it up.</summary>
    public sealed class BillionStreetState
    {
        public const int None = -1;
        public const int Bank = -1;
        public const int Landmark = 4;

        public BillionStreetState(int players, int tiles, Pcg32 random)
        {
            Random = random;
            Cash = new int[players];
            Position = new int[players];
            IsOut = new bool[players];
            IsOnIsland = new bool[players];
            IslandRolls = new int[players];
            CanTravel = new bool[players];
            HasPlayed = new bool[players];
            Kept = new List<StreetCardKind>[players];
            for (int seat = 0; seat < players; seat++) Kept[seat] = new List<StreetCardKind>();
            Owner = new int[tiles];
            Level = new int[tiles];
            for (int tile = 0; tile < tiles; tile++) Owner[tile] = None;
        }

        /// <summary>Dice and shuffles. A new host sets the one it was given.</summary>
        public Pcg32 Random { get; set; }
        public int[] Cash { get; }
        public int[] Position { get; }
        public bool[] IsOut { get; }
        public bool[] IsOnIsland { get; }

        /// <summary>Failed tries to leave the island by doubles.</summary>
        public int[] IslandRolls { get; }

        /// <summary>True for a player who stopped on Travel and may choose a tile on this turn.</summary>
        public bool[] CanTravel { get; }

        /// <summary>Who has had a turn in this round.</summary>
        public bool[] HasPlayed { get; }

        /// <summary>The keep cards in front of each player.</summary>
        public List<StreetCardKind>[] Kept { get; }

        /// <summary>The owner of each tile, or <see cref="None"/>.</summary>
        public int[] Owner { get; }

        /// <summary>The buildings on each tile: 0 to 3 houses, or <see cref="Landmark"/>.</summary>
        public int[] Level { get; }

        /// <summary>The Chance deck, the top card last.</summary>
        public List<StreetCardKind> Deck { get; } = new List<StreetCardKind>();
        public List<StreetCardKind> Used { get; } = new List<StreetCardKind>();

        /// <summary>What is owed now. The first one is being paid.</summary>
        public List<StreetDebt> Debts { get; } = new List<StreetDebt>();

        /// <summary>Players in the order they went bankrupt.</summary>
        public List<int> OutOrder { get; } = new List<int>();

        public StreetStep Step;
        public StreetAfterDebt AfterDebt;
        public int Turn;
        public int Round = 1;

        /// <summary>Counts every turn, so timers know when a new one starts.</summary>
        public int TurnNumber;

        /// <summary>Counts every decision somebody makes outside the turn's own timer: raising money, a trade, a bid.</summary>
        public int SideNumber;
        public int Die1;
        public int Die2;
        public int DoublesInARow;
        public bool RollsAgain;
        public bool HasTraded;
        public bool IsTimeUp;

        /// <summary>The tile hosting the festival, or <see cref="None"/>.</summary>
        public int FestivalTile = None;
        public StreetTrade Trade;
        public int HighBid;
        public int HighBidder = None;
        public int Winner = None;
        public StreetWin Win;
    }

    public enum StreetAction
    {
        Roll, PayIsland, UseFerry, Travel, Buy, Build, BuyOut, Skip, Host, GoTo, SellBuilding, SellProperty, SellForMe,
        OfferTrade, AcceptTrade, DeclineTrade, Bid, CloseAuction, TimeUp
    }

    /// <summary>What one player wants to do. A game's moves, in order, replay it.</summary>
    public readonly struct BillionStreetMove
    {
        public BillionStreetMove(int seat, StreetAction action, int value = 0, StreetTrade trade = null)
        {
            Seat = seat;
            Action = action;
            Value = value;
            Trade = trade;
        }

        /// <summary>Who moves. -1 when the host's clock does: closing an auction, or the time cap.</summary>
        public int Seat { get; }
        public StreetAction Action { get; }

        /// <summary>A tile, a number of houses, or a bid.</summary>
        public int Value { get; }
        public StreetTrade Trade { get; }

        public override string ToString() => Seat + " " + Action + " " + Value;
    }

    public enum StreetEventKind
    {
        /// <summary>Amount and Other are the dice.</summary>
        Rolled,
        ThreeDoubles,
        /// <summary>From tile Other to Tile, Amount steps: below 0 is backwards, 0 is straight there.</summary>
        Moved,
        Salary,
        /// <summary>Seat pays Amount to Other, or to the bank.</summary>
        Paid,
        /// <summary>The bank gives Seat Amount.</summary>
        Received,
        Bought,
        /// <summary>Seat takes Tile from Other for Amount.</summary>
        BoughtOut,
        /// <summary>Tile now has Amount buildings.</summary>
        Built,
        /// <summary>Tile sold something for Amount. Other is what is left on it, or -1 when the property itself was sold.</summary>
        Sold,
        /// <summary>Amount is the card.</summary>
        Drew,
        ShieldUsed,
        /// <summary>Seat landed on the free Tile without its price, Amount.</summary>
        CannotAfford,
        WentToIsland,
        StayedOnIsland,
        LeftIsland,
        /// <summary>The festival is at Tile now, or nowhere (-1).</summary>
        Festival,
        Typhoon,
        NoEffect,
        RollAgain,
        MustRaise,
        Bankrupt,
        TradeOffered,
        Traded,
        TradeDeclined,
        AuctionStarted,
        Bid,
        AuctionEnded,
        RoundStarted,
        Won
    }

    /// <summary>One thing that happened, for the table to show.</summary>
    public readonly struct StreetEvent
    {
        public StreetEvent(StreetEventKind kind, int seat, int tile, int amount, int other)
        {
            Kind = kind;
            Seat = seat;
            Tile = tile;
            Amount = amount;
            Other = other;
        }

        public StreetEventKind Kind { get; }
        public int Seat { get; }
        public int Tile { get; }
        public int Amount { get; }
        public int Other { get; }
    }
}
