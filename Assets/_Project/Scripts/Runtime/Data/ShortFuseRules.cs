using BaseGame.Rules.ShortFuse;
using UnityEngine;

namespace BaseGame.Data
{
    /// <summary>The numbers of Short Fuse (design doc: Next games). The asset is ScriptableObjects/ShortFuseRules.</summary>
    [CreateAssetMenu(menuName = "BaseGame/Short Fuse Rules")]
    public sealed class ShortFuseRules : ScriptableObject
    {
        [SerializeField, Range(1, 12)] private int handSize = 7;
        [Tooltip("How many of each card, in the order: Firecracker, Water Bucket, Pass the Box, Tiptoe, Shake, Peek, Gimme, No Way, Cookie, Popcorn, Ice cream, Pizza, Burger. Leave the first two at 0.")]
        [SerializeField] private int[] counts = new ShortFuseConfig().Counts;
        [SerializeField] private int[] bigCounts = new ShortFuseConfig().BigCounts;
        [Tooltip("The bigger deck is used from this many players.")]
        [SerializeField, Range(2, 7)] private int bigTable = 6;
        [Tooltip("Spare Water Buckets in the deck with 2, 3, 4, 5 and 6 players.")]
        [SerializeField] private int[] spareBuckets = new ShortFuseConfig().SpareBuckets;
        [SerializeField, Range(1, 5)] private int peekCount = 3;
        [Tooltip("Turns the next player takes after Pass the Box.")]
        [SerializeField, Range(1, 4)] private int boxTurns = 2;

        public ShortFuseConfig ToConfig() => new ShortFuseConfig
        {
            HandSize = handSize,
            Counts = counts,
            BigCounts = bigCounts,
            BigTable = bigTable,
            SpareBuckets = spareBuckets,
            PeekCount = peekCount,
            BoxTurns = boxTurns
        };
    }
}
