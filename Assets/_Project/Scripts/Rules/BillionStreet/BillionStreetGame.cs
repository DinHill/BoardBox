using System;
using System.Collections.Generic;

namespace BaseGame.Rules.BillionStreet
{
    /// <summary>
    /// The rules of Billion Street (design doc: Billion Street). It knows nothing about time, bots or the screen.
    /// The same seed and moves always give the same game. What it can answer is in this file; how it plays is in
    /// BillionStreetGame.Play.cs.
    /// </summary>
    public sealed partial class BillionStreetGame
    {
        public const int MaxPlayers = 4;
        public const int MaxHouses = 3;
        private const int None = BillionStreetState.None;
        private const int Bank = BillionStreetState.Bank;
        private const int Landmark = BillionStreetState.Landmark;

        private readonly List<StreetEvent> events = new List<StreetEvent>();
        private readonly List<BillionStreetMove> history = new List<BillionStreetMove>();
        private readonly Dictionary<StreetCardKind, int> amounts = new Dictionary<StreetCardKind, int>();

        public BillionStreetGame(BillionStreetConfig config, int players, ulong seed)
        {
            if (players is < 2 or > MaxPlayers) throw new ArgumentOutOfRangeException(nameof(players));
            Config = config ?? throw new ArgumentNullException(nameof(config));
            Players = players;
            TileCount = config.Tiles.Count;
            State = new BillionStreetState(players, TileCount, new Pcg32(seed));
            foreach (StreetCardLine line in config.Cards)
            {
                amounts[line.Card] = line.Amount;
                for (int i = 0; i < line.Copies; i++) State.Deck.Add(line.Card);
            }
            State.Random.Shuffle(State.Deck);
            State.Turn = State.Random.Next(players);
            for (int i = 0; i < players; i++) State.Cash[(State.Turn + i) % players] = config.StartingMoney + config.LaterSeatMoney * i;
        }

        public BillionStreetConfig Config { get; }
        public BillionStreetState State { get; }
        public int Players { get; }
        public int TileCount { get; }

        /// <summary>What the last move did, in order. Cleared by the next move.</summary>
        public IReadOnlyList<StreetEvent> Events => events;

        /// <summary>Every move so far.</summary>
        public IReadOnlyList<BillionStreetMove> History => history;
        public bool IsOver => State.Step == StreetStep.GameOver;

        /// <summary>The seat that has to decide now. In an auction everybody may bid.</summary>
        public int Decider => State.Step switch
        {
            StreetStep.Raise => State.Debts[0].Seat,
            StreetStep.Trade => State.Trade.To,
            _ => State.Turn
        };

        /// <summary>The tile the active player stands on.</summary>
        public int CurrentTile => State.Position[State.Turn];

        // ---- Money ----

        public int HouseCost(int tile) => Share(Config.Tiles[tile].Price, Config.HouseCostShare);
        public int LandmarkCost(int tile) => Share(Config.Tiles[tile].Price, Config.LandmarkCostShare);

        /// <summary>The normal cost of everything built on a tile.</summary>
        public int BuildingsCost(int tile)
        {
            int level = State.Level[tile];
            return Math.Min(level, MaxHouses) * HouseCost(tile) + (level == Landmark ? LandmarkCost(tile) : 0);
        }

        /// <summary>What landing on a tile costs now, with its group, buildings and the festival. 0 when nobody owns it.</summary>
        public int RentOf(int tile) => RentOf(tile, true);

        public int RentOf(int tile, bool withFestival)
        {
            int owner = State.Owner[tile];
            if (owner == None) return 0;
            StreetTile info = Config.Tiles[tile];
            int level = State.Level[tile];
            int rent = info.IsCity ? CityRent(tile, level) : Config.ResortRents[ResortsOf(owner) - 1];
            if (info.IsCity && level == 0 && OwnsGroup(owner, info.Group)) rent *= Config.GroupMultiplier;
            return withFestival && State.FestivalTile == tile ? rent * Config.FestivalMultiplier : rent;
        }

        /// <summary>The rent of a city with these buildings, before the group and the festival.</summary>
        public int CityRent(int tile, int level) => Share(Config.Tiles[tile].Price, Config.RentShares[level]);

        public int BuyoutPrice(int tile) => Config.BuyoutRate * (Config.Tiles[tile].Price + BuildingsCost(tile));

