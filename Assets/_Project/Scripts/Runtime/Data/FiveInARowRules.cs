using BaseGame.Rules.FiveInARow;
using UnityEngine;

namespace BaseGame.Data
{
    /// <summary>
    /// The numbers of Five in a Row and its bots (design doc: Next games). The room's options come on top.
    /// The asset is ScriptableObjects/FiveInARowRules.
    /// </summary>
    [CreateAssetMenu(menuName = "BaseGame/Five in a Row Rules")]
    public sealed class FiveInARowRules : ScriptableObject
    {
        [SerializeField, Range(9, 19)] private int size = 15;
        [Tooltip("After this many drawn games the match ends.")]
        [SerializeField, Min(1)] private int drawLimit = 3;

        [Header("Bots")]
        [Tooltip("What a possible five is worth with 0 to 4 marks in it.")]
        [SerializeField] private int[] lineWorth = { 1, 12, 120, 1500, 100000 };
        [Tooltip("A bot's own lines count this much more than the ones it blocks.")]
        [SerializeField, Min(1)] private int ownPercent = 120;
        [SerializeField, Range(0, 100)] private int easyMistakePercent = 30;
        [SerializeField, Min(1)] private int easyMistakeChoices = 8;
        [SerializeField, Range(0, 100)] private int easyBlurPercent = 60;
        [SerializeField, Range(0, 100)] private int blurPercent = 5;
        [Tooltip("How many fours in a row the Hard bot follows.")]
        [SerializeField, Range(1, 12)] private int searchDepth = 7;
        [Tooltip("The most positions the Hard bot looks at in one frame.")]
        [SerializeField, Min(10)] private int searchSlice = 300;
        [SerializeField, Min(1)] private int searchChoices = 10;
        [Tooltip("How many moves ahead the Hard bot looks.")]
        [SerializeField, Range(1, 6)] private int lookAhead = 4;
        [SerializeField, Range(2, 12)] private int lookAheadChoices = 6;

        public FiveInARowConfig ToConfig() => new FiveInARowConfig
        {
            Size = size,
            DrawLimit = drawLimit,
            LineWorth = lineWorth,
            OwnPercent = ownPercent,
            EasyMistakePercent = easyMistakePercent,
            EasyMistakeChoices = easyMistakeChoices,
            EasyBlurPercent = easyBlurPercent,
            BlurPercent = blurPercent,
            SearchDepth = searchDepth,
            SearchSlice = searchSlice,
            SearchChoices = searchChoices,
            LookAhead = lookAhead,
            LookAheadChoices = lookAheadChoices
        };
    }
}
