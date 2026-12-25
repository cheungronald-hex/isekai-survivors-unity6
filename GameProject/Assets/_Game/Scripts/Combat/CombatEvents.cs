using System;
using UnityEngine;

namespace IsekaiSurvivors.Combat
{
    /// <summary>
    /// Lightweight static C# event hub decoupling combat systems from VFX, UI, and synergies.
    /// </summary>
    public static class CombatEvents
    {
        public static event Action<IDamageable, DamageInfo, float> OnDamageDealt;
        public static event Action<IDamageable, DamageInfo> OnEntityKilled;
        public static event Action<Vector3, float, bool> OnDamagePopupRequested;
        public static event Action<int, int, int> OnPlayerXpChanged; // currentXp, xpToNext, level
        public static event Action<int> OnPlayerLevelUp;             // newLevel

        public static void RaiseDamageDealt(IDamageable target, in DamageInfo info, float appliedDamage)
        {
            OnDamageDealt?.Invoke(target, info, appliedDamage);
            OnDamagePopupRequested?.Invoke(info.HitPoint, appliedDamage, info.IsCritical);
        }

        public static void RaiseEntityKilled(IDamageable target, in DamageInfo killingBlow)
        {
            OnEntityKilled?.Invoke(target, killingBlow);
        }

        public static void RaisePlayerXpChanged(int currentXp, int xpToNext, int level)
        {
            OnPlayerXpChanged?.Invoke(currentXp, xpToNext, level);
        }

        public static void RaisePlayerLevelUp(int newLevel)
        {
            OnPlayerLevelUp?.Invoke(newLevel);
        }
    }
}
