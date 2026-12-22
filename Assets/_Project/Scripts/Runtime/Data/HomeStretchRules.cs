using BaseGame.Rules.HomeStretch;
using UnityEngine;

namespace BaseGame.Data
{
    /// <summary>
    /// The numbers of Home Stretch (balance sheet: Home Stretch). The board and what each rule set allows are part
    /// of the rules themselves. The asset is ScriptableObjects/HomeStretchRules.
    /// </summary>
    [CreateAssetMenu(menuName = "BaseGame/Home Stretch Rules")]
    public sealed class HomeStretchRules : ScriptableObject
    {
        [SerializeField, Range(1, 4)] private int horses = 4;
        [SerializeField, Range(1, 4)] private int quickHorses = 2;
        [Tooltip("This many bonus numbers in a row: the last one is not played and the turn ends.")]
        [SerializeField, Min(2)] private int bonusLimit = 3;

        /// <summary>The numbers for a new game. The room's options come on top.</summary>
        public HomeStretchConfig ToConfig(bool isQuick) => new HomeStretchConfig { Horses = isQuick ? quickHorses : horses, BonusLimit = bonusLimit };
    }
}
