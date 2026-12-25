using System;
using UnityEngine;
using IsekaiSurvivors.Skills;

namespace IsekaiSurvivors.Familiars
{
    public enum FamiliarArchetype
    {
        KitsuneEmber, // Fire: Homing wisps -> Dash fire trail -> Slot-1 echo every 3rd cast
        SlimeAqua,    // Ice: Remote XP magnet -> Mini Chill aura -> 30s lethal/heavy hit shield
        OwlVolt       // Lightning: Auto-zap every 1.5s -> +15% Cast Speed -> Chain lightning on elemental reaction
    }

    public enum FamiliarEvolutionStage
    {
        StageI_Wisp = 0,
        StageII_Companion = 1,
        StageIII_AwakenedSpirit = 2
    }

    [Serializable]
    public sealed class FamiliarStageDefinition
    {
        public string stageTitle;
        public GameObject meshPrefab;
        public float scaleMultiplier = 1.0f;
        public float evolutionXpThreshold = 0f;
        public float abilityDamage = 20f;
        public float abilityInterval = 1.5f;
        public float abilityRadius = 5.0f;
        public Color glowColor = Color.cyan;
    }

    /// <summary>
    /// Data-driven definition for an evolving Japanese Isekai Chibi Spirit Familiar.
    /// Stores 3 evolution stages: Stage I (Wisp) -> Stage II (Companion) -> Stage III (Awakened Spirit).
    /// </summary>
    [CreateAssetMenu(fileName = "Familiar_New", menuName = "IsekaiSurvivors/Familiars/Familiar Data")]
    public sealed class FamiliarData : ScriptableObject
    {
        [Header("Identity")]
        public string familiarId;
        public string familiarName;
        public FamiliarArchetype archetype = FamiliarArchetype.KitsuneEmber;
        public SkillTag elementTag = SkillTag.Fire;
        public Sprite bustPortrait;
        [TextArea(2, 4)]
        public string description;

        [Header("3 Evolution Stages")]
        public FamiliarStageDefinition[] stages = new FamiliarStageDefinition[3];

        public FamiliarStageDefinition GetStage(FamiliarEvolutionStage stage)
        {
            int idx = Mathf.Clamp((int)stage, 0, stages != null ? stages.Length - 1 : 0);
            return stages != null && stages.Length > idx ? stages[idx] : null;
        }
    }
}
