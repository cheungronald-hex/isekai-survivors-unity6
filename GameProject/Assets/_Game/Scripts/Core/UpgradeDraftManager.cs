using System;
using System.Collections.Generic;
using UnityEngine;
using IsekaiSurvivors.Combat;
using IsekaiSurvivors.Familiars;
using IsekaiSurvivors.Player;
using IsekaiSurvivors.Skills;

namespace IsekaiSurvivors.Core
{
    /// <summary>
    /// Coordinates the 3-choice Level-Up Draft with:
    /// - 6-active-skill cap enforcement
    /// - FamiliarBond gating (only offered when a familiar is equipped)
    /// - Reroll ([LB]/[R]), Lock ([RB]/[L]), and Banish ([Y]/[B]) draft manipulation charges
    /// - Multi-axis stat application (CastFrequency, MultiCastCount, AreaSize, Damage, StatusPotency, CrossTagSynergy).
    /// </summary>
    public sealed class UpgradeDraftManager : MonoBehaviour
    {
        public const int ChoicesPerDraft = 3;

        [Header("Upgrade Pool")]
        [SerializeField] private List<UpgradeCardData> availableUpgrades = new List<UpgradeCardData>();

        [Header("Draft Manipulation Charges (Per Run)")]
        [SerializeField] private int startingRerollCharges = 4;
        [SerializeField] private int startingBanishCharges = 3;
        [SerializeField] private int startingLockCharges = 3;

        [Header("Player & Familiar References")]
        [SerializeField] private SkillCaster skillCaster;
        [SerializeField] private PlayerController playerController;
        [SerializeField] private PlayerExperience playerExperience;
        [SerializeField] private HealthComponent playerHealth;
        [SerializeField] private FamiliarController familiarController;

        private readonly List<UpgradeCardData> _currentChoices = new List<UpgradeCardData>(ChoicesPerDraft);
        private readonly List<UpgradeCardData> _appliedHistory = new List<UpgradeCardData>();
        private readonly HashSet<string> _banishedUpgradeIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly bool[] _lockedSlots = new bool[ChoicesPerDraft];

        private float _damageMultiplier = 1f;
        private float _cooldownMultiplier = 1f;
        private float _areaMultiplier = 1f;
        private float _moveSpeedMultiplier = 1f;
        private int _rerollCharges;
        private int _banishCharges;
        private int _lockCharges;
        private int _pendingDraftCount;
        private bool _isDraftOpen;

        public bool IsDraftOpen => _isDraftOpen;
        public int RerollCharges => _rerollCharges;
        public int BanishCharges => _banishCharges;
        public int LockCharges => _lockCharges;
        public IReadOnlyList<UpgradeCardData> CurrentChoices => _currentChoices;
        public IReadOnlyList<UpgradeCardData> AppliedHistory => _appliedHistory;

        public event Action<IReadOnlyList<UpgradeCardData>> OnDraftPresented;
        public event Action<UpgradeCardData> OnUpgradeSelected;
        public event Action OnDraftStateUpdated;
        public event Action OnDraftClosed;

        private void Awake()
        {
            ResetRunDraftState();
        }

        private void OnEnable()
        {
            CombatEvents.OnPlayerLevelUp += HandlePlayerLevelUp;
        }

        private void OnDisable()
        {
            CombatEvents.OnPlayerLevelUp -= HandlePlayerLevelUp;
        }

        public void ResetRunDraftState()
        {
            _rerollCharges = startingRerollCharges;
            _banishCharges = startingBanishCharges;
            _lockCharges = startingLockCharges;
            _banishedUpgradeIds.Clear();
            _appliedHistory.Clear();
            ClearLocks();
            _damageMultiplier = 1f;
            _cooldownMultiplier = 1f;
            _areaMultiplier = 1f;
            _moveSpeedMultiplier = 1f;
            _pendingDraftCount = 0;
            _isDraftOpen = false;
        }

        public bool IsSlotLocked(int index) => index >= 0 && index < _lockedSlots.Length && _lockedSlots[index];

        /// <summary>
        /// Triggers an extra Skill Evolution Chest draft (dropped by Demon Rift Obelisks).
        /// </summary>
        public void TriggerBonusDraft()
        {
            _pendingDraftCount++;
            if (!_isDraftOpen)
            {
                OpenNextDraft();
            }
        }

        private void HandlePlayerLevelUp(int newLevel)
        {
            TriggerBonusDraft();
        }

