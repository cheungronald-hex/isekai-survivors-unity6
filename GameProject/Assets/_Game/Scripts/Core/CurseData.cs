using UnityEngine;

namespace IsekaiSurvivors.Core
{
    /// <summary>
    /// Toggleable Curse / Threat Tier modifier selected in the Guild Hub.
    /// Increases enemy difficulty in exchange for multiplied Soulstone/Material rewards.
    /// </summary>
    [CreateAssetMenu(fileName = "Curse_New", menuName = "IsekaiSurvivors/Meta/Curse Data")]
    public sealed class CurseData : ScriptableObject
    {
        public string curseId;
        public string displayName;
        [TextArea(2, 3)]
        public string description;
        public int threatTier = 1;

        [Header("Difficulty Multipliers")]
        public float enemyHealthBonusPercent = 0.25f;
        public float enemySpeedBonusPercent = 0.10f;
        public float enemyDamageBonusPercent = 0.20f;

        [Header("Reward Multiplier")]
        public float soulstoneRewardBonusPercent = 0.35f;
    }
}
