using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using IsekaiSurvivors.Core;
using IsekaiSurvivors.Familiars;

namespace IsekaiSurvivors.UI
{
    /// <summary>
    /// 100% controller-navigable Guild / Sanctuary Hub UI:
    /// - Spirit Familiar Selector (Kitsune Ember, Slime Aqua, Owl Volt)
    /// - Weapon Variant Selector (2+ variants)
    /// - Passive Runes (6 unlockable, up to 5 active)
    /// - Curse / Threat Tier toggles (3+ tiers multiplying rewards)
    /// - Start Run button.
    /// </summary>
    [RequireComponent(typeof(MenuFocusHelper))]
    public sealed class GuildHubUI : MonoBehaviour
    {
        [Header("Core References")]
        [SerializeField] private SanctuaryMetaProgression metaProgression;
        [SerializeField] private GameObject hubRoot;

        [Header("Header Summary")]
        [SerializeField] private TMP_Text essenceText;
        [SerializeField] private TMP_Text activeFamiliarText;
        [SerializeField] private TMP_Text activeWeaponText;
        [SerializeField] private TMP_Text activeRunesCountText;
        [SerializeField] private TMP_Text curseRewardBonusText;
        [SerializeField] private Image familiarPreviewPortrait;

        [Header("Action Buttons (Gamepad Navigable)")]
        [SerializeField] private Button startRunButton;
        [SerializeField] private Button cycleFamiliarButton;
        [SerializeField] private Button cycleWeaponButton;
        [SerializeField] private Button[] runeToggleButtons = new Button[6];
        [SerializeField] private Button[] curseToggleButtons = new Button[3];

        [Header("Player 2 Co-Op Join Slot")]
        [SerializeField] private TMP_Text playerTwoJoinStatusText;
        [SerializeField] private string playerTwoPromptFormat = "P2: Press [A/Start] or [IJKL/Enter]";
        [SerializeField] private string playerTwoJoinedFormat = "P2 JOINED ({0})";

        public event Action OnStartRunClicked;

        private int _familiarIndex;
        private int _weaponIndex;
        private MenuFocusHelper _focusHelper;

        private void Awake()
        {
            _focusHelper = GetComponent<MenuFocusHelper>();

            if (startRunButton != null) startRunButton.onClick.AddListener(() => OnStartRunClicked?.Invoke());
            if (cycleFamiliarButton != null) cycleFamiliarButton.onClick.AddListener(CycleFamiliar);
            if (cycleWeaponButton != null) cycleWeaponButton.onClick.AddListener(CycleWeaponVariant);

            for (int i = 0; i < runeToggleButtons.Length; i++)
            {
                int idx = i;
                if (runeToggleButtons[i] != null)
                {
                    runeToggleButtons[i].onClick.AddListener(() => HandleRuneButtonClicked(idx));
                }
            }

            for (int i = 0; i < curseToggleButtons.Length; i++)
            {
                int idx = i;
                if (curseToggleButtons[i] != null)
                {
                    curseToggleButtons[i].onClick.AddListener(() => HandleCurseButtonClicked(idx));
                }
            }
        }

        private void OnEnable()
        {
            if (metaProgression != null)
            {
                metaProgression.OnMetaStateChanged += RefreshView;
            }

            if (CoopSessionManager.Instance != null)
            {
                CoopSessionManager.Instance.OnCoopStateChanged += HandleCoopStateChanged;
            }

            RefreshView();
            if (startRunButton != null)
            {
                _focusHelper.SetDefaultSelectable(startRunButton);
            }
        }

        private void OnDisable()
        {
            if (metaProgression != null)
            {
                metaProgression.OnMetaStateChanged -= RefreshView;
            }

            if (CoopSessionManager.Instance != null)
            {
                CoopSessionManager.Instance.OnCoopStateChanged -= HandleCoopStateChanged;
            }
        }

        private void HandleCoopStateChanged(bool joined, PlayerControlSchemeType scheme) => RefreshView();

        public void SetVisible(bool visible)
        {
            if (hubRoot != null) hubRoot.SetActive(visible);
            if (CoopSessionManager.Instance != null)
            {
                CoopSessionManager.Instance.SetGuildHubJoinListening(visible);
            }
            if (visible) RefreshView();
        }

        private void CycleFamiliar()
        {
            if (metaProgression == null || metaProgression.AllFamiliars.Count == 0) return;
            _familiarIndex = (_familiarIndex + 1) % metaProgression.AllFamiliars.Count;
            FamiliarData fam = metaProgression.AllFamiliars[_familiarIndex];
            if (fam != null) metaProgression.SelectFamiliar(fam.familiarId);
        }

        private void CycleWeaponVariant()
        {
            if (metaProgression == null || metaProgression.AllWeaponVariants.Count == 0) return;
            _weaponIndex = (_weaponIndex + 1) % metaProgression.AllWeaponVariants.Count;
            WeaponVariantData weapon = metaProgression.AllWeaponVariants[_weaponIndex];
            if (weapon == null) return;

            if (!metaProgression.IsWeaponUnlocked(weapon.variantId))
            {
                metaProgression.TryUnlockWeaponVariant(weapon);
            }

            metaProgression.EquipWeaponVariant(weapon.variantId);
        }

        private void HandleRuneButtonClicked(int index)
        {
            if (metaProgression == null || index < 0 || index >= metaProgression.AllRunes.Count) return;
            RuneData rune = metaProgression.AllRunes[index];
            if (rune == null) return;

            if (!metaProgression.IsRuneUnlocked(rune.runeId))
            {
                if (!metaProgression.TryUnlockRune(rune)) return;
            }

            metaProgression.ToggleEquipRune(rune.runeId);
        }

        private void HandleCurseButtonClicked(int index)
        {
            if (metaProgression == null || index < 0 || index >= metaProgression.AllCurses.Count) return;
            CurseData curse = metaProgression.AllCurses[index];
            if (curse != null) metaProgression.ToggleCurse(curse.curseId);
        }

        private void RefreshView()
        {
            if (playerTwoJoinStatusText != null)
            {
                bool coop = CoopSessionManager.Instance != null && CoopSessionManager.Instance.IsCoopActive;
                playerTwoJoinStatusText.text = coop
                    ? string.Format(playerTwoJoinedFormat, CoopSessionManager.Instance.PlayerTwoScheme)
                    : playerTwoPromptFormat;
            }

            if (metaProgression == null) return;

            if (essenceText != null) essenceText.text = metaProgression.ManaEssence.ToString();

            FamiliarData fam = metaProgression.GetSelectedFamiliar();
            if (activeFamiliarText != null && fam != null) activeFamiliarText.text = fam.familiarName;
            if (familiarPreviewPortrait != null && fam != null)
            {
                familiarPreviewPortrait.sprite = fam.bustPortrait;
                familiarPreviewPortrait.enabled = fam.bustPortrait != null;
            }

            if (activeWeaponText != null) activeWeaponText.text = metaProgression.EquippedWeaponVariantId;
            if (activeRunesCountText != null)
            {
                activeRunesCountText.text = $"{metaProgression.EquippedRuneIds.Count}/{SanctuaryMetaProgression.MaxEquippedRunes}";
            }

            if (curseRewardBonusText != null)
            {
                int bonusPct = Mathf.RoundToInt((metaProgression.GetCurseRewardMultiplier() - 1f) * 100f);
                curseRewardBonusText.text = $"+{bonusPct}%";
            }
        }
    }
}
