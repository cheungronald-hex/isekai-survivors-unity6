using UnityEngine;

namespace IsekaiSurvivors.Enemies
{
    public enum EnemyArchetypeType
    {
        Swarm,      // Slime / Goblin Swarm
        Ranged,     // Skeleton Mana-Archer
        Charger,    // Dire Wolf Charger
        Tank,       // Armored Ogre Tank
        MiniBoss,   // Summoned by Demon Rift Obelisk
        StageBoss   // Demon Lord General
    }

    /// <summary>
    /// Data-driven configuration for monster archetypes, scaling, XP crystal drops, and attack parameters.
    /// </summary>
    [CreateAssetMenu(fileName = "Enemy_New", menuName = "IsekaiSurvivors/Enemies/Enemy Archetype Data")]
    public sealed class EnemyArchetypeData : ScriptableObject
    {
        [Header("Identity")]
        public string enemyId;
        public string displayName;
        public EnemyArchetypeType archetypeType = EnemyArchetypeType.Swarm;
        public GameObject prefab;

        [Header("Base Stats")]
        public float maxHealth = 60f;
        public float moveSpeed = 4.2f;
        public float contactDamage = 10f;
        public float attackRange = 1.8f;
        public float preferredRange = 0f;
        public float attackCooldown = 1.6f;

        [Header("Telegraph / Special Attack")]
        public float telegraphDuration = 0.85f;
        public float specialDamage = 22f;
        public float specialRadiusOrWidth = 2.4f;
        public float chargeDistance = 9f;
        public float chargeSpeed = 16f;

        [Header("Rewards")]
        public int xpDropValue = 15;
        public float healthScalingPerMinute = 0.18f;
    }
}
