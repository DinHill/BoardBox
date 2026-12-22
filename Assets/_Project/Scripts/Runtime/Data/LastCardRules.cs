using BaseGame.Rules.LastCard;
using UnityEngine;

namespace BaseGame.Data
{
    /// <summary>The numbers of Last Card (balance sheet: Last Card). The asset is ScriptableObjects/LastCardRules.</summary>
    [CreateAssetMenu(menuName = "BaseGame/Last Card Rules")]
    public sealed class LastCardRules : ScriptableObject
    {
        [SerializeField, Range(1, 12)] private int handSize = 7;
        [SerializeField, Min(1)] private int drawTwo = 2;
        [SerializeField, Min(1)] private int wildDrawFour = 4;
        [Tooltip("Cards on top of the four, for a challenge that was wrong.")]
        [SerializeField, Min(0)] private int lostChallengeExtra = 2;
        [Tooltip("Cards for being caught without calling Last card.")]
        [SerializeField, Min(0)] private int missedCall = 2;
        [SerializeField, Min(1)] private int raceTarget = 500;
        [Tooltip("A round that is still going after this many turns stops.")]
        [SerializeField, Min(10)] private int maxTurns = 400;
        [SerializeField] private DeckLine[] deck = LastCardConfig.StandardDeck();

        /// <summary>The numbers for a new game. The room's house rules come on top.</summary>
        public LastCardConfig ToConfig() => new LastCardConfig
        {
            HandSize = handSize,
            DrawTwo = drawTwo,
            WildDrawFour = wildDrawFour,
            LostChallengeExtra = lostChallengeExtra,
            MissedCall = missedCall,
            RaceTarget = raceTarget,
            MaxTurns = maxTurns,
            Deck = deck
        };
    }
}
