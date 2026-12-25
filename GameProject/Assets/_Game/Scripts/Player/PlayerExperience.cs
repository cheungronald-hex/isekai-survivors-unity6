using UnityEngine;
using IsekaiSurvivors.Combat;

namespace IsekaiSurvivors.Player
{
    /// <summary>
    /// Tracks player XP, magnet pickup radius, and level progression.
    /// Broadcasts XP and level-up changes through CombatEvents.
    /// </summary>
    public sealed class PlayerExperience : MonoBehaviour
    {
        [SerializeField] private int baseXpToLevel = 100;
        [SerializeField] private float xpGrowthFactor = 1.28f;
        [SerializeField] private float pickupMagnetRadius = 4.5f;

        public int Level { get; private set; } = 1;
        public int CurrentXp { get; private set; }
        public int XpToNextLevel { get; private set; }
        public float PickupMagnetRadius => pickupMagnetRadius;

        private void Awake()
        {
            XpToNextLevel = baseXpToLevel;
        }

        private void Start()
        {
            CombatEvents.RaisePlayerXpChanged(CurrentXp, XpToNextLevel, Level);
        }

        public void AddXp(int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            CurrentXp += amount;
            while (CurrentXp >= XpToNextLevel)
            {
                CurrentXp -= XpToNextLevel;
                Level++;
                XpToNextLevel = Mathf.RoundToInt(baseXpToLevel * Mathf.Pow(xpGrowthFactor, Level - 1));
                CombatEvents.RaisePlayerLevelUp(Level);
            }

            CombatEvents.RaisePlayerXpChanged(CurrentXp, XpToNextLevel, Level);
        }

        public void ModifyPickupRadius(float delta)
        {
            pickupMagnetRadius = Mathf.Max(1.5f, pickupMagnetRadius + delta);
        }
    }
}
