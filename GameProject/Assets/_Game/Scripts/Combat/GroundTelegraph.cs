using System;
using UnityEngine;
using IsekaiSurvivors.Core;

namespace IsekaiSurvivors.Combat
{
    public enum TelegraphShape
    {
        Radial,
        Linear
    }

    /// <summary>
    /// Pooled crimson (#FF2A4B) ground telegraph indicator for Charger, Tank, and Boss attacks.
    /// Drives _FillProgress (0..1) on a URP telegraph material via MaterialPropertyBlock (zero material instancing).
    /// </summary>
    public sealed class GroundTelegraph : MonoBehaviour, IPoolable
    {
        private static readonly int FillProgressId = Shader.PropertyToID("_FillProgress");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] private Renderer targetRenderer;
        [SerializeField] private Color telegraphCrimson = new Color(1f, 0.165f, 0.294f, 0.72f); // #FF2A4B

        private MaterialPropertyBlock _mpb;
        private float _duration;
        private float _elapsed;
        private bool _active;
        private Action _onCompleted;

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            if (targetRenderer == null)
            {
                targetRenderer = GetComponentInChildren<Renderer>();
            }
        }

        public void BeginRadial(Vector3 center, float radius, float duration, Action onCompleted)
        {
            transform.SetPositionAndRotation(new Vector3(center.x, center.y + 0.04f, center.z), Quaternion.identity);
            transform.localScale = new Vector3(radius * 2f, 1f, radius * 2f);
            StartFill(duration, onCompleted);
        }

        public void BeginLinear(Vector3 origin, Vector3 direction, float width, float length, float duration, Action onCompleted)
        {
            Vector3 flatDir = new Vector3(direction.x, 0f, direction.z).normalized;
            if (flatDir.sqrMagnitude < 0.001f)
            {
                flatDir = Vector3.forward;
            }

            Vector3 midPoint = origin + flatDir * (length * 0.5f);
            midPoint.y = origin.y + 0.04f;
            transform.SetPositionAndRotation(midPoint, Quaternion.LookRotation(flatDir, Vector3.up));
            transform.localScale = new Vector3(width, 1f, length);
            StartFill(duration, onCompleted);
        }

        public void Cancel()
        {
            _active = false;
            _onCompleted = null;
            ReleaseSelf();
        }

        private void StartFill(float duration, Action onCompleted)
        {
            _duration = Mathf.Max(0.1f, duration);
            _elapsed = 0f;
            _onCompleted = onCompleted;
            _active = true;
            ApplyShaderFill(0f);
        }

        private void Update()
        {
            if (!_active)
            {
                return;
            }

            _elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(_elapsed / _duration);
            ApplyShaderFill(progress);

            if (progress >= 1f)
            {
                _active = false;
                Action cb = _onCompleted;
                _onCompleted = null;
                cb?.Invoke();
                ReleaseSelf();
            }
        }

        private void ApplyShaderFill(float progress)
        {
            if (targetRenderer == null)
            {
                return;
            }

            targetRenderer.GetPropertyBlock(_mpb);
            _mpb.SetFloat(FillProgressId, progress);
            _mpb.SetColor(BaseColorId, telegraphCrimson);
            targetRenderer.SetPropertyBlock(_mpb);
        }

        private void ReleaseSelf()
        {
            if (ObjectPoolManager.Instance != null)
            {
                ObjectPoolManager.Instance.Release(gameObject);
            }
            else
            {
                gameObject.SetActive(false);
            }
        }

        public void OnSpawnFromPool()
        {
            _active = false;
            _elapsed = 0f;
            _onCompleted = null;
        }

        public void OnReturnToPool()
        {
            _active = false;
            _onCompleted = null;
        }
    }
}
