using UnityEngine;
using IsekaiSurvivors.Skills;

namespace IsekaiSurvivors.Core
{
    public enum UpgradeRarity
    {
        Common,
        Uncommon,
        Rare,
        Epic,
        Legendary
    }

    public enum UpgradeCardCategory
    {
        PassiveStat,
        NewSkill,
        SkillUpgrade,
        FamiliarBond
    }

    public enum UpgradeStatType
    {
        Damage,
        CastFrequency,
        MultiCastCount,
        AreaSize,
        StatusPotency,
        CrossTagSynergy,
        MoveSpeed,
        MaxHealth,
        PickupRadius,
        FamiliarBondPower
    }

    public enum ModifierOperation
    {
        Add,
        Multiply
    }

    /// <summary>
    /// Data-driven upgrade card presented in the 3-choice Level-Up Draft UI.
    /// Supports 6-skill cap filtering, FamiliarBond cards, multi-axis upgrades, and Reroll/Lock/Banish.
    /// </summary>
    [CreateAssetMenu(fileName = "Upgrade_New", menuName = "IsekaiSurvivors/Upgrades/Upgrade Card Data")]
    public sealed class UpgradeCardData : ScriptableObject
    {
        [Header("Identity & Visuals")]
        public string upgradeId;
        public string titleKey;
        [TextArea(2, 4)]
        public string descriptionKey;
        public Sprite icon;
        public UpgradeRarity rarity = UpgradeRarity.Common;
        public UpgradeCardCategory category = UpgradeCardCategory.PassiveStat;

        [Header("Skill Grant / Targeting")]
        public SkillData grantedSkill;
        public SkillTag targetTags = SkillTag.None;
        public string targetSkillId;

        [Header("Stat Modifier")]
        public UpgradeStatType statType = UpgradeStatType.Damage;
        public ModifierOperation operation = ModifierOperation.Multiply;
        public float value = 0.15f;

        [Header("Optional Conditional Status Trigger")]
        public StatusEffectType requiredTargetStatus = StatusEffectType.None;
        public StatusEffectType bonusAppliedStatus = StatusEffectType.None;

        public float GetRarityWeight()
        {
            return rarity switch
            {
                UpgradeRarity.Common => 50f,
                UpgradeRarity.Uncommon => 30f,
                UpgradeRarity.Rare => 14f,
                UpgradeRarity.Epic => 5f,
                UpgradeRarity.Legendary => 1.5f,
                _ => 20f
            };
        }
    }
}
