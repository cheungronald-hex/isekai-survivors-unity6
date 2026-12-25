using System.Collections;
using UnityEngine;

namespace IsekaiSurvivors.Combat
{
    /// <summary>
    /// Applies crisp anime-action hit-stop frames (0.03s–0.05s) on heavy impacts
    /// without interfering with pause menus (Time.timeScale == 0).
    /// </summary>
    public sealed class HitStopController : MonoBehaviour
    {
        public static HitStopController Instance { get; private set; }

        [SerializeField] private float defaultDuration = 0.04f;
        [SerializeField] private float hitStopTimeScale = 0.05f;
        [SerializeField] private float minCooldownBetweenTriggers = 0.12f;

        private Coroutine _activeRoutine;
        private float _lastTriggerUnscaledTime = -10f;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Time.timeScale = 1f;
                Instance = null;
            }
        }

        public void TriggerHitStop(float durationOverride = -1f)
        {
            // Do not override paused state (e.g. Level-Up Draft UI)
            if (Time.timeScale <= 0.001f)
            {
                return;
            }

            if (Time.unscaledTime - _lastTriggerUnscaledTime < minCooldownBetweenTriggers)
            {
                return;
            }

            _lastTriggerUnscaledTime = Time.unscaledTime;
            float duration = durationOverride > 0f ? durationOverride : defaultDuration;

            if (_activeRoutine != null)
            {
                StopCoroutine(_activeRoutine);
            }

            _activeRoutine = StartCoroutine(HitStopRoutine(Mathf.Clamp(duration, 0.02f, 0.08f)));
        }

        private IEnumerator HitStopRoutine(float duration)
        {
            float previousScale = Time.timeScale;
            Time.timeScale = hitStopTimeScale;
            yield return new WaitForSecondsRealtime(duration);

            // Restore only if game wasn't paused during hit-stop
            if (Mathf.Approximately(Time.timeScale, hitStopTimeScale))
            {
                Time.timeScale = previousScale;
            }

            _activeRoutine = null;
        }
    }
}
