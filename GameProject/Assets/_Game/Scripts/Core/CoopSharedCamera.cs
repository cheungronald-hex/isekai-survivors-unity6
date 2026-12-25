using System;
using UnityEngine;

namespace IsekaiSurvivors.Core
{
    /// <summary>
    /// Shared isometric camera controller for 1P &amp; 2P Local Co-Op.
    /// Automatically syncs with a CinemachineTargetGroup if present on this GameObject,
    /// and provides a zero-dependency smooth midpoint + dynamic distance zoom fallback.
    /// </summary>
    public sealed class CoopSharedCamera : MonoBehaviour
    {
        [Header("Targets")]
        [SerializeField] private Transform playerOne;
        [SerializeField] private Transform playerTwo;

        [Header("Isometric Framing")]
        [SerializeField] private Vector3 baseOffset = new Vector3(0f, 18f, -13f);
        [SerializeField] private float minZoomMultiplier = 1.0f;
        [SerializeField] private float maxZoomMultiplier = 1.65f;
        [SerializeField] private float separationForMaxZoom = 22f;
        [SerializeField] private float followSmoothTime = 0.22f;

        private Vector3 _velocity;
        private Component _cinemachineTargetGroup;

        private void Awake()
        {
            // Detect CinemachineTargetGroup dynamically without hard package compile dependency
            Type tgType = Type.GetType("Unity.Cinemachine.CinemachineTargetGroup, Unity.Cinemachine")
                          ?? Type.GetType("Cinemachine.CinemachineTargetGroup, Cinemachine");
            if (tgType != null)
            {
                _cinemachineTargetGroup = GetComponent(tgType);
            }
        }

        public void SetTargets(Transform p1, Transform p2)
        {
            playerOne = p1;
            playerTwo = p2;
            SyncCinemachineTargetGroup();
        }

        private void LateUpdate()
        {
            if (_cinemachineTargetGroup != null || playerOne == null)
            {
                return;
            }

            bool hasP2 = playerTwo != null && playerTwo.gameObject.activeInHierarchy;
            Vector3 midpoint = hasP2 ? (playerOne.position + playerTwo.position) * 0.5f : playerOne.position;
            float separation = hasP2 ? Vector3.Distance(playerOne.position, playerTwo.position) : 0f;

            float zoomT = Mathf.Clamp01(separation / Mathf.Max(1f, separationForMaxZoom));
            float zoomMult = Mathf.Lerp(minZoomMultiplier, maxZoomMultiplier, zoomT);

            Vector3 desiredPos = midpoint + (baseOffset * zoomMult);
            transform.position = Vector3.SmoothDamp(transform.position, desiredPos, ref _velocity, followSmoothTime);
        }

        private void SyncCinemachineTargetGroup()
        {
            if (_cinemachineTargetGroup == null) return;

            var addMember = _cinemachineTargetGroup.GetType().GetMethod("AddMember", new[] { typeof(Transform), typeof(float), typeof(float) });
            var removeMember = _cinemachineTargetGroup.GetType().GetMethod("RemoveMember", new[] { typeof(Transform) });
            if (addMember == null || removeMember == null) return;

            if (playerOne != null)
            {
                removeMember.Invoke(_cinemachineTargetGroup, new object[] { playerOne });
                addMember.Invoke(_cinemachineTargetGroup, new object[] { playerOne, 1f, 2f });
            }

            if (playerTwo != null)
            {
                removeMember.Invoke(_cinemachineTargetGroup, new object[] { playerTwo });
                if (playerTwo.gameObject.activeInHierarchy)
                {
                    addMember.Invoke(_cinemachineTargetGroup, new object[] { playerTwo, 1f, 2f });
                }
            }
        }
    }
}
