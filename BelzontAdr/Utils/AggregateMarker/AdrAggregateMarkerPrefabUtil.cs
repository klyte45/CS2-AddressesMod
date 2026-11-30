using Belzont.Utils;
using Colossal.Entities;
using Game.Prefabs;
using System.Collections.Generic;
using Unity.Entities;

namespace BelzontAdr.Utils.AggregateMarker
{
    /// <summary>
    /// Resolves runtime prefab entity / archetype for aggregate marker spawn
    /// (mod highway marker or any static object prefab with <see cref="StaticObjectData"/> + <see cref="ObjectData"/>).
    /// </summary>
    public static class AdrAggregateMarkerPrefabUtil
    {
        public const string HighwayMarkerPrefabName = "K45_ADR_HighwayMarker";
        public const string HighwayMarkerPrefabType = nameof(StaticObjectPrefab);

        private static readonly Dictionary<string, CachedSpawn> s_cache = new();
        private static bool s_loggedHighwayFailure;

        private readonly struct CachedSpawn
        {
            public readonly Entity PrefabEntity;
            public readonly EntityArchetype Archetype;

            public CachedSpawn(Entity prefabEntity, EntityArchetype archetype)
            {
                PrefabEntity = prefabEntity;
                Archetype = archetype;
            }
        }

        public static bool TryGetHighwayMarkerSpawnData(
            EntityManager entityManager,
            PrefabSystem prefabSystem,
            out Entity prefabEntity,
            out EntityArchetype archetype)
            => TryGetSpawnData(
                entityManager,
                prefabSystem,
                HighwayMarkerPrefabType,
                HighwayMarkerPrefabName,
                out prefabEntity,
                out archetype);

        public static bool TryGetSpawnData(
            EntityManager entityManager,
            PrefabSystem prefabSystem,
            string prefabType,
            string prefabName,
            out Entity prefabEntity,
            out EntityArchetype archetype)
        {
            prefabEntity = Entity.Null;
            archetype = default;
            if (string.IsNullOrWhiteSpace(prefabType) || string.IsNullOrWhiteSpace(prefabName))
            {
                return false;
            }

            string type = prefabType.Trim();
            string name = prefabName.Trim();
            string cacheKey = type + "\0" + name;

            if (s_cache.TryGetValue(cacheKey, out CachedSpawn cached)
                && cached.PrefabEntity != Entity.Null
                && entityManager.Exists(cached.PrefabEntity)
                && cached.Archetype != default)
            {
                prefabEntity = cached.PrefabEntity;
                archetype = cached.Archetype;
                return true;
            }

            if (!prefabSystem.TryGetPrefab(new PrefabID(type, name), out PrefabBase prefabBase)
                || prefabBase == null
                || !prefabSystem.TryGetEntity(prefabBase, out prefabEntity)
                || prefabEntity == Entity.Null)
            {
                LogHighwayFailureOnce(type, name, "could not resolve PrefabID");
                return false;
            }

            if (!entityManager.HasComponent<StaticObjectData>(prefabEntity))
            {
                LogHighwayFailureOnce(type, name, "missing StaticObjectData");
                prefabEntity = Entity.Null;
                return false;
            }

            if (!entityManager.TryGetComponent(prefabEntity, out ObjectData objectData)
                || objectData.m_Archetype == default)
            {
                LogHighwayFailureOnce(type, name, "missing ObjectData / archetype");
                prefabEntity = Entity.Null;
                return false;
            }

            archetype = objectData.m_Archetype;
            s_cache[cacheKey] = new CachedSpawn(prefabEntity, archetype);
            if (type == HighwayMarkerPrefabType && name == HighwayMarkerPrefabName)
            {
                s_loggedHighwayFailure = false;
            }
            return true;
        }

        private static void LogHighwayFailureOnce(string type, string name, string reason)
        {
            if (type != HighwayMarkerPrefabType || name != HighwayMarkerPrefabName || s_loggedHighwayFailure)
            {
                return;
            }

            s_loggedHighwayFailure = true;
            LogUtils.DoWarnLog($"ADR aggregate markers: prefab {type}:{name} {reason}.");
        }
    }
}
