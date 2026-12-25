using TMPro;
using UnityEngine;
using IsekaiSurvivors.Core;

namespace IsekaiSurvivors.UI
{
    /// <summary>
    /// Dynamically updates a TMP_Text label with the active input device's glyph
    /// (e.g., "{0} Reroll" -> "[R] Reroll" on Keyboard or "[LB] Reroll" on Gamepad/Steam Deck).
    /// </summary>
    public sealed class DynamicPromptLabel : MonoBehaviour
    {
        [SerializeField] private TMP_Text targetText;
        [SerializeField] private PromptActionKey actionKey = PromptActionKey.Interact;
        [SerializeField] private string labelFormat = "{0}";

        private void Awake()
        {
            if (targetText == null)
            {
                targetText = GetComponent<TMP_Text>();
            }
        }

        private void OnEnable()
        {
            if (InputDeviceTracker.Instance != null)
            {
                InputDeviceTracker.Instance.OnInputDeviceChanged += HandleDeviceChanged;
            }

            Refresh();
        }

        private void OnDisable()
        {
            if (InputDeviceTracker.Instance != null)
            {
                InputDeviceTracker.Instance.OnInputDeviceChanged -= HandleDeviceChanged;
            }
        }

        public void Configure(PromptActionKey key, string format)
        {
            actionKey = key;
            labelFormat = format;
            Refresh();
        }

        private void HandleDeviceChanged(ActiveInputDeviceType _) => Refresh();

        public void Refresh()
        {
            if (targetText == null)
            {
                return;
            }

            string glyph = InputDeviceTracker.Instance != null
                ? InputDeviceTracker.Instance.GetPromptGlyph(actionKey)
                : "[E]";
            targetText.text = string.Format(labelFormat, glyph);
        }
    }
}
