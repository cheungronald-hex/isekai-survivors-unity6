using UnityEngine;
using IsekaiSurvivors.Combat;
using IsekaiSurvivors.Core;
using IsekaiSurvivors.Player;
using IsekaiSurvivors.Skills;

namespace IsekaiSurvivors.Combat
{
    /// <summary>
    /// Universal runtime Animator bridge for Heroes, Monsters (Swarm, Ranged, Charger, Tank),
    /// Stage Boss, and Spirit Familiars.
    /// Drives Speed, IsDashing, IsDowned, Attack, Hit, and Dead parameters from live gameplay events.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed class CharacterAnimatorBridge : MonoBehaviour
    {
        public static readonly int SpeedHash = Animator.StringToHash("Speed");
        public static readonly int IsDashingHash = Animator.StringToHash("IsDashing");
        public static readonly int IsDownedHash = Animator.StringToHash("IsDowned");
        public static readonly int AttackTriggerHash = Animator.StringToHash("Attack");
        public static readonly int HitTriggerHash = Animator.StringToHash("Hit");
        public static readonly int DeadBoolHash = Animator.StringToHash("Dead");

        [SerializeField] private Animator targetAnimator;
        [SerializeField] private float speedSmoothing = 12f;

        private PlayerController _playerController;
        private HealthComponent _health;
        private CoopReviveZone _reviveZone;
        private SkillCaster _skillCaster;

        private Vector3 _lastPosition;
        private float _smoothedSpeed;

        private void Awake()
        {
            if (targetAnimator == null) targetAnimator = GetComponent<Animator>();
            _playerController = GetComponent<PlayerController>();
            _health = GetComponent<HealthComponent>();
            _reviveZone = GetComponent<CoopReviveZone>();
            _skillCaster = GetComponent<SkillCaster>();
            _lastPosition = transform.position;
        }

        private void OnEnable()
        {
            _lastPosition = transform.position;
            _smoothedSpeed = 0f;

            if (targetAnimator != null)
            {
                targetAnimator.SetBool(DeadBoolHash, false);
                targetAnimator.SetBool(IsDownedHash, false);
            }

            if (_playerController != null)
            {
                _playerController.OnDashStarted += HandleDashStarted;
                _playerController.OnDashEnded += HandleDashEnded;
            }

            if (_health != null)
            {
                _health.OnHealthChanged += HandleHealthChanged;
                _health.OnDied += HandleDied;
            }

            if (_reviveZone != null)
            {
                _reviveZone.OnPlayerDowned += HandleDowned;
                _reviveZone.OnPlayerRevived += HandleRevived;
            }

            if (_skillCaster != null)
            {
                _skillCaster.OnSkillCast += HandleSkillCast;
            }
        }

        private void OnDisable()
        {
            if (_playerController != null)
            {
                _playerController.OnDashStarted -= HandleDashStarted;
                _playerController.OnDashEnded -= HandleDashEnded;
            }

            if (_health != null)
            {
                _health.OnHealthChanged -= HandleHealthChanged;
                _health.OnDied -= HandleDied;
            }

            if (_reviveZone != null)
            {
                _reviveZone.OnPlayerDowned -= HandleDowned;
                _reviveZone.OnPlayerRevived -= HandleRevived;
            }

            if (_skillCaster != null)
            {
                _skillCaster.OnSkillCast -= HandleSkillCast;
            }
        }

        private void Update()
        {
            if (targetAnimator == null || Time.deltaTime <= 0.0001f) return;

            Vector3 delta = transform.position - _lastPosition;
            delta.y = 0f;
            float instantSpeed = delta.magnitude / Time.deltaTime;
            _lastPosition = transform.position;

            _smoothedSpeed = Mathf.Lerp(_smoothedSpeed, instantSpeed, speedSmoothing * Time.deltaTime);
            targetAnimator.SetFloat(SpeedHash, _smoothedSpeed);
        }

        public void TriggerAttackAnimation()
        {
            if (targetAnimator != null) targetAnimator.SetTrigger(AttackTriggerHash);
        }

        private void HandleDashStarted(Vector3 _)
        {
            if (targetAnimator != null) targetAnimator.SetBool(IsDashingHash, true);
        }

        private void HandleDashEnded()
        {
            if (targetAnimator != null) targetAnimator.SetBool(IsDashingHash, false);
        }

        private void HandleHealthChanged(float current, float max)
        {
            if (targetAnimator != null && current < max && current > 0f)
            {
                targetAnimator.SetTrigger(HitTriggerHash);
            }
        }

        private void HandleDied(DamageInfo _)
        {
            if (targetAnimator != null) targetAnimator.SetBool(DeadBoolHash, true);
        }

        private void HandleDowned(CoopReviveZone _)
        {
            if (targetAnimator != null) targetAnimator.SetBool(IsDownedHash, true);
        }

        private void HandleRevived(CoopReviveZone _)
        {
            if (targetAnimator != null) targetAnimator.SetBool(IsDownedHash, false);
        }

        private void HandleSkillCast(SkillCastContext _)
        {
            TriggerAttackAnimation();
        }
    }
}
