using System;
using System.Globalization;
using BaseGame.Rules.BillionStreet;

namespace BaseGame.UI
{
    /// <summary>Player-facing text of Billion Street that code sets. See <see cref="UiText"/>.</summary>
    public static class StreetText
    {
        public const string PickTile = "Pick a tile";
        public const string PickHost = "Pick the host";
        public const string UseFerry = "Use ferry";
        public const string Back = "Back";
        public const string Skip = "Skip";
        public const string Close = "Close";
        public const string Go = "Go";
        public const string Host = "Host";
        public const string SellForMe = "Sell for me";
        public const string Out = "Out";
        public const string Island = "On the island";
        public const string LastRound = "Last round!";
        public const string TimeCapOver = "Time's up. This is the last round";
        public const string SpareTime = "Your turn's time is over. Now your spare time runs";
        public const string BankruptTitle = "You're bankrupt";
        public const string KeepWatching = "Keep watching";
        public const string Bankrupt = "Bankrupt";
        public const string NoHouse = "None";
        public const string Houses = "Houses";

        /// <summary>What there is to do on the island.</summary>
        /// <param name="attempt">The number of this roll, from 1.</param>
        public static string IslandTry(int attempt, int most) => "Roll doubles to leave. Try " + attempt + " of " + most;
        public static string BankruptText(int amount, string creditor) =>
            "You owed " + creditor + " " + Coins(amount) + " coins, more than everything you had left.";

        /// <summary>A name in the middle of a sentence. Creditor -1 is the bank.</summary>
        public static string Mid(int seat, Func<int, string> nameOf) => seat < 0 ? "the bank" : nameOf(seat) == "You" ? "you" : nameOf(seat);

        public static string Coins(int amount) => amount.ToString("N0", CultureInfo.InvariantCulture);
        public static string Change(int amount) => (amount >= 0 ? "+" : "-") + Coins(Math.Abs(amount));
        public static string Pay(int amount) => "Pay " + Coins(amount);
        public static string Travel(int fee) => "Travel: " + Coins(fee);
        public static string Raise(int missing) => "Raise " + Coins(missing);
        public static string Total(int assets, int cards) => "Total " + Coins(assets) + (cards == 0 ? string.Empty : cards == 1 ? ", 1 card" : ", " + cards + " cards");
        public static string Round(int round, int cap) => "Round " + round + " of " + cap;
        public static string Clock(float seconds) => (int)(seconds / 60f) + ":" + ((int)seconds % 60).ToString("00");

        public static string BuyTitle(string tile) => "Buy " + tile + "?";
        public static string Buy(int cost) => "Buy: " + Coins(cost);
        public static string BuildTitle(string tile, bool isLandmark) => isLandmark ? "Build the landmark of " + tile + "?" : "Build in " + tile + "?";
        public static string Build(int cost) => "Build: " + Coins(cost);
        public static string BuyOutTitle(string tile, string owner) => "Buy " + tile + " from " + owner + "?";
        public static string YouHave(int cash) => "You have " + Coins(cash) + " coins";
        public static string GoTitle(string tile) => "Go to " + tile + "?";
        public static string HostTitle(string tile) => "Host the festival in " + tile + "?";
        public static string HostHint(int rent) => "The rent becomes " + Coins(rent);
        public static string SellTitle(string tile) => "Sell in " + tile + "?";
        public static string SellBuilding(bool isLandmark, int amount) => (isLandmark ? "Landmark: " : "House: ") + Change(amount);
        public static string SellAll(int amount) => "Everything: " + Change(amount);
        public static string Short(int missing) => "You still need " + Coins(missing) + " coins";

        /// <summary>One line under a tile's name in its card.</summary>
        public static string TileLine(BillionStreetGame game, int tile, Func<int, string> nameOf)
        {
            StreetTile info = game.Config.Tiles[tile];
            BillionStreetConfig config = game.Config;
            int owner = game.State.Owner[tile];
            switch (info.Kind)
            {
                case StreetTileKind.City:
                case StreetTileKind.Resort:
                    return owner == BillionStreetState.None
                        ? "Free. Price " + Coins(info.Price)
                        : "Owned by " + nameOf(owner) + ". Rent now " + Coins(game.RentOf(tile)) + (game.State.FestivalTile == tile ? ", festival" : string.Empty);
                case StreetTileKind.Start: return "Pass it or land on it: +" + Coins(config.Salary);
                case StreetTileKind.Chance: return "Draw a card and do what it says";
                case StreetTileKind.Tax: return "Pay " + (int)Math.Round(config.TaxRate * 100f) + "% of everything you own";
                case StreetTileKind.Island: return "Stay until you roll doubles or pay " + Coins(config.IslandFee) + ", at most " + config.IslandTurns + " turns";
                case StreetTileKind.Festival: return "Pick one of your properties: its rent doubles";
                default: return "Next turn, go to any tile for " + Coins(config.TravelFee);
            }
        }

