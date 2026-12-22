using BaseGame.Rules.BillionStreet;
using UnityEngine;

namespace BaseGame.Data
{
    /// <summary>The board, cards and numbers of Billion Street (balance sheet: the Street tabs). The asset is ScriptableObjects/BillionStreetRules.</summary>
    [CreateAssetMenu(menuName = "BaseGame/Billion Street Rules")]
    public sealed class BillionStreetRules : ScriptableObject
    {
        [Header("Money")]
        [SerializeField, Min(0)] private int startingMoney = 2000;
        [Tooltip("Extra starting coins for every place later in the turn order.")]
        [SerializeField, Min(0)] private int laterSeatMoney = 100;
        [SerializeField, Min(0)] private int salary = 200;

        [Header("Cities and resorts")]
        [Tooltip("Rent as a share of the price: land, 1, 2 and 3 houses, landmark.")]
        [SerializeField] private float[] rentShares = { 0.1f, 0.4f, 1f, 2f, 3.5f };
        [Tooltip("Rent by the number of resorts the owner has.")]
        [SerializeField] private int[] resortRents = { 50, 100, 200, 400 };
        [Tooltip("Land-only rent when the owner has the whole group.")]
        [SerializeField, Min(1)] private int groupMultiplier = 2;
        [SerializeField, Min(1)] private int festivalMultiplier = 2;
        [SerializeField, Min(0.01f)] private float houseCostShare = 0.5f;
        [SerializeField, Min(0.01f)] private float landmarkCostShare = 1f;
        [SerializeField, Range(0f, 1f)] private float sellRate = 0.5f;
        [SerializeField, Min(1)] private int buyoutRate = 2;

        [Header("Corners and tax")]
        [SerializeField, Min(1)] private int islandTurns = 3;
        [SerializeField, Min(0)] private int islandFee = 100;
        [SerializeField, Min(2)] private int doublesToIsland = 3;
        [SerializeField, Min(0)] private int travelFee = 100;
        [SerializeField, Range(0f, 1f)] private float taxRate = 0.1f;

        [Header("Presets")]
        [SerializeField, Min(1)] private int quickRounds = 20;
        [SerializeField, Min(1)] private int classicRounds = 30;
        [SerializeField, Min(1f)] private float classicMinutes = 25f;
        [SerializeField] private bool hasBuyout = true;

        [Header("Bots")]
        [SerializeField, Min(0)] private int botReserve = 300;
        [Tooltip("Cash a bot keeps on top of its reserve when it buys a city from another player.")]
        [SerializeField, Min(0)] private int botBuyoutExtra = 200;

        [Header("Board and cards")]
        [SerializeField] private StreetTile[] tiles = BillionStreetConfig.StandardTiles();
        [SerializeField] private StreetCardLine[] cards = BillionStreetConfig.StandardCards();

        /// <summary>The numbers for a new game. The room's options come on top.</summary>
        public BillionStreetConfig ToConfig(bool isClassic) => new BillionStreetConfig
        {
            Tiles = tiles,
            Cards = cards,
            StartingMoney = startingMoney,
            LaterSeatMoney = laterSeatMoney,
            Salary = salary,
            RentShares = rentShares,
            ResortRents = resortRents,
            GroupMultiplier = groupMultiplier,
            FestivalMultiplier = festivalMultiplier,
            HouseCostShare = houseCostShare,
            LandmarkCostShare = landmarkCostShare,
            SellRate = sellRate,
            BuyoutRate = buyoutRate,
            IslandTurns = islandTurns,
            IslandFee = islandFee,
            DoublesToIsland = doublesToIsland,
            TravelFee = travelFee,
            TaxRate = taxRate,
            BotReserve = botReserve,
            BotBuyoutExtra = botBuyoutExtra,
            HasBuyout = hasBuyout,
            RoundCap = isClassic ? classicRounds : quickRounds,
            TimeCap = isClassic ? classicMinutes * 60f : 0f,
            HasTrading = isClassic
        };
    }
}
