using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using IsekaiSurvivors.Core;

namespace IsekaiSurvivors.UI
{
    /// <summary>
    /// Controller-first JRPG 3-Choice Level-Up Draft UI featuring:
    /// - Hero 2D Anime Bust Portrait
    /// - MenuFocusHelper automatic gamepad navigation
    /// - Reroll ([LB]/[R]), Lock ([RB]/[L]), and Banish ([Y]/[B]) buttons + gamepad shortcuts.
    /// </summary>
    [RequireComponent(typeof(MenuFocusHelper))]
    public sealed class LevelUpDraftUI : MonoBehaviour
    {
        [Serializable]
        public sealed class CardSlotView
        {
            public GameObject root;
            public Button selectButton;
            public Image rarityFrame;
            public Image iconImage;
            public GameObject lockedBadge;
            public TMP_Text titleText;
            public TMP_Text descriptionText;
            public TMP_Text rarityText;
        }

        [Header("References")]
        [SerializeField] private UpgradeDraftManager draftManager;
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private Image heroBustPortraitImage;
        [SerializeField] private Sprite defaultHeroPortrait;
        [SerializeField] private CardSlotView[] cardSlots = new CardSlotView[UpgradeDraftManager.ChoicesPerDraft];

        [Header("Draft Manipulation Controls")]
        [SerializeField] private Button rerollButton;
        [SerializeField] private Button lockButton;
        [SerializeField] private Button banishButton;
        [SerializeField] private TMP_Text rerollCountText;
        [SerializeField] private TMP_Text lockCountText;
        [SerializeField] private TMP_Text banishCountText;

        [Header("Gamepad / Keyboard Shortcut Actions")]
        [SerializeField] private TMP_Text activeDraftPlayerLabel;
        [SerializeField] private InputActionReference draftSelect1Action;
        [SerializeField] private InputActionReference draftSelect2Action;
        [SerializeField] private InputActionReference draftSelect3Action;
        [SerializeField] private InputActionReference rerollAction;
        [SerializeField] private InputActionReference lockAction;
        [SerializeField] private InputActionReference banishAction;

        [Header("Rarity Frame Colors")]
        [SerializeField] private Color commonColor = new Color(0.75f, 0.80f, 0.88f);
        [SerializeField] private Color uncommonColor = new Color(0.28f, 0.88f, 0.48f);
        [SerializeField] private Color rareColor = new Color(0.20f, 0.72f, 1.0f);
        [SerializeField] private Color epicColor = new Color(0.76f, 0.35f, 1.0f);
        [SerializeField] private Color legendaryColor = new Color(1.0f, 0.78f, 0.18f);

        private MenuFocusHelper _focusHelper;

