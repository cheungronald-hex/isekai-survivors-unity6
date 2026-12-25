using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using IsekaiSurvivors.Combat;
using IsekaiSurvivors.Familiars;
using IsekaiSurvivors.Player;
using IsekaiSurvivors.Skills;

namespace IsekaiSurvivors.Core
{
    /// <summary>
    /// Persistent JSON save/load manager for the Guild / Sanctuary Meta-Progression Hub:
    /// - Soulstone / Mana Essence currency
    /// - Spirit Familiar selector (Kitsune Ember, Slime Aqua, Owl Volt)
    /// - Weapon Variants (2+ variants swapping starting Slot-1 skill & base stats)
    /// - Passive Runes (6+ unlockable, up to 5 active at once)
    /// - Curse / Threat Tiers (3+ toggleable difficulty modifiers multiplying post-run rewards).
    /// </summary>
    public sealed class SanctuaryMetaProgression : MonoBehaviour
    {
        public const int MaxEquippedRunes = 5;

        [Serializable]
        private sealed class SaveData
        {
            public int manaEssence = 150;
            public int runsCompleted;
            public string equippedWeaponVariantId;
            public string selectedFamiliarId;
            public List<string> unlockedRuneIds = new List<string>();
            public List<string> equippedRuneIds = new List<string>();
            public List<string> unlockedWeaponVariantIds = new List<string>();
            public List<string> activeCurseIds = new List<string>();
        }

        [Header("Meta-Progression Registries")]
        [SerializeField] private List<FamiliarData> allFamiliars = new List<FamiliarData>();
        [SerializeField] private List<WeaponVariantData> allWeaponVariants = new List<WeaponVariantData>();
        [SerializeField] private List<RuneData> allRunes = new List<RuneData>();
        [SerializeField] private List<CurseData> allCurses = new List<CurseData>();

        private SaveData _save = new SaveData();
        private string SaveFilePath => Path.Combine(Application.persistentDataPath, "isekai_sanctuary_save.json");

        public int ManaEssence => _save.manaEssence;
        public int RunsCompleted => _save.runsCompleted;
        public string EquippedWeaponVariantId => _save.equippedWeaponVariantId;
        public string SelectedFamiliarId => _save.selectedFamiliarId;
        public IReadOnlyList<FamiliarData> AllFamiliars => allFamiliars;
        public IReadOnlyList<WeaponVariantData> AllWeaponVariants => allWeaponVariants;
        public IReadOnlyList<RuneData> AllRunes => allRunes;
        public IReadOnlyList<CurseData> AllCurses => allCurses;
        public IReadOnlyList<string> EquippedRuneIds => _save.equippedRuneIds;
        public IReadOnlyList<string> ActiveCurseIds => _save.activeCurseIds;

        public event Action OnMetaStateChanged;

        private void Awake()
        {
            Load();
        }

        public void AwardRunRewards(int essenceEarned, bool victory)
        {
            _save.manaEssence += Mathf.Max(0, essenceEarned);
            if (victory) _save.runsCompleted++;
            Save();
            OnMetaStateChanged?.Invoke();
        }

        public bool SelectFamiliar(string familiarId)
        {
            if (string.IsNullOrEmpty(familiarId)) return false;
            _save.selectedFamiliarId = familiarId;
            Save();
            OnMetaStateChanged?.Invoke();
            return true;
        }

        public FamiliarData GetSelectedFamiliar()
        {
            if (allFamiliars.Count == 0) return null;
            FamiliarData found = allFamiliars.Find(f => f != null && f.familiarId == _save.selectedFamiliarId);
            return found != null ? found : allFamiliars[0];
        }

        public bool IsRuneUnlocked(string runeId) => _save.unlockedRuneIds.Contains(runeId);
        public bool IsRuneEquipped(string runeId) => _save.equippedRuneIds.Contains(runeId);
        public bool IsWeaponUnlocked(string variantId) => _save.unlockedWeaponVariantIds.Contains(variantId);
        public bool IsCurseActive(string curseId) => _save.activeCurseIds.Contains(curseId);

        public bool TryUnlockRune(RuneData rune)
        {
            if (rune == null || string.IsNullOrEmpty(rune.runeId)) return false;
            if (_save.unlockedRuneIds.Contains(rune.runeId)) return true;
            if (_save.manaEssence < rune.unlockCostEssence) return false;

            _save.manaEssence -= rune.unlockCostEssence;
            _save.unlockedRuneIds.Add(rune.runeId);
            Save();
            OnMetaStateChanged?.Invoke();
            return true;
        }

        public bool ToggleEquipRune(string runeId)
        {
            if (!_save.unlockedRuneIds.Contains(runeId)) return false;

            if (_save.equippedRuneIds.Contains(runeId))
            {
                _save.equippedRuneIds.Remove(runeId);
            }
            else
            {
                if (_save.equippedRuneIds.Count >= MaxEquippedRunes) return false;
                _save.equippedRuneIds.Add(runeId);
            }

            Save();
            OnMetaStateChanged?.Invoke();
            return true;
        }

