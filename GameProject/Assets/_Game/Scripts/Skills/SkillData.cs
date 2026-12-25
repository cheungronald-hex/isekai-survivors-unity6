using System;
using UnityEngine;

namespace IsekaiSurvivors.Skills
{
    /// <summary>
    /// Bitmask tags powering the Isekai tag-based synergy matrix and upgrade targeting.
    /// </summary>
    [Flags]
    public enum SkillTag
    {
        None       = 0,
        Fire       = 1 << 0,
        Ice        = 1 << 1,
        Lightning  = 1 << 2,
        Poison     = 1 << 3,
        Void       = 1 << 4,
        Physical   = 1 << 5,
        Projectile = 1 << 6,
        Aura       = 1 << 7,
        Chain      = 1 << 8,
        Summon     = 1 << 9,
        Area       = 1 << 10,
        Melee      = 1 << 11
    }

    public enum StatusEffectType
    {
        None,
        Burn,
        Chill,
        Shock,
        Poison
    }

    /// <summary>
    /// Data-driven definition for any auto-cast Isekai skill (Ember Lance, Frost Nova,
    /// Arcane Spark, Blight Totem, Gravity Well, Blade Waltz).
    /// </summary>
    [CreateAssetMenu(fileName = "Skill_New", menuName = "IsekaiSurvivors/Skills/Skill Data")]
    public sealed class SkillData : ScriptableObject
    {
        [Header("Identity")]
        public string skillId;
        public string displayName;
        [TextArea(2, 4)]
        public string description;
        public Sprite icon;
        public SkillTag tags;

        [Header("Core Combat Stats")]
        public float baseDamage = 25f;
        public float baseCooldown = 1.5f;
        public float castRange = 14f;
        public float areaRadius = 3.5f;
        public float duration = 0f;
        public int projectileOrHitCount = 1;
        public float critChance = 0.10f;
        public float critMultiplier = 1.75f;

        [Header("Status Application")]
        public StatusEffectType appliedStatus = StatusEffectType.None;
        public float statusDuration = 3f;
        public float statusChance = 1f;

        [Header("Visuals & Pooling")]
        public GameObject effectPrefab;
        public Color accentColor = Color.cyan;
        public bool triggersHitStop = false;

        public bool HasTag(SkillTag tag) => (tags & tag) != 0;
    }
}