        /// <summary>What the bank pays for the top building of a tile.</summary>
        public int BuildingSale(int tile) => Share(TopBuildingCost(tile), Config.SellRate);

        /// <summary>What the bank pays for a property with everything on it. Each building is a sale of its own.</summary>
        public int PropertySale(int tile)
        {
            int level = State.Level[tile];
            return Share(Config.Tiles[tile].Price, Config.SellRate) + Math.Min(level, MaxHouses) * Share(HouseCost(tile), Config.SellRate)
                + (level == Landmark ? Share(LandmarkCost(tile), Config.SellRate) : 0);
        }

        /// <summary>What a player would get for selling everything.</summary>
        public int SaleValue(int seat)
        {
            int total = 0;
            for (int tile = 0; tile < TileCount; tile++)
            {
                if (State.Owner[tile] == seat) total += PropertySale(tile);
            }
            return total;
        }

        /// <summary>Cash, properties at their price, and buildings at their normal cost.</summary>
        public int Assets(int seat)
        {
            int total = State.Cash[seat];
            for (int tile = 0; tile < TileCount; tile++)
            {
                if (State.Owner[tile] == seat) total += Config.Tiles[tile].Price + BuildingsCost(tile);
            }
            return total;
        }

        public int TaxOf(int seat) => Round(Assets(seat) * (double)Config.TaxRate / Config.TaxRounding) * Config.TaxRounding;

        // ---- Owning ----

        public int ResortsOf(int seat) => CountOwned(seat, tile => tile.Kind == StreetTileKind.Resort);

        public bool OwnsAnything(int seat) => Array.IndexOf(State.Owner, seat) >= 0;

        public bool OwnsGroup(int seat, int group) => OwnsAll(seat, tile => Config.Tiles[tile].Group == group && Config.Tiles[tile].IsCity);

        /// <summary>True when a player owns every property on a side of the board, 0 to 3.</summary>
        public bool OwnsSide(int seat, int side) => OwnsAll(seat, tile => SideOf(tile) == side);

        public int SideOf(int tile) => tile / (TileCount / 4);

        /// <summary>True when this tile is all a player is missing from its group or its side.</summary>
        public bool Completes(int seat, int tile)
        {
            int owner = State.Owner[tile];
            State.Owner[tile] = seat;
            bool completes = OwnsSide(seat, SideOf(tile)) || (Config.Tiles[tile].IsCity && OwnsGroup(seat, Config.Tiles[tile].Group));
            State.Owner[tile] = owner;
            return completes;
        }

        // ---- The end ----

        public int PlayersLeft => Players - State.OutOrder.Count;

        /// <summary>A player's place: 1 is first. Equal assets and cash share a place.</summary>
        public int PlaceOf(int seat)
        {
            int place = 1;
            for (int other = 0; other < Players; other++)
            {
                if (other != seat && IsAhead(other, seat)) place++;
            }
            return place;
        }

        private bool IsAhead(int seat, int other)
        {
            if (seat == State.Winner || other == State.Winner) return seat == State.Winner;
            if (State.IsOut[seat] || State.IsOut[other])
                return !State.IsOut[seat] || (State.IsOut[other] && State.OutOrder.IndexOf(seat) > State.OutOrder.IndexOf(other));
            int assets = Assets(seat);
            int others = Assets(other);
            return assets != others ? assets > others : State.Cash[seat] > State.Cash[other];
        }

        // ---- What is allowed ----

