using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using IsekaiSurvivors.Core;

namespace IsekaiSurvivors.UI
{
    /// <summary>
    /// Controller-first UI focus guardian attached to every UI panel
    /// (Main Title, Guild Hub, Level-Up Draft, Pause Menu, Post-Boss Summary).
    /// Automatically selects a default button on OnEnable() and restores focus if lost on Gamepad.
    /// </summary>
    public sealed class MenuFocusHelper : MonoBehaviour
    {
        [Header("Default Focus")]
        [SerializeField] private Selectable defaultSelectable;
        [SerializeField] private bool restoreFocusIfLost = true;

        private GameObject _lastValidSelected;

        private void OnEnable()
        {
            FocusDefault();
        }

        private void Update()
        {
            if (!restoreFocusIfLost || EventSystem.current == null)
            {
                return;
            }

            GameObject current = EventSystem.current.currentSelectedGameObject;
            if (current != null && current.activeInHierarchy)
            {
                _lastValidSelected = current;
                return;
            }

            // Restore selection immediately when navigating via Gamepad/Steam Deck
            if (InputDeviceTracker.Instance == null || InputDeviceTracker.Instance.IsUsingGamepad)
            {
                if (_lastValidSelected != null && _lastValidSelected.activeInHierarchy)
                {
                    EventSystem.current.SetSelectedGameObject(_lastValidSelected);
                }
                else
                {
                    FocusDefault();
                }
            }
        }

        public void SetDefaultSelectable(Selectable selectable)
        {
            defaultSelectable = selectable;
            if (isActiveAndEnabled)
            {
                FocusDefault();
            }
        }

        public void FocusDefault()
        {
            if (EventSystem.current == null)
            {
                return;
            }

            Selectable target = defaultSelectable;
            if (target == null || !target.gameObject.activeInHierarchy || !target.interactable)
            {
                target = GetComponentInChildren<Selectable>(includeInactive: false);
            }

            if (target != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
                EventSystem.current.SetSelectedGameObject(target.gameObject);
                _lastValidSelected = target.gameObject;
            }
        }
    }
}
