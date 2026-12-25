using UnityEngine;

namespace BaseGame.Data
{
    /// <summary>How fast turns run. The host picks it in the room.</summary>
    public enum TurnSpeed { Relaxed, Normal, Fast, Off }

    /// <summary>
    /// How long every decision may take, in seconds at Normal speed, and how long bots think
    /// (balance sheet: General). The asset is ScriptableObjects/MatchTiming.
    /// </summary>
    [CreateAssetMenu(menuName = "BaseGame/Match Timing")]
    public sealed class MatchTiming : ScriptableObject
    {
        [Header("Turn speeds")]
        [SerializeField, Min(0.1f)] private float relaxed = 1.5f;
        [SerializeField, Min(0.1f)] private float fast = 0.5f;

        [Header("Bots")]
        [SerializeField, Min(0f)] private float botShortest = 1f;
        [SerializeField, Min(0f)] private float botLongest = 2f;

        [Header("Turn timers switched off, with friends")]
        [Tooltip("Somebody who does nothing for this long gets the safe move, and a bot plays for them until they are back.")]
        [SerializeField, Min(150f)] private float idleWait = 180f;
        [Tooltip("The timer shows for the last part of that.")]
        [SerializeField, Min(1f)] private float idleWarning = 30f;

        [Header("Last Card")]
        [SerializeField, Min(1f)] private float cardTurn = 20f;
        [SerializeField, Min(1f)] private float cardColour = 10f;
        [SerializeField, Min(1f)] private float cardChallenge = 8f;
        [Tooltip("Bots leave people this long before they catch someone who did not call.")]
        [SerializeField, Min(0f)] private float cardCatch = 2f;
        [Tooltip("A bot waits this long before its turn while someone can be caught.")]
        [SerializeField, Min(0f)] private float cardCatchWindow = 3f;
        [Tooltip("A penalty you cannot answer is drawn for you after this.")]
        [SerializeField, Min(0f)] private float cardForced = 1.2f;
        [Tooltip("The scoreboard between two rounds of a points race.")]
        [SerializeField, Min(1f)] private float cardScores = 5f;

        [Header("Home Stretch")]
        [Tooltip("One roll and its move together.")]
        [SerializeField, Min(1f)] private float horseTurn = 15f;
        [Tooltip("The only possible move is made after this.")]
        [SerializeField, Min(0f)] private float horseAuto = 0.6f;

        [Header("Billion Street")]
        [Tooltip("One whole turn.")]
        [SerializeField, Min(1f)] private float streetTurn = 30f;
        [Tooltip("Used when a turn's time is over, once per player and game.")]
        [SerializeField, Min(0f)] private float streetReserve = 60f;
        [SerializeField, Min(1f)] private float streetAuction = 10f;
        [SerializeField, Min(1f)] private float streetTrade = 30f;

        [Header("Five in a Row")]
        [Tooltip("One mark.")]
        [SerializeField, Min(1f)] private float rowTurn = 20f;
        [Tooltip("The finished paper stays in view this long before the next game.")]
        [SerializeField, Min(0f)] private float rowPause = 3f;
        [Tooltip("Bots think this much of their usual time while no person plays.")]
        [SerializeField, Range(0.1f, 1f)] private float rowWatch = 0.4f;

        [Header("Short Fuse")]
        [SerializeField, Min(1f)] private float fuseTurn = 20f;
        [Tooltip("How long anyone can say No Way. The same at every turn speed.")]
        [SerializeField, Min(1f)] private float fuseWindow = 3f;
        [Tooltip("Giving a card, or hiding a Firecracker.")]
        [SerializeField, Min(1f)] private float fuseChoice = 12f;

        [Header("Full Moon practice (web/src/village.ts has the times of real games)")]
        [Tooltip("Looking at your role.")]
        [SerializeField, Min(1f)] private float moonRoles = 8f;
        [SerializeField, Min(1f)] private float moonNight = 30f;
        [Tooltip("A night in which you have nothing to do.")]
        [SerializeField, Min(1f)] private float moonShortNight = 7f;
        [Tooltip("The rest of the night after you did your part.")]
        [SerializeField, Min(1f)] private float moonAfterPick = 4f;
        [SerializeField, Min(1f)] private float moonVote = 30f;
        [Tooltip("The morning, and the result of a vote.")]
        [SerializeField, Min(1f)] private float moonNews = 6f;
        [Tooltip("The rest of a talk or vote after everyone is done.")]
        [SerializeField, Min(0.1f)] private float moonAllIn = 1.5f;
        [SerializeField, Min(0.1f)] private float moonBotShortest = 1.5f;
        [SerializeField, Min(0.1f)] private float moonBotLongest = 6f;

        public float BotShortest => botShortest;
        public float BotLongest => botLongest;
        public float IdleWait => idleWait;
        public float IdleWarning => idleWarning;
        public float CardTurn => cardTurn;
        public float CardColour => cardColour;
        public float CardChallenge => cardChallenge;
        public float CardCatch => cardCatch;
        public float CardCatchWindow => cardCatchWindow;
        public float CardForced => cardForced;
        public float CardScores => cardScores;
        public float HorseTurn => horseTurn;
        public float HorseAuto => horseAuto;
        public float StreetTurn => streetTurn;
        public float StreetReserve => streetReserve;
        public float StreetAuction => streetAuction;
        public float StreetTrade => streetTrade;

        public float RowTurn => rowTurn;
        public float RowPause => rowPause;
        public float RowWatch => rowWatch;

        public float FuseTurn => fuseTurn;
        public float FuseWindow => fuseWindow;
        public float FuseChoice => fuseChoice;

        public float MoonRoles => moonRoles;
        public float MoonNight => moonNight;
        public float MoonShortNight => moonShortNight;
        public float MoonAfterPick => moonAfterPick;
        public float MoonVote => moonVote;
        public float MoonNews => moonNews;
        public float MoonAllIn => moonAllIn;
        public float MoonBotShortest => moonBotShortest;
        public float MoonBotLongest => moonBotLongest;

        /// <summary>What to multiply a Normal time by. 0 means no timer.</summary>
        public float Factor(TurnSpeed speed) => speed switch
        {
            TurnSpeed.Relaxed => relaxed,
            TurnSpeed.Fast => fast,
            TurnSpeed.Off => 0f,
            _ => 1f
        };
    }
}
