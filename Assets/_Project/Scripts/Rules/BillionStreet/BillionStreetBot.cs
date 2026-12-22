using System;

namespace BaseGame.Rules.BillionStreet
{
    /// <summary>The computer player and the safe moves (design doc: Billion Street, Bots, and Timers and safe moves).</summary>
    public static class BillionStreetBot
    {
        private const int None = BillionStreetState.None;

        /// <summary>The move a bot makes when it has to decide.</summary>
        public static BillionStreetMove Choose(BillionStreetGame game, int seat)
        {
            BillionStreetState s = game.State;
            BillionStreetConfig config = game.Config;
            switch (s.Step)
            {
                case StreetStep.Roll: return StartTurn(game, seat);
                case StreetStep.Buy:
                    int afterPrice = Spare(game, seat) - config.Tiles[game.CurrentTile].Price;
                    if (afterPrice < 0) return Skip(seat);
                    int houses = config.Tiles[game.CurrentTile].IsCity ? Math.Min(BillionStreetGame.MaxHouses, afterPrice / game.HouseCost(game.CurrentTile)) : 0;
                    return new BillionStreetMove(seat, StreetAction.Buy, houses);
                case StreetStep.Build:
                    int count = CountToBuild(game, seat);
                    return count > 0 ? new BillionStreetMove(seat, StreetAction.Build, count) : Skip(seat);
                case StreetStep.BuyOut:
                    bool canSpare = Spare(game, seat) - config.BotBuyoutExtra >= game.BuyoutPrice(game.CurrentTile);
                    return canSpare && game.Completes(seat, game.CurrentTile) ? new BillionStreetMove(seat, StreetAction.BuyOut) : Skip(seat);
                case StreetStep.FreeTicket:
                    int target = PickTile(game, seat, 0);
                    // Start always pays. A ticket drawn on a Chance tile is never drawn on Start itself.
                    return new BillionStreetMove(seat, StreetAction.GoTo, target == None ? 0 : target);
                default: return SafeMove(game, seat);
            }
        }

        /// <summary>What the game does for a player whose time is up.</summary>
        public static BillionStreetMove SafeMove(BillionStreetGame game, int seat) => game.State.Step switch
        {
            StreetStep.Roll => new BillionStreetMove(seat, StreetAction.Roll),
            StreetStep.Festival => new BillionStreetMove(seat, StreetAction.Host, BestHost(game, seat)),
            StreetStep.FreeTicket => new BillionStreetMove(seat, StreetAction.GoTo, 0),
            StreetStep.Raise => new BillionStreetMove(seat, StreetAction.SellForMe),
            StreetStep.Trade => new BillionStreetMove(seat, StreetAction.DeclineTrade),
            StreetStep.Auction => new BillionStreetMove(None, StreetAction.CloseAuction),
            _ => Skip(seat)
        };

        /// <summary>The player's property with the highest rent before the festival. Ties go to the last one on the board.</summary>
        public static int BestHost(BillionStreetGame game, int seat)
        {
            int best = None;
            for (int tile = 0; tile < game.TileCount; tile++)
            {
                if (game.State.Owner[tile] == seat && (best == None || game.RentOf(tile, false) >= game.RentOf(best, false))) best = tile;
            }
            return best;
        }

        private static BillionStreetMove StartTurn(BillionStreetGame game, int seat)
        {
            BillionStreetState s = game.State;
            var ferry = new BillionStreetMove(seat, StreetAction.UseFerry);
            if (game.IsLegal(ferry)) return ferry;
            var pay = new BillionStreetMove(seat, StreetAction.PayIsland);
            if (s.IslandRolls[seat] >= game.Config.IslandTurns - 1 && game.IsLegal(pay)) return pay;
            if (s.CanTravel[seat])
            {
                var travel = new BillionStreetMove(seat, StreetAction.Travel, PickTile(game, seat, game.Config.TravelFee));
                if (game.IsLegal(travel)) return travel;
            }
            return new BillionStreetMove(seat, StreetAction.Roll);
        }

        // The best free city it can afford, or else the best of its own to build on. -1 when nothing fits.
        private static int PickTile(BillionStreetGame game, int seat, int fee)
        {
            int spare = Spare(game, seat) - fee;
            int best = None;
            int bestScore = 0;
            for (int tile = 0; tile < game.TileCount; tile++)
            {
                StreetTile info = game.Config.Tiles[tile];
                if (!info.IsCity || tile == game.CurrentTile) continue;
                int score = 0;
                if (game.State.Owner[tile] == None)
                {
                    if (spare >= info.Price) score = (game.Completes(seat, tile) ? 40000 : 30000) + info.Price;
                }
                else if (game.State.Owner[tile] == seat && game.State.Level[tile] < BillionStreetState.Landmark)
                {
                    bool isLandmark = game.State.Level[tile] == BillionStreetGame.MaxHouses;
                    if (spare >= (isLandmark ? game.LandmarkCost(tile) : game.HouseCost(tile))) score = (isLandmark ? 20000 : 10000) + info.Price;
                }
                if (score <= bestScore) continue;
                best = tile;
                bestScore = score;
            }
            return best;
        }

        private static int CountToBuild(BillionStreetGame game, int seat)
        {
            int tile = game.CurrentTile;
            int level = game.State.Level[tile];
            if (level == BillionStreetGame.MaxHouses) return Spare(game, seat) >= game.LandmarkCost(tile) ? 1 : 0;
            return Math.Min(BillionStreetGame.MaxHouses - level, Math.Max(0, Spare(game, seat)) / game.HouseCost(tile));
        }

        // The cash a bot is willing to spend.
        private static int Spare(BillionStreetGame game, int seat) => game.State.Cash[seat] - game.Config.BotReserve;

        private static BillionStreetMove Skip(int seat) => new BillionStreetMove(seat, StreetAction.Skip);
    }
}
