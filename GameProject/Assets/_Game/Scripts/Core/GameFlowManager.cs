using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using IsekaiSurvivors.Combat;
using IsekaiSurvivors.Enemies;
using IsekaiSurvivors.Familiars;
using IsekaiSurvivors.Player;
using IsekaiSurvivors.Skills;
using IsekaiSurvivors.UI;

namespace IsekaiSurvivors.Core
{
    public enum GameFlowState
    {
        GuildHub,
        ArenaRun,
        Paused,
        RunSummary
    }

    /// <summary>
    /// End-to-end playable state machine:
    /// Guild Hub -> Arena Run -> (Pause Menu) -> Post-Boss Portals -> Run Summary / Extraction -> Guild Hub.
    /// Enforces InputSystemUIInputModule on EventSystem for 100% mouse-free Gamepad/Steam Deck navigation.
    /// </summary>
    public sealed class GameFlowManager : MonoBehaviour
    {
        [Header("Core Systems")]
        [SerializeField] private SanctuaryMetaProgression metaProgression;
        [SerializeField] private RunDirector runDirector;
        [SerializeField] private UpgradeDraftManager upgradeDraftManager;
        [SerializeField] private PlayerController playerController;
        [SerializeField] private HealthComponent playerHealth;
        [SerializeField] private SkillCaster skillCaster;
        [SerializeField] private FamiliarController familiarController;
        [SerializeField] private Transform arenaSpawnPoint;

        [Header("UI Panels")]
        [SerializeField] private GuildHubUI guildHubUI;
        [SerializeField] private GameObject combatHudRoot;
        [SerializeField] private GameObject pauseMenuRoot;
        [SerializeField] private MenuFocusHelper pauseMenuFocusHelper;
        [SerializeField] private Button resumeFromPauseButton;
        [SerializeField] private Button abandonRunButton;
        [SerializeField] private RunSummaryUI runSummaryUI;

        public GameFlowState CurrentState { get; private set; } = GameFlowState.GuildHub;

        public event Action<GameFlowState> OnStateChanged;

        private void Awake()
        {
            EnsureInputSystemUiModule();

            if (resumeFromPauseButton != null) resumeFromPauseButton.onClick.AddListener(ResumeRun);
            if (abandonRunButton != null) abandonRunButton.onClick.AddListener(AbandonToHub);
        }

        private void OnEnable()
        {
            if (guildHubUI != null) guildHubUI.OnStartRunClicked += StartArenaRun;
            if (runSummaryUI != null) runSummaryUI.OnReturnToHubClicked += EnterGuildHub;
            if (runDirector != null) runDirector.OnRunFinished += HandleRunFinished;
            if (playerController != null) playerController.OnPausePressed += HandlePausePressed;
        }

        private void OnDisable()
        {
            if (guildHubUI != null) guildHubUI.OnStartRunClicked -= StartArenaRun;
            if (runSummaryUI != null) runSummaryUI.OnReturnToHubClicked -= EnterGuildHub;
            if (runDirector != null) runDirector.OnRunFinished -= HandleRunFinished;
            if (playerController != null) playerController.OnPausePressed -= HandlePausePressed;
        }

        private void Start()
        {
            EnterGuildHub();
        }

        public void EnterGuildHub()
        {
            CurrentState = GameFlowState.GuildHub;
            Time.timeScale = 0f;

            if (runDirector != null) runDirector.StopRun();
            if (combatHudRoot != null) combatHudRoot.SetActive(false);
            if (pauseMenuRoot != null) pauseMenuRoot.SetActive(false);
            if (runSummaryUI != null) runSummaryUI.Hide();
            if (guildHubUI != null) guildHubUI.SetVisible(true);

            OnStateChanged?.Invoke(CurrentState);
        }

        public void StartArenaRun()
        {
            CurrentState = GameFlowState.ArenaRun;
            Time.timeScale = 1f;

            if (guildHubUI != null) guildHubUI.SetVisible(false);
            if (pauseMenuRoot != null) pauseMenuRoot.SetActive(false);
            if (runSummaryUI != null) runSummaryUI.Hide();
            if (combatHudRoot != null) combatHudRoot.SetActive(true);

            if (playerController != null && arenaSpawnPoint != null)
            {
                playerController.transform.SetPositionAndRotation(arenaSpawnPoint.position, Quaternion.identity);
            }

            if (upgradeDraftManager != null)
            {
                upgradeDraftManager.ResetRunDraftState();
            }

            float curseHp = 1f;
            float curseReward = 1f;
            if (metaProgression != null)
            {
                metaProgression.ApplyMetaBonusesToRun(playerController, playerHealth, skillCaster, familiarController);
                curseHp = metaProgression.GetCurseEnemyHealthMultiplier();
                curseReward = metaProgression.GetCurseRewardMultiplier();
            }

            if (CoopSessionManager.Instance != null)
            {
                curseHp *= CoopSessionManager.Instance.DifficultyScalingMultiplier;
            }

            if (runDirector != null)
            {
                runDirector.BeginNewRun(curseHp, curseReward);
            }

            OnStateChanged?.Invoke(CurrentState);
        }

        public void ResumeRun()
        {
            if (CurrentState != GameFlowState.Paused) return;

            CurrentState = GameFlowState.ArenaRun;
            if (pauseMenuRoot != null) pauseMenuRoot.SetActive(false);
            Time.timeScale = 1f;
            OnStateChanged?.Invoke(CurrentState);
        }

        private void HandlePausePressed()
        {
            if (upgradeDraftManager != null && upgradeDraftManager.IsDraftOpen) return;

            if (CurrentState == GameFlowState.ArenaRun)
            {
                CurrentState = GameFlowState.Paused;
                Time.timeScale = 0f;
                if (pauseMenuRoot != null) pauseMenuRoot.SetActive(true);
                if (pauseMenuFocusHelper != null) pauseMenuFocusHelper.FocusDefault();
                OnStateChanged?.Invoke(CurrentState);
            }
            else if (CurrentState == GameFlowState.Paused)
            {
                ResumeRun();
            }
        }

        private void AbandonToHub()
        {
            EnterGuildHub();
        }

        private void HandleRunFinished(RunSummaryData summary)
        {
            CurrentState = GameFlowState.RunSummary;
            Time.timeScale = 0f;

            if (metaProgression != null)
            {
                metaProgression.AwardRunRewards(summary.SoulstonesEarned, summary.Extracted);
            }

            if (combatHudRoot != null) combatHudRoot.SetActive(false);
            if (pauseMenuRoot != null) pauseMenuRoot.SetActive(false);
            if (runSummaryUI != null) runSummaryUI.ShowSummary(in summary);

            OnStateChanged?.Invoke(CurrentState);
        }

        private static void EnsureInputSystemUiModule()
        {
            EventSystem es = EventSystem.current;
            if (es == null)
            {
                var esObj = new GameObject("EventSystem");
                es = esObj.AddComponent<EventSystem>();
            }

            if (es.TryGetComponent<StandaloneInputModule>(out var legacyModule))
            {
                Destroy(legacyModule);
            }

            if (!es.TryGetComponent<InputSystemUIInputModule>(out _))
            {
                es.gameObject.AddComponent<InputSystemUIInputModule>();
            }
        }
    }
}
