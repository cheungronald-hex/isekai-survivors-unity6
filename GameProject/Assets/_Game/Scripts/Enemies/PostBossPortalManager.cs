using System;
using System.Collections.Generic;
using UnityEngine;
using IsekaiSurvivors.Core;
using IsekaiSurvivors.Player;

namespace IsekaiSurvivors.Enemies
{
    /// <summary>
    /// Spawns and manages the 3 color-coded post-boss anime magic portals:
    /// - Blue Portal: Extract & bank all Soulstones/Materials
    /// - Yellow Portal: Endless Cycle (CycleCount + 1, scaled horde)
    /// - Red Portal: Overlord Boss Rush (CycleCount + 1, multiple simultaneous Demon Lord bosses).
    /// </summary>
    public sealed class PostBossPortalManager : MonoBehaviour
    {
        [Header("Portal Prefabs")]
        [SerializeField] private ArenaPortal blueExtractPrefab;
        [SerializeField] private ArenaPortal yellowEndlessPrefab;
        [SerializeField] private ArenaPortal redOverlordPrefab;
        [SerializeField] private float portalSpreadSpacing = 4.5f;

        private readonly List<ArenaPortal> _activePortals = new List<ArenaPortal>(3);

        public event Action<PostBossPortalType> OnPortalChosen;

        public void SpawnPostBossPortals(Vector3 center, PlayerController player)
        {
            ClearPortals();

            SpawnOne(blueExtractPrefab, PostBossPortalType.Blue_Extract, center + Vector3.left * portalSpreadSpacing, player, "{0} Extract (Blue)");
            SpawnOne(yellowEndlessPrefab, PostBossPortalType.Yellow_EndlessCycle, center + Vector3.forward * 2.5f, player, "{0} Endless Cycle (Yellow)");
            SpawnOne(redOverlordPrefab, PostBossPortalType.Red_OverlordBossRush, center + Vector3.right * portalSpreadSpacing, player, "{0} Overlord Rush (Red)");
        }

        public void ClearPortals()
        {
            for (int i = 0; i < _activePortals.Count; i++)
            {
                if (_activePortals[i] != null)
                {
                    _activePortals[i].OnPortalEntered -= HandlePortalEntered;
                    if (ObjectPoolManager.Instance != null)
                    {
                        ObjectPoolManager.Instance.Release(_activePortals[i].gameObject);
                    }
                    else
                    {
                        _activePortals[i].gameObject.SetActive(false);
                    }
                }
            }

            _activePortals.Clear();
        }

        private void SpawnOne(ArenaPortal prefab, PostBossPortalType type, Vector3 pos, PlayerController player, string format)
        {
            if (prefab == null) return;

            ArenaPortal portal = ObjectPoolManager.Instance != null
                ? ObjectPoolManager.Instance.Spawn(prefab, pos, Quaternion.identity)
                : null;

            if (portal != null)
            {
                portal.Initialize(type, player, format);
                portal.OnPortalEntered += HandlePortalEntered;
                _activePortals.Add(portal);
            }
        }

        private void HandlePortalEntered(PostBossPortalType chosenType)
        {
            ClearPortals();
            OnPortalChosen?.Invoke(chosenType);
        }
    }
}
