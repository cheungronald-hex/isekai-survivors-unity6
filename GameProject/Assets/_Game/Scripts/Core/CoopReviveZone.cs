using System;
using UnityEngine;
using IsekaiSurvivors.Combat;
using IsekaiSurvivors.Player;

namespace IsekaiSurvivors.Core
{
    /// <summary>
    /// 2-Player Co-Op Downed &amp; 3-second Magic-Circle Revive mechanic.
    /// When a hero reaches 0 HP during 2P Co-Op, they enter a Downed state with a glowing revive ring.
    /// Their partner standing inside the ring for 3.0s revives them at 50% HP.
    /// </summary>
    [RequireComponent(typeof(HealthComponent))]
    public sealed class CoopReviveZone : MonoBehaviour
    {
        [SerializeField] private float reviveRadius = 3.2f;
        [SerializeField] private float reviveDurationSeconds = 3.0f;
        [SerializeField] private float reviveHealthFraction = 0.50f;
        [SerializeField] private GameObject reviveMagicCircleVisual;

        private HealthComponent _health;
        private PlayerController _playerController;
        private CoopReviveZone _partner;
        private bool _isDowned;
        private float _reviveElapsed;

        public bool IsDowned => _isDowned;
        public float ReviveProgressNormalized => reviveDurationSeconds > 0f ? Mathf.Clamp01(_reviveElapsed / reviveDurationSeconds) : 0f;

        public event Action<CoopReviveZone> OnPlayerDowned;
        public event Action<CoopReviveZone> OnPlayerRevived;
        public event Action<float> OnReviveProgressChanged;

        private void Awake()
        {
            _health = GetComponent<HealthComponent>();
            _playerController = GetComponent<PlayerController>();
            if (reviveMagicCircleVisual != null) reviveMagicCircleVisual.SetActive(false);
        }

        private void OnEnable()
        {
            _health.OnBeforeDamageIntercept += HandleLethalInterceptInCoop;
        }

        private void OnDisable()
        {
            _health.OnBeforeDamageIntercept -= HandleLethalInterceptInCoop;
        }

        public void SetPartner(CoopReviveZone partner) => _partner = partner;

        public void ResetState()
        {
            _isDowned = false;
            _reviveElapsed = 0f;
            if (_playerController != null) _playerController.enabled = true;
            if (reviveMagicCircleVisual != null) reviveMagicCircleVisual.SetActive(false);
        }

        private bool HandleLethalInterceptInCoop(DamageInfo incoming)
        {
            if (_isDowned) return true; // Ignore hits while downed

            bool coopActive = CoopSessionManager.Instance != null && CoopSessionManager.Instance.IsCoopActive;
            if (!coopActive || _partner == null || _partner.IsDowned)
            {
                // Solo mode or both heroes downed -> allow normal death/run end
                return false;
            }

            if (incoming.Amount >= _health.CurrentHealth)
            {
                EnterDownedState();
                return true;
            }

            return false;
        }

        private void EnterDownedState()
        {
            _isDowned = true;
            _reviveElapsed = 0f;
            if (_playerController != null) _playerController.enabled = false;
            if (reviveMagicCircleVisual != null) reviveMagicCircleVisual.SetActive(true);
            OnPlayerDowned?.Invoke(this);
        }

        private void Update()
        {
            if (!_isDowned || _partner == null || _partner.IsDowned) return;

            Vector3 diff = _partner.transform.position - transform.position;
            diff.y = 0f;
            bool partnerInside = diff.sqrMagnitude <= reviveRadius * reviveRadius;

            if (partnerInside)
            {
                _reviveElapsed += Time.deltaTime;
                OnReviveProgressChanged?.Invoke(ReviveProgressNormalized);

                if (_reviveElapsed >= reviveDurationSeconds)
                {
                    CompleteRevive();
                }
            }
            else if (_reviveElapsed > 0f)
            {
                _reviveElapsed = Mathf.Max(0f, _reviveElapsed - Time.deltaTime * 0.5f);
                OnReviveProgressChanged?.Invoke(ReviveProgressNormalized);
            }
        }

        private void CompleteRevive()
        {
            _isDowned = false;
            _reviveElapsed = 0f;
            if (_playerController != null) _playerController.enabled = true;
            if (reviveMagicCircleVisual != null) reviveMagicCircleVisual.SetActive(false);

            _health.Heal(_health.MaxHealth * reviveHealthFraction);
            OnReviveProgressChanged?.Invoke(0f);
            OnPlayerRevived?.Invoke(this);
        }
    }
}