        public bool TryUnlockWeaponVariant(WeaponVariantData variant)
        {
            if (variant == null || string.IsNullOrEmpty(variant.variantId)) return false;
            if (_save.unlockedWeaponVariantIds.Contains(variant.variantId)) return true;
            if (_save.manaEssence < variant.unlockCostEssence) return false;

            _save.manaEssence -= variant.unlockCostEssence;
            _save.unlockedWeaponVariantIds.Add(variant.variantId);
            Save();
            OnMetaStateChanged?.Invoke();
            return true;
        }

        public bool EquipWeaponVariant(string variantId)
        {
            if (!_save.unlockedWeaponVariantIds.Contains(variantId)) return false;
            _save.equippedWeaponVariantId = variantId;
            Save();
            OnMetaStateChanged?.Invoke();
            return true;
        }

        public bool ToggleCurse(string curseId)
        {
            if (string.IsNullOrEmpty(curseId)) return false;
            if (_save.activeCurseIds.Contains(curseId))
            {
                _save.activeCurseIds.Remove(curseId);
            }
            else
            {
                _save.activeCurseIds.Add(curseId);
            }

            Save();
            OnMetaStateChanged?.Invoke();
            return true;
        }

        public float GetCurseEnemyHealthMultiplier()
        {
            float mult = 1f;
            for (int i = 0; i < _save.activeCurseIds.Count; i++)
            {
                CurseData curse = allCurses.Find(c => c != null && c.curseId == _save.activeCurseIds[i]);
                if (curse != null) mult += curse.enemyHealthBonusPercent;
            }
            return mult;
        }

        public float GetCurseRewardMultiplier()
        {
            float mult = 1f;
            for (int i = 0; i < _save.activeCurseIds.Count; i++)
            {
                CurseData curse = allCurses.Find(c => c != null && c.curseId == _save.activeCurseIds[i]);
                if (curse != null) mult += curse.soulstoneRewardBonusPercent;
            }
            return mult;
        }

        public void ApplyMetaBonusesToRun(
            PlayerController player,
            HealthComponent health,
            SkillCaster skillCaster,
            FamiliarController familiarController)
        {
            float dmgMult = 1f;
            float cdMult = 1f;
            float areaMult = 1f;
            float moveMult = 1f;
            float bonusHp = 0f;

            if (skillCaster != null)
            {
                skillCaster.ResetEquippedSkills();
            }

            WeaponVariantData weapon = allWeaponVariants.Find(w => w != null && w.variantId == _save.equippedWeaponVariantId);
            if (weapon != null)
            {
                dmgMult *= weapon.damageMultiplier;
                cdMult *= weapon.cooldownMultiplier;
                areaMult *= weapon.areaMultiplier;
                bonusHp += weapon.bonusMaxHealth;

                if (skillCaster != null && weapon.signatureStartingSkill != null)
                {
                    skillCaster.EquipSkill(weapon.signatureStartingSkill);
                }
            }

            for (int i = 0; i < _save.equippedRuneIds.Count; i++)
            {
                RuneData rune = allRunes.Find(r => r != null && r.runeId == _save.equippedRuneIds[i]);
                if (rune == null) continue;

                dmgMult += rune.bonusDamagePercent;
                cdMult *= Mathf.Clamp(1f - rune.bonusCooldownReductionPercent, 0.3f, 1.5f);
                areaMult += rune.bonusAreaPercent;
                moveMult += rune.bonusMoveSpeedPercent;
                bonusHp += rune.bonusMaxHealth;
            }

            if (skillCaster != null) skillCaster.SetStatMultipliers(dmgMult, cdMult, areaMult);
            if (player != null) player.SetMoveSpeedMultiplier(moveMult);
            if (health != null) health.InitializeHealth(100f + bonusHp);
            if (familiarController != null) familiarController.EquipFamiliar(GetSelectedFamiliar());
        }

        public void Save()
        {
            try
            {
                string json = JsonUtility.ToJson(_save, prettyPrint: true);
                File.WriteAllText(SaveFilePath, json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SanctuaryMetaProgression] Failed to save: {ex.Message}");
            }
        }

        public void Load()
        {
            if (!File.Exists(SaveFilePath))
            {
                _save = new SaveData();
                InitializeDefaults();
                return;
            }

            try
            {
                string json = File.ReadAllText(SaveFilePath);
                _save = JsonUtility.FromJson<SaveData>(json) ?? new SaveData();
                InitializeDefaults();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SanctuaryMetaProgression] Failed to load save: {ex.Message}");
                _save = new SaveData();
                InitializeDefaults();
            }
        }

        private void InitializeDefaults()
        {
            if (string.IsNullOrEmpty(_save.equippedWeaponVariantId) && allWeaponVariants.Count > 0 && allWeaponVariants[0] != null)
            {
                string defaultWeapon = allWeaponVariants[0].variantId;
                if (!_save.unlockedWeaponVariantIds.Contains(defaultWeapon))
                {
                    _save.unlockedWeaponVariantIds.Add(defaultWeapon);
                }
                _save.equippedWeaponVariantId = defaultWeapon;
            }

            if (string.IsNullOrEmpty(_save.selectedFamiliarId) && allFamiliars.Count > 0 && allFamiliars[0] != null)
            {
                _save.selectedFamiliarId = allFamiliars[0].familiarId;
            }
        }
    }
}
