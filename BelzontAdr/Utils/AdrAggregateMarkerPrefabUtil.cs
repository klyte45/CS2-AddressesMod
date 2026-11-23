using Belzont.Utils;
using Colossal.Entities;
using Game.Prefabs;
using Unity.Entities;

namespace BelzontAdr
{
    /// <summary>
    /// Resolves runtime prefab entity / archetype for <c>K45_ADR_HighwayMarker</c>
    /// (<see cref="StaticObjectPrefab"/> registered via ADR asset database).
    /// </summary>
    public static class AdrAggregateMarkerPrefabUtil
    {
        public const string HighwayMarkerPrefabName = "K45_ADR_HighwayMarker";
        private const string HighwayMarkerPrefabType = nameof(StaticObjectPrefab);

        private static Entity s_prefabEntity = Entity.Null;
        private static EntityArchetype s_archetype;
        private static bool s_loggedResolveFailure;

        public static bool TryGetHighwayMarkerSpawnData(
            EntityManager entityManager,
            PrefabSystem prefabSystem,
            out Entity prefabEntity,
            out EntityArchetype archetype)
        {
            prefabEntity = Entity.Null;
            archetype = default;
            if (!TryResolvePrefabEntity(entityManager, prefabSystem, out prefabEntity))
            {
                return false;
            }

            if (s_archetype != default)
            {
                archetype = s_archetype;
                return true;
            }

            if (!entityManager.TryGetComponent(prefabEntity, out ObjectData objectData))
            {
                LogResolveFailureOnce($"ADR aggregate markers: prefab {HighwayMarkerPrefabName} missing ObjectData.");
                return false;
            }

            s_archetype = objectData.m_Archetype;
            archetype = s_archetype;
            return archetype != default;
        }

        private static bool TryResolvePrefabEntity(
            EntityManager entityManager,
            PrefabSystem prefabSystem,
            out Entity prefabEntity)
        {
            prefabEntity = Entity.Null;
            if (s_prefabEntity != Entity.Null && entityManager.Exists(s_prefabEntity))
            {
                prefabEntity = s_prefabEntity;
                return true;
            }

            // EditorPrefabUtils.GetPrefabByID is a stub (always null) — use PrefabSystem + PrefabID.
            if (!prefabSystem.TryGetPrefab(new PrefabID(HighwayMarkerPrefabType, HighwayMarkerPrefabName), out PrefabBase prefabBase)
                || prefabBase == null
                || !prefabSystem.TryGetEntity(prefabBase, out prefabEntity))
            {
                LogResolveFailureOnce($"ADR aggregate markers: could not resolve prefab {HighwayMarkerPrefabName}.");
                return false;
            }

            s_prefabEntity = prefabEntity;
            s_loggedResolveFailure = false;
            return true;
        }

        private static void LogResolveFailureOnce(string message)
        {
            if (s_loggedResolveFailure)
            {
                return;
            }

            s_loggedResolveFailure = true;
            LogUtils.DoWarnLog(message);
        }
    }
}