        private void Awake()
        {
            _focusHelper = GetComponent<MenuFocusHelper>();

            if (heroBustPortraitImage != null && defaultHeroPortrait != null)
            {
                heroBustPortraitImage.sprite = defaultHeroPortrait;
            }

            for (int i = 0; i < cardSlots.Length; i++)
            {
                int index = i;
                if (cardSlots[i]?.selectButton != null)
                {
                    cardSlots[i].selectButton.onClick.AddListener(() => OnCardClicked(index));
                }
            }

            if (rerollButton != null) rerollButton.onClick.AddListener(HandleRerollRequested);
            if (lockButton != null) lockButton.onClick.AddListener(HandleLockFocusedCard);
            if (banishButton != null) banishButton.onClick.AddListener(HandleBanishFocusedCard);

            if (panelRoot != null)
            {
                panelRoot.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (draftManager != null)
            {
                draftManager.OnDraftPresented += HandleDraftPresented;
                draftManager.OnDraftStateUpdated += RefreshManipulationCounters;
                draftManager.OnDraftClosed += HandleDraftClosed;
            }

            BindAction(draftSelect1Action, OnDraftSelect1);
            BindAction(draftSelect2Action, OnDraftSelect2);
            BindAction(draftSelect3Action, OnDraftSelect3);
            BindAction(rerollAction, OnRerollShortcut);
            BindAction(lockAction, OnLockShortcut);
            BindAction(banishAction, OnBanishShortcut);
        }

        private void OnDisable()
        {
            if (draftManager != null)
            {
                draftManager.OnDraftPresented -= HandleDraftPresented;
                draftManager.OnDraftStateUpdated -= RefreshManipulationCounters;
                draftManager.OnDraftClosed -= HandleDraftClosed;
            }

            UnbindAction(draftSelect1Action, OnDraftSelect1);
            UnbindAction(draftSelect2Action, OnDraftSelect2);
            UnbindAction(draftSelect3Action, OnDraftSelect3);
            UnbindAction(rerollAction, OnRerollShortcut);
            UnbindAction(lockAction, OnLockShortcut);
            UnbindAction(banishAction, OnBanishShortcut);
        }

        private void OnDraftSelect1(InputAction.CallbackContext _) => TryQuickSelect(0);
        private void OnDraftSelect2(InputAction.CallbackContext _) => TryQuickSelect(1);
        private void OnDraftSelect3(InputAction.CallbackContext _) => TryQuickSelect(2);

        private void TryQuickSelect(int index)
        {
            if (draftManager != null && draftManager.IsDraftOpen)
            {
                OnCardClicked(index);
            }
        }

        private void HandleDraftPresented(IReadOnlyList<UpgradeCardData> choices)
        {
            if (panelRoot != null)
            {
                panelRoot.SetActive(true);
            }

            if (activeDraftPlayerLabel != null)
            {
                int turn = CoopSessionManager.Instance != null ? CoopSessionManager.Instance.AdvanceDraftPlayerTurn() : 0;
                activeDraftPlayerLabel.text = turn == 1 ? "PLAYER 2 DRAFT" : "PLAYER 1 DRAFT";
            }

            for (int i = 0; i < cardSlots.Length; i++)
            {
                CardSlotView slot = cardSlots[i];
                if (slot == null) continue;

                bool hasChoice = i < choices.Count && choices[i] != null;
                if (slot.root != null) slot.root.SetActive(hasChoice);
                if (!hasChoice) continue;

                UpgradeCardData card = choices[i];
                if (slot.iconImage != null)
                {
                    slot.iconImage.sprite = card.icon;
                    slot.iconImage.enabled = card.icon != null;
                }

                if (slot.titleText != null) slot.titleText.text = card.titleKey;
                if (slot.descriptionText != null) slot.descriptionText.text = card.descriptionKey;
                if (slot.rarityText != null) slot.rarityText.text = card.rarity.ToString().ToUpperInvariant();
                if (slot.rarityFrame != null) slot.rarityFrame.color = GetRarityColor(card.rarity);
                if (slot.lockedBadge != null) slot.lockedBadge.SetActive(draftManager != null && draftManager.IsSlotLocked(i));
            }

            RefreshManipulationCounters();

            if (cardSlots.Length > 0 && cardSlots[0]?.selectButton != null)
            {
                _focusHelper.SetDefaultSelectable(cardSlots[0].selectButton);
            }
        }

        private void RefreshManipulationCounters()
        {
            if (draftManager == null) return;

            if (rerollCountText != null) rerollCountText.text = draftManager.RerollCharges.ToString();
            if (lockCountText != null) lockCountText.text = draftManager.LockCharges.ToString();
            if (banishCountText != null) banishCountText.text = draftManager.BanishCharges.ToString();

            if (rerollButton != null) rerollButton.interactable = draftManager.RerollCharges > 0;
            if (banishButton != null) banishButton.interactable = draftManager.BanishCharges > 0;

            for (int i = 0; i < cardSlots.Length; i++)
            {
                if (cardSlots[i]?.lockedBadge != null)
                {
                    cardSlots[i].lockedBadge.SetActive(draftManager.IsSlotLocked(i));
                }
            }
        }

        private void HandleDraftClosed()
        {
            if (panelRoot != null)
            {
                panelRoot.SetActive(false);
            }
        }

        private void OnCardClicked(int choiceIndex) => draftManager?.SelectChoice(choiceIndex);
        private void HandleRerollRequested() => draftManager?.TryReroll();
        private void HandleLockFocusedCard() => draftManager?.TryToggleLock(GetFocusedCardIndex());
        private void HandleBanishFocusedCard() => draftManager?.TryBanish(GetFocusedCardIndex());

        private void OnRerollShortcut(InputAction.CallbackContext _)
        {
            if (draftManager != null && draftManager.IsDraftOpen) HandleRerollRequested();
        }

        private void OnLockShortcut(InputAction.CallbackContext _)
        {
            if (draftManager != null && draftManager.IsDraftOpen) HandleLockFocusedCard();
        }

        private void OnBanishShortcut(InputAction.CallbackContext _)
        {
            if (draftManager != null && draftManager.IsDraftOpen) HandleBanishFocusedCard();
        }

        private int GetFocusedCardIndex()
        {
            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            for (int i = 0; i < cardSlots.Length; i++)
            {
                if (cardSlots[i]?.selectButton != null && cardSlots[i].selectButton.gameObject == selected)
                {
                    return i;
                }
            }

            return 0;
        }

        private static void BindAction(InputActionReference actionRef, Action<InputAction.CallbackContext> callback)
        {
            if (actionRef == null) return;
            actionRef.action.Enable();
            actionRef.action.performed += callback;
        }

        private static void UnbindAction(InputActionReference actionRef, Action<InputAction.CallbackContext> callback)
        {
            if (actionRef == null) return;
            actionRef.action.performed -= callback;
            actionRef.action.Disable();
        }

        private Color GetRarityColor(UpgradeRarity rarity)
        {
            return rarity switch
            {
                UpgradeRarity.Uncommon => uncommonColor,
                UpgradeRarity.Rare => rareColor,
                UpgradeRarity.Epic => epicColor,
                UpgradeRarity.Legendary => legendaryColor,
                _ => commonColor
            };
        }
    }
}
