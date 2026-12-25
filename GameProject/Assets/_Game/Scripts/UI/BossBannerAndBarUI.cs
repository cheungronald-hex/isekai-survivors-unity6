using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using IsekaiSurvivors.Enemies;

namespace IsekaiSurvivors.UI
{
    /// <summary>
    /// Displays the JRPG Boss Intro Banner (with 2D Anime Bust Portrait) and persistent
    /// Demon Lord General HP bar + Phase 2 enrage badge.
    /// </summary>
    public sealed class BossBannerAndBarUI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private WaveDirector waveDirector;

        [Header("Boss Intro Banner")]
        [SerializeField] private GameObject introBannerRoot;
        [SerializeField] private Image bossBustPortraitImage;
        [SerializeField] private Sprite defaultBossPortrait;
        [SerializeField] private TMP_Text bannerBossNameText;
        [SerializeField] private float bannerDisplaySeconds = 2.8f;

        [Header("Persistent Boss Health Bar")]
        [SerializeField] private GameObject bossBarRoot;
        [SerializeField] private Image bossHpFillImage;
        [SerializeField] private TMP_Text bossBarNameText;
        [SerializeField] private GameObject phaseTwoBadge;

        private DemonLordBossController _activeBoss;
        private Coroutine _bannerRoutine;

        private void Awake()
        {
            if (introBannerRoot != null) introBannerRoot.SetActive(false);
            if (bossBarRoot != null) bossBarRoot.SetActive(false);
            if (phaseTwoBadge != null) phaseTwoBadge.SetActive(false);

            if (bossBustPortraitImage != null && defaultBossPortrait != null)
            {
                bossBustPortraitImage.sprite = defaultBossPortrait;
            }
        }

        private void OnEnable()
        {
            if (waveDirector != null)
            {
                waveDirector.OnBossEncounterStarted += HandleBossEncounterStarted;
            }
        }

        private void OnDisable()
        {
            if (waveDirector != null)
            {
                waveDirector.OnBossEncounterStarted -= HandleBossEncounterStarted;
            }

            UnbindActiveBoss();
        }

        private void HandleBossEncounterStarted(EnemyArchetypeData bossData, DemonLordBossController bossController)
        {
            UnbindActiveBoss();
            _activeBoss = bossController;

            string bossName = bossData != null ? bossData.displayName : string.Empty;
            if (bannerBossNameText != null) bannerBossNameText.text = bossName;
            if (bossBarNameText != null) bossBarNameText.text = bossName;

            if (bossBarRoot != null) bossBarRoot.SetActive(true);
            if (bossHpFillImage != null) bossHpFillImage.fillAmount = 1f;
            if (phaseTwoBadge != null) phaseTwoBadge.SetActive(false);

            if (_activeBoss != null)
            {
                _activeBoss.OnBossHealthChanged += HandleBossHealthChanged;
                _activeBoss.OnPhaseChanged += HandleBossPhaseChanged;
                _activeBoss.OnBossDefeated += HandleBossDefeated;
            }

            if (introBannerRoot != null)
            {
                if (_bannerRoutine != null) StopCoroutine(_bannerRoutine);
                _bannerRoutine = StartCoroutine(ShowIntroBannerRoutine());
            }
        }

        private IEnumerator ShowIntroBannerRoutine()
        {
            introBannerRoot.SetActive(true);
            yield return new WaitForSecondsRealtime(bannerDisplaySeconds);
            introBannerRoot.SetActive(false);
            _bannerRoutine = null;
        }

        private void HandleBossHealthChanged(float current, float max)
        {
            if (bossHpFillImage != null)
            {
                bossHpFillImage.fillAmount = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            }
        }

        private void HandleBossPhaseChanged(int newPhase)
        {
            if (phaseTwoBadge != null)
            {
                phaseTwoBadge.SetActive(newPhase >= 2);
            }
        }

        private void HandleBossDefeated()
        {
            if (bossBarRoot != null) bossBarRoot.SetActive(false);
            UnbindActiveBoss();
        }

        private void UnbindActiveBoss()
        {
            if (_activeBoss == null) return;
            _activeBoss.OnBossHealthChanged -= HandleBossHealthChanged;
            _activeBoss.OnPhaseChanged -= HandleBossPhaseChanged;
            _activeBoss.OnBossDefeated -= HandleBossDefeated;
            _activeBoss = null;
        }
    }
}
