using UnityEngine;
using IsekaiSurvivors.Core;
using IsekaiSurvivors.Player;

namespace IsekaiSurvivors.Combat
{
    /// <summary>
    /// Pooled high-contrast cyan/gold Mana/XP crystal pickup with smooth magnetic attraction toward the player.
    /// </summary>
    public sealed class XpCrystalPickup : MonoBehaviour, IPoolable
    {
        [SerializeField] private int xpValue = 15;
        [SerializeField] private float magnetPullSpeed = 16f;
        [SerializeField] private float collectDistance = 0.75f;
        [SerializeField] private float bobSpeed = 3.5f;
        [SerializeField] private float bobAmplitude = 0.12f;

        private Transform _playerTransform;
        private PlayerExperience _playerExperience;
        private bool _isMagnetized;
        private float _baseY;

        public void Configure(int value, Transform playerTransform, PlayerExperience playerExperience)
        {
            xpValue = Mathf.Max(1, value);
            _playerTransform = playerTransform;
            _playerExperience = playerExperience;
            _baseY = transform.position.y;
            _isMagnetized = false;
        }

        public void ForceMagnetize() => _isMagnetized = true;

        private void Update()
        {
            if (_playerTransform == null || _playerExperience == null)
            {
                return;
            }

            Vector3 toPlayer = _playerTransform.position - transform.position;
            toPlayer.y = 0f;
            float sqrDist = toPlayer.sqrMagnitude;
            float magnetRadius = _playerExperience.PickupMagnetRadius;

            if (!_isMagnetized && sqrDist <= magnetRadius * magnetRadius)
            {
                _isMagnetized = true;
            }

            if (_isMagnetized)
            {
                if (sqrDist <= collectDistance * collectDistance)
                {
                    _playerExperience.AddXp(xpValue);
                    ReleaseSelf();
                    return;
                }

                float dist = Mathf.Sqrt(sqrDist);
                transform.position += (toPlayer / dist) * (magnetPullSpeed * Time.deltaTime);
            }
            else
            {
                Vector3 pos = transform.position;
                pos.y = _baseY + Mathf.Sin(Time.time * bobSpeed) * bobAmplitude;
                transform.position = pos;
            }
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
            _isMagnetized = false;
            _baseY = transform.position.y;
        }

        public void OnReturnToPool()
        {
            _isMagnetized = false;
        }
    }
}
