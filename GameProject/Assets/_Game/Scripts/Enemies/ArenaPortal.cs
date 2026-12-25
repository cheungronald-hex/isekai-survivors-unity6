using System;
using UnityEngine;
using IsekaiSurvivors.Core;
using IsekaiSurvivors.Player;
using IsekaiSurvivors.UI;

namespace IsekaiSurvivors.Enemies
{
    public enum PostBossPortalType
    {
        Blue_Extract,         // End run & bank all Soulstones/Materials
        Yellow_EndlessCycle,  // CycleCount + 1, reset Kill Gauge, scaled horde
        Red_OverlordBossRush  // CycleCount + 1, multiple simultaneous Demon Lord bosses
    }

    /// <summary>
    /// Interactive anime magic portal spawned after defeating the Stage Boss.
    /// Shows a dynamic [E]/[X] prompt when the player approaches and triggers on Interact.
    /// </summary>
    public sealed class ArenaPortal : MonoBehaviour
    {
        [SerializeField] private PostBossPortalType portalType = PostBossPortalType.Blue_Extract;
        [SerializeField] private float interactRadius = 3.0f;
        [SerializeField] private GameObject promptCanvasRoot;
        [SerializeField] private DynamicPromptLabel promptLabel;
        [SerializeField] private string promptFormat = "{0} Enter Portal";

        private PlayerController _playerController;
        private bool _playerInRange;

        public PostBossPortalType PortalType => portalType;

        public event Action<PostBossPortalType> OnPortalEntered;

        public void Initialize(PostBossPortalType type, PlayerController player, string displayLabelFormat)
        {
            portalType = type;
            _playerController = player;
            promptFormat = displayLabelFormat;
            _playerInRange = false;

            if (promptLabel != null)
            {
                promptLabel.Configure(PromptActionKey.Interact, promptFormat);
            }

            if (promptCanvasRoot != null)
            {
                promptCanvasRoot.SetActive(false);
            }

            if (_playerController != null)
            {
                _playerController.OnInteractPressed += HandleInteractPressed;
            }
        }

        private void OnDisable()
        {
            if (_playerController != null)
            {
                _playerController.OnInteractPressed -= HandleInteractPressed;
            }
        }

        private void Update()
        {
            if (_playerController == null) return;

            Vector3 diff = _playerController.transform.position - transform.position;
            diff.y = 0f;
            bool inRange = diff.sqrMagnitude <= interactRadius * interactRadius;

            if (inRange != _playerInRange)
            {
                _playerInRange = inRange;
                if (promptCanvasRoot != null)
                {
                    promptCanvasRoot.SetActive(_playerInRange);
                }

                if (_playerInRange && promptLabel != null)
                {
                    promptLabel.Refresh();
                }
            }
        }

        private void HandleInteractPressed()
        {
            if (!_playerInRange) return;
            OnPortalEntered?.Invoke(portalType);
        }
    }
}
