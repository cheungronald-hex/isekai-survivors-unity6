using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace IsekaiSurvivors.Player
{
    /// <summary>
    /// Isometric top-down player movement and short-cooldown Dash with invulnerability frames.
    /// Uses Unity's New Input System (InputActionReference) and exposes C# events for VFX/UI.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerController : MonoBehaviour
    {
        [Header("Input Actions (New Input System)")]
        [SerializeField] private InputActionReference moveAction;
        [SerializeField] private InputActionReference aimAction;
        [SerializeField] private InputActionReference dashAction;
        [SerializeField] private InputActionReference interactAction;
        [SerializeField] private InputActionReference pauseAction;

        [Header("Movement")]
        [SerializeField] private float baseMoveSpeed = 7.5f;
        [SerializeField] private float rotationSpeed = 720f;
        [SerializeField] private float gravity = -25f;

        [Header("Dash & Invulnerability")]
        [SerializeField] private float dashDistance = 5.5f;
        [SerializeField] private float dashDuration = 0.18f;
        [SerializeField] private float dashCooldown = 2.0f;
        [SerializeField] private float dashInvulnerabilityPadding = 0.05f;

        [Header("Camera Reference")]
        [SerializeField] private Transform cameraTransform;

        private CharacterController _controller;
        private Vector2 _moveInput;
        private Vector2 _aimInput;
        private Vector3 _lastMoveDirection = Vector3.forward;
        private Vector3 _aimDirectionOverride = Vector3.forward;
        private Vector3 _dashDirection = Vector3.forward;
        private float _verticalVelocity;
        private float _dashTimer;
        private float _dashCooldownTimer;
        private float _invulnerabilityTimer;
        private float _moveSpeedMultiplier = 1f;
        private float _tempHasteMultiplier = 1f;
        private float _tempHasteTimer;

        public bool IsDashing => _dashTimer > 0f;
        public bool IsInvulnerable => _invulnerabilityTimer > 0f;
        public float DashCooldownNormalized => dashCooldown > 0f ? Mathf.Clamp01(_dashCooldownTimer / dashCooldown) : 0f;
        public Vector3 FacingDirection => HasAimOverride ? _aimDirectionOverride : _lastMoveDirection;
        public bool HasAimOverride => _aimInput.sqrMagnitude > 0.09f;
        public Vector3 AimDirection => HasAimOverride ? _aimDirectionOverride : _lastMoveDirection;

        public event Action<Vector3> OnDashStarted;
        public event Action OnDashEnded;
        public event Action<float> OnDashCooldownChanged;
        public event Action OnInteractPressed;
        public event Action OnPausePressed;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            if (cameraTransform == null && Camera.main != null)
            {
                cameraTransform = Camera.main.transform;
            }
        }

        private void OnEnable()
        {
            moveAction?.action.Enable();
            aimAction?.action.Enable();

            if (dashAction != null)
            {
                dashAction.action.Enable();
                dashAction.action.performed += HandleDashPerformed;
            }

            if (interactAction != null)
            {
                interactAction.action.Enable();
                interactAction.action.performed += HandleInteractPerformed;
            }

            if (pauseAction != null)
            {
                pauseAction.action.Enable();
                pauseAction.action.performed += HandlePausePerformed;
            }
        }

        private void OnDisable()
        {
            if (dashAction != null)
            {
                dashAction.action.performed -= HandleDashPerformed;
                dashAction.action.Disable();
            }

            if (interactAction != null)
            {
                interactAction.action.performed -= HandleInteractPerformed;
                interactAction.action.Disable();
            }

            if (pauseAction != null)
            {
                pauseAction.action.performed -= HandlePausePerformed;
                pauseAction.action.Disable();
            }

            moveAction?.action.Disable();
            aimAction?.action.Disable();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            ReadMoveAndAimInput();
            UpdateTimers(dt);
            ApplyMovement(dt);
        }

        /// <summary>
        /// Refunds a percentage (0..1) of the Dash cooldown (used by synergies like Blade Waltz).
        /// </summary>
        public void RefundDashCooldown(float fraction)
        {
            if (_dashCooldownTimer <= 0f || fraction <= 0f)
            {
                return;
            }

            _dashCooldownTimer = Mathf.Max(0f, _dashCooldownTimer - (dashCooldown * Mathf.Clamp01(fraction)));
            OnDashCooldownChanged?.Invoke(DashCooldownNormalized);
        }

        public void SetMoveSpeedMultiplier(float multiplier)
        {
            _moveSpeedMultiplier = Mathf.Max(0.2f, multiplier);
        }

        public void ApplyTemporaryHaste(float speedMultiplier, float duration)
        {
            _tempHasteMultiplier = Mathf.Max(_tempHasteMultiplier, speedMultiplier);
            _tempHasteTimer = Mathf.Max(_tempHasteTimer, duration);
        }

        private void ReadMoveAndAimInput()
        {
            _moveInput = moveAction != null ? moveAction.action.ReadValue<Vector2>() : Vector2.zero;
            _aimInput = aimAction != null ? aimAction.action.ReadValue<Vector2>() : Vector2.zero;

            if (HasAimOverride)
            {
                Vector3 aimDir = ComputeCameraRelativeDirection(_aimInput);
                if (aimDir.sqrMagnitude > 0.001f)
                {
                    _aimDirectionOverride = aimDir.normalized;
                }
            }
        }

        private void HandleDashPerformed(InputAction.CallbackContext ctx)
        {
            if (Time.timeScale <= 0.001f || IsDashing || _dashCooldownTimer > 0f)
            {
                return;
            }

            Vector3 desired = ComputeCameraRelativeDirection(_moveInput);
            _dashDirection = desired.sqrMagnitude > 0.01f ? desired.normalized : _lastMoveDirection;
            _lastMoveDirection = _dashDirection;

            _dashTimer = dashDuration;
            _dashCooldownTimer = dashCooldown;
            _invulnerabilityTimer = dashDuration + dashInvulnerabilityPadding;

            transform.rotation = Quaternion.LookRotation(_dashDirection, Vector3.up);
            OnDashStarted?.Invoke(_dashDirection);
            OnDashCooldownChanged?.Invoke(1f);
        }

        private void HandleInteractPerformed(InputAction.CallbackContext ctx)
        {
            if (Time.timeScale <= 0.001f) return;
            OnInteractPressed?.Invoke();
        }

        private void HandlePausePerformed(InputAction.CallbackContext ctx)
        {
            OnPausePressed?.Invoke();
        }

        private void UpdateTimers(float dt)
        {
            if (_invulnerabilityTimer > 0f)
            {
                _invulnerabilityTimer = Mathf.Max(0f, _invulnerabilityTimer - dt);
            }

            if (_tempHasteTimer > 0f)
            {
                _tempHasteTimer -= dt;
                if (_tempHasteTimer <= 0f)
                {
                    _tempHasteTimer = 0f;
                    _tempHasteMultiplier = 1f;
                }
            }

            if (_dashCooldownTimer > 0f)
            {
                _dashCooldownTimer = Mathf.Max(0f, _dashCooldownTimer - dt);
                OnDashCooldownChanged?.Invoke(DashCooldownNormalized);
            }

            if (_dashTimer > 0f)
            {
                _dashTimer -= dt;
                if (_dashTimer <= 0f)
                {
                    _dashTimer = 0f;
                    OnDashEnded?.Invoke();
                }
            }
        }

        private void ApplyMovement(float dt)
        {
            Vector3 horizontalVelocity;

            if (IsDashing)
            {
                float dashSpeed = dashDuration > 0f ? dashDistance / dashDuration : 0f;
                horizontalVelocity = _dashDirection * dashSpeed;
            }
            else
            {
                Vector3 moveDir = ComputeCameraRelativeDirection(_moveInput);
                if (moveDir.sqrMagnitude > 0.001f)
                {
                    moveDir.Normalize();
                    _lastMoveDirection = moveDir;
                }

                Vector3 lookDir = HasAimOverride ? _aimDirectionOverride : _lastMoveDirection;
                if (lookDir.sqrMagnitude > 0.001f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(lookDir, Vector3.up);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, rotationSpeed * dt);
                }

                float effectiveSpeed = baseMoveSpeed * _moveSpeedMultiplier * _tempHasteMultiplier;
                horizontalVelocity = moveDir * effectiveSpeed;
            }

            if (_controller.isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = -2f;
            }
            else
            {
                _verticalVelocity += gravity * dt;
            }

            Vector3 finalMove = (horizontalVelocity + Vector3.up * _verticalVelocity) * dt;
            _controller.Move(finalMove);
        }

        private Vector3 ComputeCameraRelativeDirection(Vector2 input)
        {
            if (input.sqrMagnitude < 0.0001f)
            {
                return Vector3.zero;
            }

            if (cameraTransform == null)
            {
                return new Vector3(input.x, 0f, input.y);
            }

            Vector3 camForward = cameraTransform.forward;
            camForward.y = 0f;
            camForward.Normalize();

            Vector3 camRight = cameraTransform.right;
            camRight.y = 0f;
            camRight.Normalize();

            return (camRight * input.x) + (camForward * input.y);
        }
    }
}
