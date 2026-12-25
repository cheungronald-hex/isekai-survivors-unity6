using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IsekaiSurvivors.UI
{
    /// <summary>
    /// Runtime Player Spell Opacity Slider (10%-100%) wired to the global shader float _PlayerVFXOpacity
    /// so late-game anime magic circles never obscure #FF2A4B boss ground telegraphs.
    /// </summary>
    public sealed class SpellOpacityController : MonoBehaviour
    {
        private const string PlayerPrefsKey = "IsekaiSurvivors_PlayerVFXOpacity";
        private static readonly int PlayerVfxOpacityId = Shader.PropertyToID("_PlayerVFXOpacity");

        [Header("UI References")]
        [SerializeField] private Slider opacitySlider;
        [SerializeField] private TMP_Text percentageLabel;
        [SerializeField] private string percentageFormat = "{0}%";

        [Header("Bounds")]
        [SerializeField, Range(0.1f, 1.0f)] private float defaultOpacity = 0.75f;
        [SerializeField] private float minOpacity = 0.10f;
        [SerializeField] private float maxOpacity = 1.00f;

        private void Awake()
        {
            float saved = Mathf.Clamp(PlayerPrefs.GetFloat(PlayerPrefsKey, defaultOpacity), minOpacity, maxOpacity);

            if (opacitySlider != null)
            {
                opacitySlider.minValue = minOpacity;
                opacitySlider.maxValue = maxOpacity;
                opacitySlider.SetValueWithoutNotify(saved);
                opacitySlider.onValueChanged.AddListener(SetSpellOpacity);
            }

            ApplyOpacity(saved, savePreference: false);
        }

        private void OnDestroy()
        {
            if (opacitySlider != null)
            {
                opacitySlider.onValueChanged.RemoveListener(SetSpellOpacity);
            }
        }

        public void SetSpellOpacity(float value)
        {
            ApplyOpacity(Mathf.Clamp(value, minOpacity, maxOpacity), savePreference: true);
        }

        private void ApplyOpacity(float opacity, bool savePreference)
        {
            Shader.SetGlobalFloat(PlayerVfxOpacityId, opacity);

            if (percentageLabel != null)
            {
                int pct = Mathf.RoundToInt(opacity * 100f);
                percentageLabel.text = string.Format(percentageFormat, pct);
            }

            if (savePreference)
            {
                PlayerPrefs.SetFloat(PlayerPrefsKey, opacity);
            }
        }
    }
}
