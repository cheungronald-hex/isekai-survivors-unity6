using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using IsekaiSurvivors.Enemies;

namespace IsekaiSurvivors.UI
{
    /// <summary>
    /// Controller-navigable Post-Boss Extraction / Defeat Run Summary screen.
    /// Displays Cycle Reached, Total Kills, Bosses Defeated, Duration, and banked Soulstones.
    /// </summary>
    [RequireComponent(typeof(MenuFocusHelper))]
    public sealed class RunSummaryUI : MonoBehaviour
    {
        [SerializeField] private GameObject summaryRoot;
        [SerializeField] private TMP_Text outcomeHeaderText;
        [SerializeField] private TMP_Text cycleText;
        [SerializeField] private TMP_Text killsText;
        [SerializeField] private TMP_Text bossesText;
        [SerializeField] private TMP_Text soulstonesText;
        [SerializeField] private Button returnToHubButton;

        [Header("Localized Labels")]
        [SerializeField] private string extractedLabel = "EXTRACTION COMPLETE";
        [SerializeField] private string defeatedLabel = "HERO FALLEN";

        public event Action OnReturnToHubClicked;

        private MenuFocusHelper _focusHelper;

        private void Awake()
        {
            _focusHelper = GetComponent<MenuFocusHelper>();
            if (returnToHubButton != null)
            {
                returnToHubButton.onClick.AddListener(() => OnReturnToHubClicked?.Invoke());
            }

            if (summaryRoot != null) summaryRoot.SetActive(false);
        }

        public void ShowSummary(in RunSummaryData summary)
        {
            if (summaryRoot != null) summaryRoot.SetActive(true);
            if (outcomeHeaderText != null) outcomeHeaderText.text = summary.Extracted ? extractedLabel : defeatedLabel;
            if (cycleText != null) cycleText.text = summary.CycleReached.ToString();
            if (killsText != null) killsText.text = summary.TotalKills.ToString();
            if (bossesText != null) bossesText.text = summary.BossesDefeated.ToString();
            if (soulstonesText != null) soulstonesText.text = $"+{summary.SoulstonesEarned}";

            if (returnToHubButton != null)
            {
                _focusHelper.SetDefaultSelectable(returnToHubButton);
            }
        }

        public void Hide()
        {
            if (summaryRoot != null) summaryRoot.SetActive(false);
        }
    }
}
