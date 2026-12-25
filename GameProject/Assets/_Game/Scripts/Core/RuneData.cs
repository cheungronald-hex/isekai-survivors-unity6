using UnityEngine;

namespace IsekaiSurvivors.Core
{
    /// <summary>
    /// Passive Rune equippable in the post-run Guild/Sanctuary Hub for permanent meta-progression.
    /// </summary>
    [CreateAssetMenu(fileName = "Rune_New", menuName = "IsekaiSurvivors/Meta/Rune Data")]
    public sealed class RuneData : ScriptableObject
    {
        public string runeId;
        public string displayName;
        [TextArea(2, 3)]
        public string description;
        public Sprite icon;
        public int unlockCostEssence = 100;

        [Header("Passive Stat Bonuses")]
        public float bonusDamagePercent = 0f;
        public float bonusCooldownReductionPercent = 0f;
        public float bonusAreaPercent = 0f;
        public float bonusMoveSpeedPercent = 0f;
        public float bonusMaxHealth = 0f;
    }
}