        public bool IsLegal(BillionStreetMove move)
        {
            BillionStreetState s = State;
            if (IsOver) return false;
            int seat = move.Seat;
            switch (move.Action)
            {
                case StreetAction.TimeUp: return seat == None && !s.IsTimeUp;
                case StreetAction.CloseAuction: return seat == None && s.Step == StreetStep.Auction;
                case StreetAction.Bid:
                    return s.Step == StreetStep.Auction && seat >= 0 && seat < Players && !s.IsOut[seat] && seat != s.HighBidder
                        && move.Value >= s.HighBid + Config.BidStep && move.Value % Config.BidStep == 0 && move.Value <= s.Cash[seat];
            }
            if (seat != Decider) return false;
            int tile = CurrentTile;
            int cash = s.Cash[seat];
            return move.Action switch
            {
                StreetAction.Roll => s.Step == StreetStep.Roll,
                StreetAction.PayIsland => s.Step == StreetStep.Roll && s.IsOnIsland[seat] && cash >= Config.IslandFee,
                StreetAction.UseFerry => s.Step == StreetStep.Roll && s.IsOnIsland[seat] && s.Kept[seat].Contains(StreetCardKind.FreeFerry),
                StreetAction.Travel => s.Step == StreetStep.Roll && s.CanTravel[seat] && cash >= Config.TravelFee && IsOtherTile(move.Value),
                StreetAction.Buy => s.Step == StreetStep.Buy && move.Value >= 0 && move.Value <= (Config.Tiles[tile].IsCity ? MaxHouses : 0)
                    && cash >= Config.Tiles[tile].Price + move.Value * HouseCost(tile),
                StreetAction.Build => s.Step == StreetStep.Build && move.Value >= 1 && move.Value <= MostBuildings(seat),
                StreetAction.BuyOut => s.Step == StreetStep.BuyOut,
                StreetAction.Skip => s.Step is StreetStep.Buy or StreetStep.Build or StreetStep.BuyOut,
                StreetAction.Host => s.Step == StreetStep.Festival && IsTile(move.Value) && s.Owner[move.Value] == seat,
                StreetAction.GoTo => s.Step == StreetStep.FreeTicket && IsOtherTile(move.Value),
                StreetAction.SellBuilding => s.Step == StreetStep.Raise && IsTile(move.Value) && s.Owner[move.Value] == seat && s.Level[move.Value] > 0,
                StreetAction.SellProperty => s.Step == StreetStep.Raise && IsTile(move.Value) && s.Owner[move.Value] == seat,
                StreetAction.SellForMe => s.Step == StreetStep.Raise,
                StreetAction.OfferTrade => s.Step == StreetStep.Roll && Config.HasTrading && !s.HasTraded && IsFair(move.Trade),
                StreetAction.AcceptTrade => s.Step == StreetStep.Trade && IsFair(s.Trade),
                StreetAction.DeclineTrade => s.Step == StreetStep.Trade,
                _ => false
            };
        }

        /// <summary>How many buildings the active player can add to the city they stand on now. A landmark counts as one.</summary>
        public int MostBuildings(int seat)
        {
            int tile = CurrentTile;
            int level = State.Level[tile];
            if (level == Landmark) return 0;
            if (level == MaxHouses) return State.Cash[seat] >= LandmarkCost(tile) ? 1 : 0;
            return Math.Min(MaxHouses - level, State.Cash[seat] / HouseCost(tile));
        }

        private bool IsTile(int tile) => tile >= 0 && tile < TileCount;

        private bool IsOtherTile(int tile) => IsTile(tile) && tile != CurrentTile;

        private bool IsFair(StreetTrade trade)
        {
            if (trade == null || trade.To < 0 || trade.To >= Players || trade.To == State.Turn || State.IsOut[trade.To]) return false;
            if (trade.GivesCash < 0 || trade.WantsCash < 0 || trade.GivesCash > State.Cash[State.Turn] || trade.WantsCash > State.Cash[trade.To]) return false;
            if (trade.Gives.Length + trade.Wants.Length == 0) return false;
            return CanTrade(State.Turn, trade.Gives) && CanTrade(trade.To, trade.Wants);
        }

        private bool CanTrade(int seat, int[] tiles)
        {
            for (int i = 0; i < tiles.Length; i++)
            {
                if (!IsTile(tiles[i]) || State.Owner[tiles[i]] != seat || State.Level[tiles[i]] > 0 || Array.IndexOf(tiles, tiles[i]) != i) return false;
            }
            return true;
        }

        private int CountOwned(int seat, Func<StreetTile, bool> counts)
        {
            int count = 0;
            for (int tile = 0; tile < TileCount; tile++)
            {
                if (State.Owner[tile] == seat && counts(Config.Tiles[tile])) count++;
            }
            return count;
        }

        private bool OwnsAll(int seat, Func<int, bool> isWanted)
        {
            for (int tile = 0; tile < TileCount; tile++)
            {
                if (Config.Tiles[tile].IsProperty && isWanted(tile) && State.Owner[tile] != seat) return false;
            }
            return true;
        }

        private int TopBuildingCost(int tile) => State.Level[tile] switch
        {
            0 => 0,
            Landmark => LandmarkCost(tile),
            _ => HouseCost(tile)
        };

        // Halves go up, everywhere in the game.
        private static int Share(int amount, float share) => Round(amount * (double)share);
        private static int Round(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);
    }
}
