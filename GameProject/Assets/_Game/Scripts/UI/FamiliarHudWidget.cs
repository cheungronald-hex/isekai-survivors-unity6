using TMPro;
using UnityEngine;
using UnityEngine.UI;
using IsekaiSurvivors.Familiars;

namespace IsekaiSurvivors.UI
{
    /// <summary>
    /// Displays the equipped Chibi Spirit Familiar's 2D bust portrait, radial evolution ring,
    /// and Stage I / II / III badge next to the player's HP/XP HUD.
    /// </summary>
    public sealed class FamiliarHudWidget : MonoBehaviour
    {
        [SerializeField] private FamiliarController familiarController;
        [SerializeField] private GameObject widgetRoot;
        [SerializeField] private Image portraitImage;
        [SerializeField] private Image evolutionRingFill;
        [SerializeField] private TMP_Text stageBadgeText;
        [SerializeField] private string[] stageLabels = { "I", "II", "III" };

        private void OnEnable()
        {
            if (familiarController != null)
            {
                familiarController.OnFamiliarInitialized += HandleInitialized;
                familiarController.OnFamiliarEvolved += HandleEvolved;
                familiarController.OnEvolutionGaugeChanged += HandleGaugeChanged;

                if (familiarController.HasEquippedFamiliar)
                {
                    HandleInitialized(familiarController.EquippedFamiliar, familiarController.CurrentStage);
                }
            }
        }

        private void OnDisable()
        {
            if (familiarController != null)
            {
                familiarController.OnFamiliarInitialized -= HandleInitialized;
                familiarController.OnFamiliarEvolved -= HandleEvolved;
                familiarController.OnEvolutionGaugeChanged -= HandleGaugeChanged;
            }
        }

        private void HandleInitialized(FamiliarData data, FamiliarEvolutionStage stage)
        {
            if (widgetRoot != null)
            {
                widgetRoot.SetActive(data != null);
            }

            if (data == null) return;

            if (portraitImage != null)
            {
                portraitImage.sprite = data.bustPortrait;
                portraitImage.enabled = data.bustPortrait != null;
            }

            UpdateStageBadge(stage);
            if (evolutionRingFill != null)
            {
                evolutionRingFill.fillAmount = familiarController.EvolutionProgressNormalized;
            }
        }

        private void HandleEvolved(FamiliarEvolutionStage stage)
        {
            UpdateStageBadge(stage);
        }

        private void HandleGaugeChanged(float normalized, FamiliarEvolutionStage stage)
        {
            if (evolutionRingFill != null)
            {
                evolutionRingFill.fillAmount = normalized;
            }

            UpdateStageBadge(stage);
        }

        private void UpdateStageBadge(FamiliarEvolutionStage stage)
        {
            if (stageBadgeText == null) return;
            int idx = Mathf.Clamp((int)stage, 0, stageLabels.Length - 1);
            stageBadgeText.text = stageLabels[idx];
        }
    }
}