        public static (string Name, string Text) Card(StreetCardKind card, BillionStreetConfig config)
        {
            int amount = 0;
            foreach (StreetCardLine line in config.Cards)
            {
                if (line.Card == card) amount = line.Amount;
            }
            return card switch
            {
                StreetCardKind.LuckyMoney => ("Lucky money", "Receive " + amount),
                StreetCardKind.StreetFood => ("Street food tour", "Pay " + amount),
                StreetCardKind.Birthday => ("Birthday", "Everyone pays you " + amount),
                StreetCardKind.BackToStart => ("Back to Start", "Move to Start and collect " + config.Salary),
                StreetCardKind.Storm => ("Storm warning", "Go to the Deserted Island"),
                StreetCardKind.FreeFerry => ("Free ferry", "Keep it to leave the island for free"),
                StreetCardKind.FreeTicket => ("Free ticket", "Move to any tile"),
                StreetCardKind.HostFestival => ("Host the festival", "Move the festival to one of your properties"),
                StreetCardKind.Typhoon => ("Typhoon", "Your most built city loses a house"),
                StreetCardKind.Repairs => ("Repairs", "Pay " + amount + " per house, a landmark counts as 4"),
                StreetCardKind.RentShield => ("Rent shield", "Keep it: your next rent is free"),
                StreetCardKind.StepBack => ("Step back", "Move back " + amount + " tiles"),
                _ => ("Tax inspection", "Pay " + (int)Math.Round(config.TaxRate * 100f) + "% of everything you own")
            };
        }

        /// <summary>What the middle of the board says about something that happened, or null for nothing.</summary>
        public static string Line(StreetEvent happened, BillionStreetConfig config, Func<int, string> nameOf)
        {
            string name = happened.Seat >= 0 ? nameOf(happened.Seat) : string.Empty;
            string tile = happened.Tile >= 0 ? config.Tiles[happened.Tile].Name : string.Empty;
            string coins = Coins(happened.Amount);
            return happened.Kind switch
            {
                StreetEventKind.TradeOffered => name + " offered a trade to " + Mid(happened.Other, nameOf),
                StreetEventKind.Traded => "Trade complete",
                StreetEventKind.TradeDeclined => name + " declined the trade",
                StreetEventKind.AuctionEnded => happened.Seat < 0 ? "No bids for " + tile : name + " won " + tile + " for " + coins,
                StreetEventKind.Rolled => name + " rolled " + (happened.Amount + happened.Other),
                StreetEventKind.Drew => name + " drew a card",
                StreetEventKind.ThreeDoubles => "Three doubles in a row!",
                StreetEventKind.Salary => name + " collected " + coins,
                StreetEventKind.Paid => name + " paid " + (happened.Other >= 0 ? Mid(happened.Other, nameOf) + " " : string.Empty) + coins + PaidFor(happened, config),
                StreetEventKind.CannotAfford => name + " can't afford " + tile,
                StreetEventKind.Received => name + " received " + coins,
                StreetEventKind.Bought => name + " bought " + tile,
                StreetEventKind.BoughtOut => name + " bought " + tile + " from " + Mid(happened.Other, nameOf),
                StreetEventKind.Built => happened.Amount == BillionStreetState.Landmark ? name + " built the landmark of " + tile : name + " built in " + tile,
                StreetEventKind.Sold => name + " sold " + (happened.Other >= 0 ? "a building in " : string.Empty) + tile,
                StreetEventKind.ShieldUsed => name + " used a rent shield: no rent",
                StreetEventKind.WentToIsland => name + " went to the island",
                StreetEventKind.StayedOnIsland => happened.Amount >= config.IslandTurns ? "No doubles: " + Mid(happened.Seat, nameOf) + " must pay to leave" : name + " stayed on the island",
                StreetEventKind.LeftIsland => name + " left the island",
                StreetEventKind.Festival => happened.Tile >= 0 ? "Festival in " + tile + "!" : "The festival is over",
                StreetEventKind.Typhoon => "A typhoon hit " + tile,
                StreetEventKind.NoEffect => "Nothing happened",
                StreetEventKind.RollAgain => "Doubles: roll again!",
                StreetEventKind.MustRaise => name + " must sell something to pay " + coins,
                StreetEventKind.Bankrupt => name + " couldn't pay " + Mid(happened.Other, nameOf) + " and went bankrupt",
                StreetEventKind.RoundStarted when happened.Amount == config.RoundCap => LastRound,
                _ => null
            };
        }

        private static string PaidFor(StreetEvent happened, BillionStreetConfig config)
        {
            if (happened.Tile < 0) return string.Empty;
            StreetTile tile = config.Tiles[happened.Tile];
            return tile.Kind switch
            {
                StreetTileKind.City or StreetTileKind.Resort => " for " + tile.Name,
                StreetTileKind.Tax => " tax",
                StreetTileKind.Island => " to leave the island",
                StreetTileKind.Travel => " to travel",
                _ => string.Empty
            };
        }

        /// <summary>A player's line in the results.</summary>
        public static string Result(BillionStreetGame game, int seat)
        {
            if (game.State.IsOut[seat]) return Bankrupt;
            StreetWin win = seat == game.State.Winner ? game.State.Win : StreetWin.None;
            return win switch
            {
                StreetWin.Side => "Owns a whole side",
                StreetWin.Groups => "Owns " + game.Config.GroupsToWin + " groups",
                StreetWin.Resorts => "Owns all resorts",
                _ => Coins(game.Assets(seat)) + " in total"
            };
        }
    }
}
