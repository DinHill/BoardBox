using System;
using System.Collections.Generic;

namespace BaseGame.Rules.BillionStreet
{
    public enum StreetTileKind { Start, City, Resort, Chance, Tax, Island, Festival, Travel }

    /// <summary>One tile of the board.</summary>
    [Serializable]
    public struct StreetTile
    {
        public string Name;
        public StreetTileKind Kind;

        /// <summary>The colour group of a city, from 0. -1 for every other tile.</summary>
        public int Group;
        public int Price;

        public StreetTile(string name, StreetTileKind kind, int group = -1, int price = 0)
        {
            Name = name;
            Kind = kind;
            Group = group;
            Price = price;
        }

        public bool IsCity => Kind == StreetTileKind.City;
        public bool IsProperty => Kind is StreetTileKind.City or StreetTileKind.Resort;
    }

    public enum StreetCardKind
    {
        LuckyMoney, StreetFood, Birthday, BackToStart, Storm, FreeFerry, FreeTicket, HostFestival, Typhoon, Repairs, RentShield, StepBack, TaxInspection
    }

    /// <summary>One kind of Chance card and how many the deck has.</summary>
    [Serializable]
    public struct StreetCardLine
    {
        public StreetCardKind Card;

        /// <summary>Coins, or the number of tiles for Step back. 0 when the card needs no number.</summary>
        public int Amount;
        public int Copies;

        public StreetCardLine(StreetCardKind card, int copies, int amount = 0)
        {
            Card = card;
            Copies = copies;
            Amount = amount;
        }
    }

    /// <summary>The numbers and options of one game (design doc: Billion Street, balance sheet: the Street tabs).</summary>
    public sealed class BillionStreetConfig
    {
        public IReadOnlyList<StreetTile> Tiles = StandardTiles();
        public IReadOnlyList<StreetCardLine> Cards = StandardCards();

        public int StartingMoney = 2000;

        /// <summary>Extra starting coins for every place later in the turn order.</summary>
        public int LaterSeatMoney = 100;
        public int Salary = 200;

        /// <summary>Rent as a share of the price: land, 1, 2 and 3 houses, landmark.</summary>
        public IReadOnlyList<float> RentShares = new[] { 0.1f, 0.4f, 1f, 2f, 3.5f };

        /// <summary>Rent by the number of resorts the owner has, from 1.</summary>
        public IReadOnlyList<int> ResortRents = new[] { 50, 100, 200, 400 };
        public int GroupMultiplier = 2;
        public int FestivalMultiplier = 2;
        public float HouseCostShare = 0.5f;
        public float LandmarkCostShare = 1f;
        public float SellRate = 0.5f;
        public int BuyoutRate = 2;
        public int IslandTurns = 3;
        public int IslandFee = 100;
        public int DoublesToIsland = 3;
        public int TravelFee = 100;
        public float TaxRate = 0.1f;
        public int TaxRounding = 10;
        public int GroupsToWin = 3;
        public int BotReserve = 300;

        /// <summary>Cash a bot keeps on top of its reserve when it buys a city from another player.</summary>
        public int BotBuyoutExtra = 200;

        public int RoundCap = 20;

        /// <summary>The game ends with the round in which this many seconds have passed. 0 for no limit.</summary>
        public float TimeCap;
        public bool HasBuyout = true;
        public bool HasTrading;
        public bool HasAuctions;
        public int BidStep = 10;
        public bool WinBySide = true;
        public bool WinByGroups = true;
        public bool WinByResorts = true;

        public static StreetTile[] StandardTiles()
        {
            StreetTile City(string name, int group, int price) => new StreetTile(name, StreetTileKind.City, group, price);
            StreetTile Resort(string name) => new StreetTile(name, StreetTileKind.Resort, -1, 200);
            StreetTile Special(string name, StreetTileKind kind) => new StreetTile(name, kind);
            return new[]
            {
                Special("Start", StreetTileKind.Start), City("Ha Giang", 0, 60), City("Cao Bang", 0, 70), Special("Chance", StreetTileKind.Chance),
                City("Ninh Binh", 1, 100), Resort("Ha Long Bay"), City("Nam Dinh", 1, 100), City("Hai Phong", 1, 120),
                Special("Deserted Island", StreetTileKind.Island), City("Thanh Hoa", 2, 140), City("Vinh", 2, 150), Special("Asset Tax", StreetTileKind.Tax),
                City("Quang Ngai", 3, 180), Resort("Hoi An"), City("Hue", 3, 180), City("Da Nang", 3, 200),
                Special("Lunar New Year Festival", StreetTileKind.Festival), City("Quy Nhon", 4, 220), City("Nha Trang", 4, 240), Special("Chance", StreetTileKind.Chance),
                City("Buon Ma Thuot", 5, 260), Resort("Sa Pa"), City("Pleiku", 5, 260), City("Da Lat", 5, 280),
                Special("Travel", StreetTileKind.Travel), City("Can Tho", 6, 300), City("Bien Hoa", 6, 300), Special("Chance", StreetTileKind.Chance),
                City("Vung Tau", 6, 320), Resort("Phu Quoc"), City("Hanoi", 7, 380), City("Saigon", 7, 400)
            };
        }

        public static StreetCardLine[] StandardCards() => new[]
        {
            new StreetCardLine(StreetCardKind.LuckyMoney, 2, 150), new StreetCardLine(StreetCardKind.StreetFood, 2, 50),
            new StreetCardLine(StreetCardKind.Birthday, 1, 50), new StreetCardLine(StreetCardKind.BackToStart, 1),
            new StreetCardLine(StreetCardKind.Storm, 1), new StreetCardLine(StreetCardKind.FreeFerry, 1),
            new StreetCardLine(StreetCardKind.FreeTicket, 1), new StreetCardLine(StreetCardKind.HostFestival, 1),
            new StreetCardLine(StreetCardKind.Typhoon, 1), new StreetCardLine(StreetCardKind.Repairs, 1, 25),
            new StreetCardLine(StreetCardKind.RentShield, 1), new StreetCardLine(StreetCardKind.StepBack, 1, 3),
            new StreetCardLine(StreetCardKind.TaxInspection, 1)
        };
    }
}
