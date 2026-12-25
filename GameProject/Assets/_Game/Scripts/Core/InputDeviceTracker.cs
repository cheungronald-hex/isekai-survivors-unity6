using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace IsekaiSurvivors.Core
{
    public enum ActiveInputDeviceType
    {
        KeyboardMouse,
        Gamepad
    }

    public enum PromptActionKey
    {
        Interact,
        Dash,
        Pause,
        Submit,
        Cancel,
        DraftReroll,
        DraftLock,
        DraftBanish
    }

    /// <summary>
    /// Detects the most recently used input device (Keyboard/Mouse vs. Gamepad/Steam Deck/Steam Controller)
    /// and notifies UI elements to swap button prompts dynamically ([E] -> [X], [R] -> [LB], etc.).
    /// </summary>
    public sealed class InputDeviceTracker : MonoBehaviour
    {
        public static InputDeviceTracker Instance { get; private set; }

        public ActiveInputDeviceType CurrentDevice { get; private set; } = ActiveInputDeviceType.KeyboardMouse;
        public bool IsUsingGamepad => CurrentDevice == ActiveInputDeviceType.Gamepad;

        public event Action<ActiveInputDeviceType> OnInputDeviceChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            if (Gamepad.current != null)
            {
                CurrentDevice = ActiveInputDeviceType.Gamepad;
            }
        }

        private void OnEnable()
        {
            InputSystem.onEvent += HandleInputEvent;
        }

        private void OnDisable()
        {
            InputSystem.onEvent -= HandleInputEvent;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void HandleInputEvent(InputEventPtr eventPtr, InputDevice device)
        {
            if (!eventPtr.IsA<StateEvent>() && !eventPtr.IsA<DeltaStateEvent>())
            {
                return;
            }

            if (device is Gamepad)
            {
                SetDevice(ActiveInputDeviceType.Gamepad);
            }
            else if (device is Keyboard || device is Mouse)
            {
                SetDevice(ActiveInputDeviceType.KeyboardMouse);
            }
        }

        private void SetDevice(ActiveInputDeviceType next)
        {
            if (CurrentDevice == next)
            {
                return;
            }

            CurrentDevice = next;
            OnInputDeviceChanged?.Invoke(CurrentDevice);
        }

        public string GetPromptGlyph(PromptActionKey actionKey)
        {
            if (CurrentDevice == ActiveInputDeviceType.Gamepad)
            {
                return actionKey switch
                {
                    PromptActionKey.Interact => "[X]",
                    PromptActionKey.Dash => "[A / RT]",
                    PromptActionKey.Pause => "[MENU]",
                    PromptActionKey.Submit => "[A]",
                    PromptActionKey.Cancel => "[B]",
                    PromptActionKey.DraftReroll => "[LB]",
                    PromptActionKey.DraftLock => "[RB]",
                    PromptActionKey.DraftBanish => "[Y]",
                    _ => "[A]"
                };
            }

            return actionKey switch
            {
                PromptActionKey.Interact => "[E]",
                PromptActionKey.Dash => "[SPACE]",
                PromptActionKey.Pause => "[ESC]",
                PromptActionKey.Submit => "[ENTER]",
                PromptActionKey.Cancel => "[ESC]",
                PromptActionKey.DraftReroll => "[R]",
                PromptActionKey.DraftLock => "[T]",
                PromptActionKey.DraftBanish => "[B]",
                _ => "[E]"
            };
        }
    }
}
