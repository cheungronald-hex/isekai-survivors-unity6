using TMPro;
using UnityEngine;
using UnityEngine.UI;
using IsekaiSurvivors.Combat;
using IsekaiSurvivors.Enemies;
using IsekaiSurvivors.Player;
using IsekaiSurvivors.Skills;

namespace IsekaiSurvivors.UI
{
    /// <summary>
    /// Event-driven JRPG Combat HUD displaying Hero HP, XP/Level, 12-Minute Timer,
    /// Dash cooldown, Obelisk counter, and 6 square auto-cast skill slots.
    /// Zero hardcoded UI strings; all formatting strings are serialized for localization.
    /// </summary>
    public sealed class CombatHudController : MonoBehaviour
    {
        [Header("Gameplay References")]
        [SerializeField] private HealthComponent playerHealth;
        [SerializeField] private PlayerController playerController;
        [SerializeField] private SkillCaster skillCaster;
        [SerializeField] private WaveDirector waveDirector;

        [Header("Bars & Counters")]
        [SerializeField] private Image hpFillImage;
        [SerializeField] private Image xpFillImage;
        [SerializeField] private Image dashCooldownFill;
        [SerializeField] private TMP_Text levelText;
        [SerializeField] private TMP_Text timerText;
        [SerializeField] private TMP_Text obeliskCounterText;

        [Header("6 Square Skill Slots")]
        [SerializeField] private Image[] skillIcons = new Image[SkillCaster.MaxSkillSlots];
        [SerializeField] private Image[] skillCooldownOverlays = new Image[SkillCaster.MaxSkillSlots];

        [Header("Localized Format Templates")]
        [SerializeField] private string levelFormat = "LV {0}";
        [SerializeField] private string timerFormat = "{0:00}:{1:00}";
        [SerializeField] private string obeliskFormat = "{0}/{1}";

        private void OnEnable()
        {
            CombatEvents.OnPlayerXpChanged += HandleXpChanged;

            if (playerHealth != null)
            {
                playerHealth.OnHealthChanged += HandleHealthChanged;
            }

            if (playerController != null)
            {
                playerController.OnDashCooldownChanged += HandleDashCooldownChanged;
            }

            if (skillCaster != null)
            {
                skillCaster.OnSkillEquipped += HandleSkillEquipped;
                RefreshAllSkillIcons();
            }

            if (waveDirector != null)
            {
                waveDirector.OnRunTimerUpdated += HandleTimerUpdated;
                waveDirector.OnObeliskProgressChanged += HandleObeliskProgress;
            }
        }

        private void OnDisable()
        {
            CombatEvents.OnPlayerXpChanged -= HandleXpChanged;

            if (playerHealth != null)
            {
                playerHealth.OnHealthChanged -= HandleHealthChanged;
            }

            if (playerController != null)
            {
                playerController.OnDashCooldownChanged -= HandleDashCooldownChanged;
            }

            if (skillCaster != null)
            {
                skillCaster.OnSkillEquipped -= HandleSkillEquipped;
            }

            if (waveDirector != null)
            {
                waveDirector.OnRunTimerUpdated -= HandleTimerUpdated;
                waveDirector.OnObeliskProgressChanged -= HandleObeliskProgress;
            }
        }

        private void Update()
        {
            if (skillCaster == null)
            {
                return;
            }

            var slots = skillCaster.EquippedSlots;
            for (int i = 0; i < slots.Count && i < skillCooldownOverlays.Length; i++)
            {
                if (skillCooldownOverlays[i] != null)
                {
                    skillCooldownOverlays[i].fillAmount = slots[i].NormalizedCooldown;
                }
            }
        }

        private void HandleHealthChanged(float current, float max)
        {
            if (hpFillImage != null)
            {
                hpFillImage.fillAmount = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            }
        }

        private void HandleXpChanged(int currentXp, int xpToNext, int level)
        {
            if (xpFillImage != null)
            {
                xpFillImage.fillAmount = xpToNext > 0 ? Mathf.Clamp01((float)currentXp / xpToNext) : 0f;
            }

            if (levelText != null)
            {
                levelText.text = string.Format(levelFormat, level);
            }
        }

        private void HandleDashCooldownChanged(float normalizedRemaining)
        {
            if (dashCooldownFill != null)
            {
                dashCooldownFill.fillAmount = normalizedRemaining;
            }
        }

        private void HandleTimerUpdated(float elapsedSeconds)
        {
            if (timerText == null)
            {
                return;
            }

            int totalSec = Mathf.FloorToInt(elapsedSeconds);
            int mins = totalSec / 60;
            int secs = totalSec % 60;
            timerText.text = string.Format(timerFormat, mins, secs);
        }

        private void HandleObeliskProgress(int destroyed, int total)
        {
            if (obeliskCounterText != null)
            {
                obeliskCounterText.text = string.Format(obeliskFormat, destroyed, total);
            }
        }

        private void HandleSkillEquipped(int slotIndex, SkillData data)
        {
            if (slotIndex >= 0 && slotIndex < skillIcons.Length && skillIcons[slotIndex] != null && data != null)
            {
                skillIcons[slotIndex].sprite = data.icon;
                skillIcons[slotIndex].enabled = data.icon != null;
            }
        }

        private void RefreshAllSkillIcons()
        {
            var slots = skillCaster.EquippedSlots;
            for (int i = 0; i < slots.Count; i++)
            {
                HandleSkillEquipped(i, slots[i].Data);
            }
        }
    }
}
