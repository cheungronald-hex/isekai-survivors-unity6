using UnityEngine;
using IsekaiSurvivors.Skills;

namespace IsekaiSurvivors.Core
{
    /// <summary>
    /// Unlockable Weapon Variant for the Arcane Spellblade in the post-run Guild/Sanctuary Hub.
    /// Changes the hero's starting signature skill and grants base stat modifiers.
    /// </summary>
    [CreateAssetMenu(fileName = "WeaponVariant_New", menuName = "IsekaiSurvivors/Meta/Weapon Variant Data")]
    public sealed class WeaponVariantData : ScriptableObject
    {
        public string variantId;
        public string displayName;
        [TextArea(2, 3)]
        public string description;
        public Sprite icon;
        public int unlockCostEssence = 250;

        [Header("Loadout & Bonuses")]
        public SkillData signatureStartingSkill;
        public float damageMultiplier = 1.0f;
        public float cooldownMultiplier = 1.0f;
        public float areaMultiplier = 1.0f;
        public float bonusMaxHealth = 0f;
    }
}
