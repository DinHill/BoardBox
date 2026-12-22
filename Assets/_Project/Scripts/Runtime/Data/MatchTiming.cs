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

        public float BotShortest => botShortest;
        public float BotLongest => botLongest;
        public float CardTurn => cardTurn;
        public float CardColour => cardColour;
        public float CardChallenge => cardChallenge;
        public float CardCatch => cardCatch;
        public float CardCatchWindow => cardCatchWindow;
        public float CardForced => cardForced;
        public float CardScores => cardScores;
        public float HorseTurn => horseTurn;
        public float HorseAuto => horseAuto;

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