        public bool TryReroll()
        {
            if (!_isDraftOpen || _rerollCharges <= 0)
            {
                return false;
            }

            _rerollCharges--;

            // Preserve locked cards across rerolls
            var preserved = new UpgradeCardData[ChoicesPerDraft];
            var excluded = new HashSet<UpgradeCardData>();
            for (int i = 0; i < ChoicesPerDraft && i < _currentChoices.Count; i++)
            {
                if (_lockedSlots[i] && _currentChoices[i] != null)
                {
                    preserved[i] = _currentChoices[i];
                    excluded.Add(preserved[i]);
                }
            }

            var rolled = new List<UpgradeCardData>(ChoicesPerDraft);
            RollWeightedChoices(ChoicesPerDraft, rolled, excluded);

            _currentChoices.Clear();
            int rollIdx = 0;
            for (int i = 0; i < ChoicesPerDraft; i++)
            {
                if (preserved[i] != null)
                {
                    _currentChoices.Add(preserved[i]);
                }
                else if (rollIdx < rolled.Count)
                {
                    _currentChoices.Add(rolled[rollIdx++]);
                }
            }

            OnDraftPresented?.Invoke(_currentChoices);
            OnDraftStateUpdated?.Invoke();
            return true;
        }

        public bool TryToggleLock(int choiceIndex)
        {
            if (!_isDraftOpen || choiceIndex < 0 || choiceIndex >= _currentChoices.Count)
            {
                return false;
            }

            if (_lockedSlots[choiceIndex])
            {
                _lockedSlots[choiceIndex] = false;
                OnDraftStateUpdated?.Invoke();
                return true;
            }

            if (_lockCharges <= 0)
            {
                return false;
            }

            _lockCharges--;
            _lockedSlots[choiceIndex] = true;
            OnDraftStateUpdated?.Invoke();
            return true;
        }

        public bool TryBanish(int choiceIndex)
        {
            if (!_isDraftOpen || _banishCharges <= 0 || choiceIndex < 0 || choiceIndex >= _currentChoices.Count)
            {
                return false;
            }

            UpgradeCardData target = _currentChoices[choiceIndex];
            if (target == null) return false;

            _banishCharges--;
            if (!string.IsNullOrEmpty(target.upgradeId))
            {
                _banishedUpgradeIds.Add(target.upgradeId);
            }

            _lockedSlots[choiceIndex] = false;

            // Replace the banished slot immediately with a fresh eligible card
            var excluded = new HashSet<UpgradeCardData>(_currentChoices);
            var replacement = new List<UpgradeCardData>(1);
            RollWeightedChoices(1, replacement, excluded);

            if (replacement.Count > 0)
            {
                _currentChoices[choiceIndex] = replacement[0];
            }
            else
            {
                _currentChoices.RemoveAt(choiceIndex);
            }

            OnDraftPresented?.Invoke(_currentChoices);
            OnDraftStateUpdated?.Invoke();
            return true;
        }

        public void SelectChoice(int choiceIndex)
        {
            if (!_isDraftOpen || choiceIndex < 0 || choiceIndex >= _currentChoices.Count)
            {
                return;
            }

            UpgradeCardData chosen = _currentChoices[choiceIndex];
            ApplyUpgrade(chosen);
            _appliedHistory.Add(chosen);
            OnUpgradeSelected?.Invoke(chosen);

            ClearLocks();
            _pendingDraftCount = Mathf.Max(0, _pendingDraftCount - 1);
            if (_pendingDraftCount > 0)
            {
                OpenNextDraft();
            }
            else
            {
                CloseDraft();
            }
        }

        private void OpenNextDraft()
        {
            _currentChoices.Clear();
            ClearLocks();
            RollWeightedChoices(ChoicesPerDraft, _currentChoices, null);

            if (_currentChoices.Count == 0)
            {
                _pendingDraftCount = 0;
                CloseDraft();
                return;
            }

            _isDraftOpen = true;
            Time.timeScale = 0f;
            OnDraftPresented?.Invoke(_currentChoices);
            OnDraftStateUpdated?.Invoke();
        }

        private void CloseDraft()
        {
            _isDraftOpen = false;
            _currentChoices.Clear();
            ClearLocks();
            Time.timeScale = 1f;
            OnDraftClosed?.Invoke();
        }

        private void ClearLocks()
        {
            for (int i = 0; i < _lockedSlots.Length; i++)
            {
                _lockedSlots[i] = false;
            }
        }

