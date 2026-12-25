using System;
using UnityEngine;
using UnityEngine.InputSystem;
using IsekaiSurvivors.Player;

namespace IsekaiSurvivors.Core
{
    public enum PlayerControlSchemeType
    {
        Keyboard_P1,
        Keyboard_P2,
        Gamepad
    }

    /// <summary>
    /// Manages 1P / 2P Local Co-Op session state:
    /// - Guild Hub Player 2 Join Slot (Press [A/Start] on 2nd Gamepad or [IJKL/Enter] on shared keyboard)
    /// - Secondary cel-shaded outfit tint on Player 2 for clear top-down readability
    /// - Alternating P1 / P2 Level-Up Draft turns
    /// - 1.5x enemy/boss HP scaling when 2P Co-Op is active
    /// - Shared camera target registration &amp; partner revive linking.
    /// </summary>
    public sealed class CoopSessionManager : MonoBehaviour
    {
        public static CoopSessionManager Instance { get; private set; }

        public const float CoopEnemyScaleMultiplier = 1.5f;

        [Header("Player References")]
        [SerializeField] private PlayerController playerOne;
        [SerializeField] private PlayerController playerTwo;
        [SerializeField] private CoopReviveZone playerOneRevive;
        [SerializeField] private CoopReviveZone playerTwoRevive;
        [SerializeField] private CoopSharedCamera sharedCamera;

        [Header("Player 2 Cel-Shaded Visual Tint")]
        [SerializeField] private Color playerTwoOutfitTint = new Color(0.85f, 0.24f, 0.34f, 1f); // Crimson-Gold Hero Variant

        private bool _isCoopActive;
        private bool _joinListeningEnabled;
        private int _activeDraftPlayerIndex; // 0 = P1, 1 = P2
        private PlayerControlSchemeType _playerTwoScheme = PlayerControlSchemeType.Keyboard_P2;

        public bool IsCoopActive => _isCoopActive;
        public float DifficultyScalingMultiplier => _isCoopActive ? CoopEnemyScaleMultiplier : 1.0f;
        public int ActiveDraftPlayerIndex => _isCoopActive ? _activeDraftPlayerIndex : 0;
        public PlayerControlSchemeType PlayerTwoScheme => _playerTwoScheme;
        public PlayerController PlayerOne => playerOne;
        public PlayerController PlayerTwo => playerTwo;

        public event Action<bool, PlayerControlSchemeType> OnCoopStateChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            if (playerTwo != null)
            {
                playerTwo.gameObject.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void SetGuildHubJoinListening(bool listening)
        {
            _joinListeningEnabled = listening;
        }

        private void Update()
        {
            if (!_joinListeningEnabled) return;

            // Detect shared keyboard P2 join: I/J/K/L or Enter
            Keyboard kb = Keyboard.current;
            if (kb != null && !_isCoopActive)
            {
                if (kb.iKey.wasPressedThisFrame || kb.jKey.wasPressedThisFrame ||
                    kb.kKey.wasPressedThisFrame || kb.lKey.wasPressedThisFrame ||
                    kb.enterKey.wasPressedThisFrame)
                {
                    JoinPlayerTwo(PlayerControlSchemeType.Keyboard_P2);
                    return;
                }
            }

            // Detect 2nd Gamepad join: [A / South] or [Start]
            if (!_isCoopActive && Gamepad.all.Count >= 2)
            {
                Gamepad secondPad = Gamepad.all[1];
                if (secondPad.buttonSouth.wasPressedThisFrame || secondPad.startButton.wasPressedThisFrame)
                {
                    JoinPlayerTwo(PlayerControlSchemeType.Gamepad);
                }
            }
        }

        public void JoinPlayerTwo(PlayerControlSchemeType scheme)
        {
            _isCoopActive = true;
            _playerTwoScheme = scheme;
            _activeDraftPlayerIndex = 0;

            if (playerTwo != null)
            {
                playerTwo.gameObject.SetActive(true);
                ApplyPlayerTwoOutfitTint(playerTwo.gameObject);
            }

            if (playerOneRevive != null && playerTwoRevive != null)
            {
                playerOneRevive.SetPartner(playerTwoRevive);
                playerTwoRevive.SetPartner(playerOneRevive);
            }

            if (sharedCamera != null)
            {
                sharedCamera.SetTargets(playerOne != null ? playerOne.transform : null, playerTwo != null ? playerTwo.transform : null);
            }

            OnCoopStateChanged?.Invoke(true, _playerTwoScheme);
        }

        public void LeavePlayerTwo()
        {
            _isCoopActive = false;
            _activeDraftPlayerIndex = 0;

            if (playerTwo != null)
            {
                playerTwo.gameObject.SetActive(false);
            }

            if (sharedCamera != null)
            {
                sharedCamera.SetTargets(playerOne != null ? playerOne.transform : null, null);
            }

            OnCoopStateChanged?.Invoke(false, _playerTwoScheme);
        }

        /// <summary>
        /// Alternates Level-Up Draft ownership between P1 (0) and P2 (1) in 2P Co-Op.
        /// </summary>
        public int AdvanceDraftPlayerTurn()
        {
            if (!_isCoopActive) return 0;
            int current = _activeDraftPlayerIndex;
            _activeDraftPlayerIndex = (_activeDraftPlayerIndex + 1) % 2;
            return current;
        }

        public Transform GetNearestLivingPlayer(Vector3 fromPosition)
        {
            bool p1Alive = playerOne != null && playerOne.gameObject.activeInHierarchy &&
                           (playerOneRevive == null || !playerOneRevive.IsDowned);
            bool p2Alive = _isCoopActive && playerTwo != null && playerTwo.gameObject.activeInHierarchy &&
                           (playerTwoRevive == null || !playerTwoRevive.IsDowned);

            if (p1Alive && !p2Alive) return playerOne.transform;
            if (p2Alive && !p1Alive) return playerTwo.transform;
            if (!p1Alive && !p2Alive) return playerOne != null ? playerOne.transform : null;

            float d1 = (playerOne.transform.position - fromPosition).sqrMagnitude;
            float d2 = (playerTwo.transform.position - fromPosition).sqrMagnitude;
            return d2 < d1 ? playerTwo.transform : playerOne.transform;
        }

        private void ApplyPlayerTwoOutfitTint(GameObject p2Root)
        {
            int baseColorId = Shader.PropertyToID("_BaseColor");
            var mpb = new MaterialPropertyBlock();
            Renderer[] renderers = p2Root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetColor(baseColorId, playerTwoOutfitTint);
                r.SetPropertyBlock(mpb);
            }
        }
    }
}