        private bool IsCardEligible(UpgradeCardData card)
        {
            if (card == null) return false;
            if (!string.IsNullOrEmpty(card.upgradeId) && _banishedUpgradeIds.Contains(card.upgradeId))
            {
                return false;
            }

            // Enforce 6-active-skill cap
            if (card.category == UpgradeCardCategory.NewSkill)
            {
                if (skillCaster == null || skillCaster.IsFull || card.grantedSkill == null)
                {
                    return false;
                }

                if (skillCaster.HasSkill(card.grantedSkill.skillId))
                {
                    return false;
                }
            }

            // Skill upgrades only offered for skills the player actually owns (if targetSkillId specified)
            if (card.category == UpgradeCardCategory.SkillUpgrade &&
                !string.IsNullOrEmpty(card.targetSkillId) &&
                skillCaster != null &&
                !skillCaster.HasSkill(card.targetSkillId))
            {
                return false;
            }

            // FamiliarBond cards only offered when a Spirit Familiar is equipped
            if (card.category == UpgradeCardCategory.FamiliarBond)
            {
                if (familiarController == null || !familiarController.HasEquippedFamiliar)
                {
                    return false;
                }
            }

            return true;
        }

        private void RollWeightedChoices(int count, List<UpgradeCardData> results, HashSet<UpgradeCardData> excluded)
        {
            var candidates = new List<UpgradeCardData>();
            for (int i = 0; i < availableUpgrades.Count; i++)
            {
                UpgradeCardData card = availableUpgrades[i];
                if (excluded != null && excluded.Contains(card)) continue;
                if (IsCardEligible(card))
                {
                    candidates.Add(card);
                }
            }

            int picks = Mathf.Min(count, candidates.Count);
            for (int p = 0; p < picks; p++)
            {
                float totalWeight = 0f;
                for (int i = 0; i < candidates.Count; i++)
                {
                    totalWeight += candidates[i].GetRarityWeight();
                }

                if (totalWeight <= 0f) break;

                float roll = UnityEngine.Random.value * totalWeight;
                float accum = 0f;
                int selectedIdx = 0;

                for (int i = 0; i < candidates.Count; i++)
                {
                    accum += candidates[i].GetRarityWeight();
                    if (roll <= accum)
                    {
                        selectedIdx = i;
                        break;
                    }
                }

                results.Add(candidates[selectedIdx]);
                candidates.RemoveAt(selectedIdx);
            }
        }

        private void ApplyUpgrade(UpgradeCardData card)
        {
            if (card == null) return;

            if (card.category == UpgradeCardCategory.NewSkill && card.grantedSkill != null && skillCaster != null)
            {
                skillCaster.EquipSkill(card.grantedSkill);
                return;
            }

            switch (card.statType)
            {
                case UpgradeStatType.Damage:
                    _damageMultiplier = ApplyMod(_damageMultiplier, card.operation, card.value);
                    break;

                case UpgradeStatType.CastFrequency:
                    if (skillCaster != null) skillCaster.AddCastFrequencyBonus(card.value);
                    break;

                case UpgradeStatType.MultiCastCount:
                    if (skillCaster != null) skillCaster.AddMultiCastCount(Mathf.Max(1, Mathf.RoundToInt(card.value)));
                    break;

                case UpgradeStatType.AreaSize:
                    _areaMultiplier = ApplyMod(_areaMultiplier, card.operation, card.value);
                    break;

                case UpgradeStatType.StatusPotency:
                    if (skillCaster != null) skillCaster.AddStatusPotencyMultiplier(card.value);
                    break;

                case UpgradeStatType.CrossTagSynergy:
                    if (skillCaster != null) skillCaster.AddCrossTagSynergyMultiplier(card.value);
                    break;

                case UpgradeStatType.MoveSpeed:
                    _moveSpeedMultiplier = ApplyMod(_moveSpeedMultiplier, card.operation, card.value);
                    if (playerController != null) playerController.SetMoveSpeedMultiplier(_moveSpeedMultiplier);
                    break;

                case UpgradeStatType.MaxHealth:
                    if (playerHealth != null)
                    {
                        float newMax = card.operation == ModifierOperation.Multiply
                            ? playerHealth.MaxHealth * (1f + card.value)
                            : playerHealth.MaxHealth + card.value;
                        playerHealth.InitializeHealth(newMax);
                    }
                    break;

                case UpgradeStatType.PickupRadius:
                    if (playerExperience != null) playerExperience.ModifyPickupRadius(card.value);
                    break;

                case UpgradeStatType.FamiliarBondPower:
                    if (familiarController != null)
                    {
                        familiarController.ApplyBondUpgrade(card.value, card.value * 0.8f);
                    }
                    break;
            }

            if (skillCaster != null)
            {
                skillCaster.SetStatMultipliers(_damageMultiplier, _cooldownMultiplier, _areaMultiplier);
            }
        }

        private static float ApplyMod(float current, ModifierOperation op, float value)
        {
            return op == ModifierOperation.Multiply
                ? current * (1f + value)
                : current + value;
        }
    }
}
