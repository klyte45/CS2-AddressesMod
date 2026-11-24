using Belzont.Utils;
using BelzontAdr.Psl;
using Colossal.Entities;
using Game.Common;
using Game.Net;
using Game.Objects;
using Game.Prefabs;
using System;
using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;
using static BelzontAdr.ADRHighwayMarkerData;

namespace BelzontAdr
{
    /// <summary>
    /// Dirty-driven reconcile of aggregate-owned markers vs generator desired slots.
    /// </summary>
    public partial class AdrAggregateMarkerReconcileSystem : SystemBase
    {
        private EntityQuery m_dirtyAggregatesQuery;
        private EntityQuery m_allAdrAggregatesQuery;

        private PrefabSystem m_prefabSystem;
        private AdrAggregateMarkerKindSettingsSystem m_kindSettings;
        private AdrNameAggregateMembershipSystem m_membership;
        private AdrMainSystem m_adrMain;
        private AdrHighwayRoutesSystem m_highwayRoutes;

        private readonly List<IAdrAggregateMarkerGenerator> m_generators = new();
        private readonly List<AdrAggregateMarkerDesiredSlot> m_desiredScratch = new(64);
        private readonly Dictionary<AdrAggregateMarkerSlot, AdrAggregateMarkerDesiredSlot> m_desiredBySlot = new();
        private readonly List<ADRNameAggregateMarker> m_existingScratch = new(64);
        private readonly List<ADRNameAggregateMarker> m_resultScratch = new(64);

        private bool m_forceKindDefaults;

        protected override void OnCreate()
        {
            base.OnCreate();
            m_prefabSystem = World.GetOrCreateSystemManaged<PrefabSystem>();
            m_kindSettings = World.GetOrCreateSystemManaged<AdrAggregateMarkerKindSettingsSystem>();
            m_membership = World.GetOrCreateSystemManaged<AdrNameAggregateMembershipSystem>();
            m_adrMain = World.GetOrCreateSystemManaged<AdrMainSystem>();
            m_highwayRoutes = World.GetOrCreateSystemManaged<AdrHighwayRoutesSystem>();

            m_generators.Add(new AdrAggregateMarkerMileageGenerator(m_adrMain, m_highwayRoutes));
            m_generators.Add(new AdrAggregateMarkerRoadEntranceGenerator(m_adrMain, m_highwayRoutes));

            m_dirtyAggregatesQuery = GetEntityQuery(
                ComponentType.ReadOnly<ADRNameAggregate>(),
                ComponentType.ReadOnly<ADRNameAggregateMarkersDirty>(),
                ComponentType.Exclude<Deleted>());

            m_allAdrAggregatesQuery = GetEntityQuery(
                ComponentType.ReadOnly<ADRNameAggregate>(),
                ComponentType.Exclude<Deleted>());
        }

        protected override void OnUpdate()
        {
            try
            {
                m_forceKindDefaults = m_kindSettings.IsDirty;
                if (m_forceKindDefaults)
                {
                    using var all = m_allAdrAggregatesQuery.ToEntityArray(Unity.Collections.Allocator.Temp);
                    for (int i = 0; i < all.Length; i++)
                    {
                        ReconcileAggregate(all[i]);
                    }

                    m_kindSettings.ClearDirty();
                    m_forceKindDefaults = false;
                    return;
                }

                if (m_dirtyAggregatesQuery.IsEmptyIgnoreFilter)
                {
                    return;
                }

                using var dirty = m_dirtyAggregatesQuery.ToEntityArray(Unity.Collections.Allocator.Temp);
                for (int i = 0; i < dirty.Length; i++)
                {
                    ReconcileAggregate(dirty[i]);
                    if (EntityManager.HasComponent<ADRNameAggregateMarkersDirty>(dirty[i]))
                    {
                        EntityManager.RemoveComponent<ADRNameAggregateMarkersDirty>(dirty[i]);
                    }
                }
            }
            catch (Exception ex)
            {
                LogUtils.DoErrorLog($"ADR aggregate markers reconcile failed: {ex}");
            }
        }

        private void ReconcileAggregate(Entity aggregate)
        {
            if (!m_membership.IsAdrNameAggregate(aggregate))
            {
                return;
            }

            m_membership.EnsureMarkerRules(aggregate);
            m_desiredScratch.Clear();
            m_desiredBySlot.Clear();

            bool hasHighwayRoute = HasHighwayRoute(aggregate);
            bool mileageGenerationActive = IsMileageGenerationActive(aggregate);
            bool roadEntranceGenerationActive = IsRoadEntranceGenerationActive(aggregate);
            if (hasHighwayRoute && (mileageGenerationActive || roadEntranceGenerationActive))
            {
                for (int g = 0; g < m_generators.Count; g++)
                {
                    m_generators[g].CollectDesiredSlots(EntityManager, aggregate, m_desiredScratch);
                }
            }

            for (int i = 0; i < m_desiredScratch.Count; i++)
            {
                m_desiredBySlot[m_desiredScratch[i].slot] = m_desiredScratch[i];
            }

            // Snapshot first — CreateEntity / DestroyEntity / AddComponent invalidate DynamicBuffer handles.
            m_existingScratch.Clear();
            m_resultScratch.Clear();
            if (EntityManager.TryGetBuffer(aggregate, true, out DynamicBuffer<ADRNameAggregateMarker> existingBuffer))
            {
                for (int i = 0; i < existingBuffer.Length; i++)
                {
                    m_existingScratch.Add(existingBuffer[i]);
                }
            }

            var matchedSlots = new HashSet<AdrAggregateMarkerSlot>();

            for (int i = 0; i < m_existingScratch.Count; i++)
            {
                var entry = m_existingScratch[i];
                if (entry.kind == AdrAggregateMarkerKind.Mileage && !mileageGenerationActive)
                {
                    DestroyOwnedMarker(entry.m_Marker, aggregate);
                    continue;
                }

                if (entry.kind == AdrAggregateMarkerKind.RoadEntrance && !roadEntranceGenerationActive)
                {
                    DestroyOwnedMarker(entry.m_Marker, aggregate);
                    continue;
                }

                if (!m_desiredBySlot.TryGetValue(entry.slot, out var desired))
                {
                    if (IsOwnedMarkerForAggregate(entry.m_Marker, aggregate))
                    {
                        DestroyOwnedMarker(entry.m_Marker, aggregate);
                    }

                    continue;
                }

                if (!IsOwnedMarkerForAggregate(entry.m_Marker, aggregate))
                {
                    continue;
                }

                matchedSlots.Add(entry.slot);

                if (!EntityManager.Exists(entry.m_Marker)
                    || EntityManager.HasComponent<Deleted>(entry.m_Marker)
                    || !IsOwnedMarkerForAggregate(entry.m_Marker, aggregate))
                {
                    Entity marker = SpawnMarker(aggregate, desired);
                    if (marker != Entity.Null)
                    {
                        m_resultScratch.Add(new ADRNameAggregateMarker(marker, desired.slot.kind, desired.slot));
                    }

                    continue;
                }

                var kindDefaults = m_kindSettings.GetDefaultsForAggregateSpawn(EntityManager, aggregate, desired.slot.kind);
                bool canSpawn = TryResolveSpawnPrefab(kindDefaults, out Entity desiredPrefab, out _);
                bool prefabMismatch = !canSpawn
                    || !EntityManager.TryGetComponent(entry.m_Marker, out PrefabRef prefabRef)
                    || prefabRef.m_Prefab != desiredPrefab
                    || (kindDefaults.useCustomAsset == EntityManager.HasComponent<ADRHighwayMarkerData>(entry.m_Marker));

                if (prefabMismatch)
                {
                    DestroyOwnedMarker(entry.m_Marker, aggregate);
                    Entity marker = SpawnMarker(aggregate, desired);
                    if (marker != Entity.Null)
                    {
                        m_resultScratch.Add(new ADRNameAggregateMarker(marker, desired.slot.kind, desired.slot));
                    }

                    continue;
                }

                bool needsMove = ShouldMoveMarker(aggregate, entry.m_Marker, desired);
                bool needsModDefaults = NeedsModMarkerKindDefaultsRefresh(entry.m_Marker, kindDefaults);
                if (m_forceKindDefaults || needsMove || needsModDefaults)
                {
                    if (needsMove)
                    {
                        MoveMarker(aggregate, entry.m_Marker, desired);
                    }

                    if (!kindDefaults.useCustomAsset && (m_forceKindDefaults || needsModDefaults))
                    {
                        ApplyKindDefaults(entry.m_Marker, desired.slot.kind, aggregate);
                    }
                }

                m_resultScratch.Add(new ADRNameAggregateMarker(entry.m_Marker, entry.kind, entry.slot));
            }

            foreach (var pair in m_desiredBySlot)
            {
                if (matchedSlots.Contains(pair.Key))
                {
                    continue;
                }

                Entity marker = SpawnMarker(aggregate, pair.Value);
                if (marker != Entity.Null)
                {
                    m_resultScratch.Add(new ADRNameAggregateMarker(marker, pair.Key.kind, pair.Key));
                }
            }

            // Re-acquire after structural changes and rewrite the sibling buffer.
            var markers = EntityManager.GetBuffer<ADRNameAggregateMarker>(aggregate);
            markers.Clear();
            for (int i = 0; i < m_resultScratch.Count; i++)
            {
                markers.Add(m_resultScratch[i]);
            }

            // Batch WE refresh after all creates/moves (per-spawn refresh during ModificationEnd is unsafe).
            bool anyModLayout = false;
            for (int i = 0; i < m_resultScratch.Count; i++)
            {
                Entity marker = m_resultScratch[i].m_Marker;
                if (marker == Entity.Null || !EntityManager.Exists(marker))
                {
                    continue;
                }

                if (EntityManager.HasComponent<ADRHighwayMarkerData>(marker))
                {
                    anyModLayout = true;
                    AdrPslRegistration.RefreshMarkerParams(marker);
                }
            }

            if (anyModLayout)
            {
                AdrPslRegistration.RefreshHighwayRouteNaming();
            }
        }

        private bool TryResolveSpawnPrefab(
            in AdrAggregateMarkerKindSettingsSystem.KindDefaults defaults,
            out Entity prefabEntity,
            out EntityArchetype archetype)
        {
            if (defaults.useCustomAsset)
            {
                if (!defaults.HasCompleteCustomPrefab)
                {
                    prefabEntity = Entity.Null;
                    archetype = default;
                    return false;
                }

                return AdrAggregateMarkerPrefabUtil.TryGetSpawnData(
                    EntityManager,
                    m_prefabSystem,
                    defaults.customPrefabType,
                    defaults.customPrefabName,
                    out prefabEntity,
                    out archetype);
            }

            return AdrAggregateMarkerPrefabUtil.TryGetHighwayMarkerSpawnData(
                EntityManager,
                m_prefabSystem,
                out prefabEntity,
                out archetype);
        }

        private bool HasHighwayRoute(Entity aggregate)
            => EntityManager.TryGetComponent(aggregate, out ADRNameAggregateHighwayData highway)
               && highway.HasHighwayRoute;

        private bool IsMileageGenerationActive(Entity aggregate)
        {
            if (!EntityManager.TryGetComponent(aggregate, out ADRNameAggregateMarkerRules rules)
                || !rules.mileageEnabled)
            {
                return false;
            }

            return HasHighwayRoute(aggregate)
                   && m_kindSettings.IsGenerationAllowedForKind(rules, AdrAggregateMarkerKind.Mileage);
        }

        private bool IsRoadEntranceGenerationActive(Entity aggregate)
        {
            if (!EntityManager.TryGetComponent(aggregate, out ADRNameAggregateMarkerRules rules)
                || !rules.roadEntranceEnabled)
            {
                return false;
            }

            return HasHighwayRoute(aggregate)
                   && m_kindSettings.IsGenerationAllowedForKind(rules, AdrAggregateMarkerKind.RoadEntrance);
        }

        private void GetSpawnTransform(
            Entity aggregate,
            in AdrAggregateMarkerDesiredSlot desired,
            out float3 worldPosition,
            out quaternion rotation)
        {
            var kindDefaults = m_kindSettings.GetDefaultsForAggregateSpawn(EntityManager, aggregate, desired.slot.kind);
            if (!kindDefaults.useCustomAsset)
            {
                worldPosition = desired.worldPosition;
                rotation = desired.rotation;
                return;
            }

            AdrAggregateMarkerSpawnOffsetUtil.Apply(
                desired.worldPosition,
                desired.rotation,
                kindDefaults.positionOffset,
                kindDefaults.rotationOffset,
                out worldPosition,
                out rotation);
        }

        /// <summary>
        /// Mod-marker spawn (not custom asset): refresh layout when preset / per-highway model slot
        /// changes but the resolved prefab entity is unchanged.
        /// </summary>
        private bool NeedsModMarkerKindDefaultsRefresh(
            Entity marker,
            in AdrAggregateMarkerKindSettingsSystem.KindDefaults kindDefaults)
        {
            if (kindDefaults.useCustomAsset)
            {
                return false;
            }

            if (!EntityManager.TryGetComponent(marker, out ADRHighwayMarkerData current))
            {
                return true;
            }

            return current.displayInformation != kindDefaults.displayInformation
                   || current.numericCustomParam1 != kindDefaults.numericCustomParam1
                   || current.numericCustomParam2 != kindDefaults.numericCustomParam2
                   || current.pylonCount != kindDefaults.pylonCount
                   || math.abs(current.pylonSpacing - kindDefaults.pylonSpacing) > 0.0001f
                   || current.pylonMaterial != kindDefaults.pylonMaterial
                   || current.pylonFormat != kindDefaults.pylonFormat
                   || math.abs(current.pylonHeight - kindDefaults.pylonHeight) > 0.0001f;
        }

        private bool ShouldMoveMarker(Entity aggregate, Entity marker, in AdrAggregateMarkerDesiredSlot desired)
        {
            if (!EntityManager.TryGetComponent(marker, out Attached attached)
                || attached.m_Parent != desired.edge
                || math.abs(attached.m_CurvePosition - desired.curvePos) > 0.001f)
            {
                return true;
            }

            if (!EntityManager.TryGetComponent(marker, out ADRNameAggregateOwnedMarker owned)
                || owned.m_Edge != desired.edge
                || math.abs(owned.m_CurvePosition - desired.curvePos) > 0.001f)
            {
                return true;
            }

            if (!EntityManager.TryGetComponent(marker, out Transform transform))
            {
                return true;
            }

            GetSpawnTransform(aggregate, desired, out float3 targetPosition, out quaternion targetRotation);

            if (math.distancesq(transform.m_Position, targetPosition) > 0.04f)
            {
                return true;
            }

            // Segment reverse keeps nearly the same position but needs +180° facing.
            float3 currentFwd = math.forward(transform.m_Rotation);
            float3 desiredFwd = math.forward(targetRotation);
            return math.dot(currentFwd, desiredFwd) < 0.999f;
        }

        private void MoveMarker(Entity aggregate, Entity marker, in AdrAggregateMarkerDesiredSlot desired)
        {
            GetSpawnTransform(aggregate, desired, out float3 worldPosition, out quaternion rotation);
            SetOrAdd(marker, new Attached
            {
                m_Parent = desired.edge,
                m_CurvePosition = desired.curvePos
            });
            EntityManager.SetComponentData(marker, new Transform(worldPosition, rotation));
            if (EntityManager.TryGetComponent(marker, out Owner owner))
            {
                owner.m_Owner = desired.edge;
                EntityManager.SetComponentData(marker, owner);
            }
            else
            {
                EntityManager.AddComponentData(marker, new Owner(desired.edge));
            }

            if (EntityManager.TryGetComponent(marker, out ADRNameAggregateOwnedMarker owned))
            {
                owned.m_Edge = desired.edge;
                owned.m_CurvePosition = desired.curvePos;
                owned.kind = desired.slot.kind;
                owned.slot = desired.slot;
                EntityManager.SetComponentData(marker, owned);
            }

            EnsureTag<Updated>(marker);
        }

        private Entity SpawnMarker(Entity aggregate, in AdrAggregateMarkerDesiredSlot desired)
        {
            var kindDefaults = m_kindSettings.GetDefaultsForAggregateSpawn(EntityManager, aggregate, desired.slot.kind);
            if (!TryResolveSpawnPrefab(kindDefaults, out Entity prefabEntity, out EntityArchetype archetype)
                || prefabEntity == Entity.Null
                || !archetype.Valid)
            {
                // Incomplete custom PrefabID or missing prefab: leave slot empty (no mod-marker fallback).
                return Entity.Null;
            }

            try
            {
                GetSpawnTransform(aggregate, desired, out float3 worldPosition, out quaternion rotation);
                Entity marker = EntityManager.CreateEntity(archetype);
                SetOrAdd(marker, new PrefabRef(prefabEntity));
                SetOrAdd(marker, new Transform(worldPosition, rotation));
                // Attached kept for WE sibling formulas; AttachPositionSystem query excludes owned markers.
                SetOrAdd(marker, new Attached
                {
                    m_Parent = desired.edge,
                    m_CurvePosition = desired.curvePos
                });
                SetOrAdd(marker, new Owner(desired.edge));
                EnsureTag<Secondary>(marker);
                SetOrAdd(marker, new ADRNameAggregateOwnedMarker
                {
                    m_Aggregate = aggregate,
                    kind = desired.slot.kind,
                    slot = desired.slot,
                    m_Edge = desired.edge,
                    m_CurvePosition = desired.curvePos
                });
                if (!kindDefaults.useCustomAsset)
                {
                    ApplyKindDefaults(marker, desired.slot.kind, aggregate);
                }

                // Mirror SecondaryObjectSystem / ApplyObjects: Applied + Created + Updated.
                EnsureTag<Applied>(marker);
                EnsureTag<Created>(marker);
                EnsureTag<Updated>(marker);
                return marker;
            }
            catch (Exception ex)
            {
                LogUtils.DoErrorLog($"ADR aggregate markers: spawn failed for aggregate {aggregate.Index}: {ex}");
                return Entity.Null;
            }
        }

        private void SetOrAdd<T>(Entity entity, T data) where T : unmanaged, IComponentData
        {
            if (EntityManager.HasComponent<T>(entity))
            {
                EntityManager.SetComponentData(entity, data);
            }
            else
            {
                EntityManager.AddComponentData(entity, data);
            }
        }

        private void EnsureTag<T>(Entity entity) where T : unmanaged, IComponentData
        {
            if (!EntityManager.HasComponent<T>(entity))
            {
                EntityManager.AddComponent<T>(entity);
            }
        }

        private void ApplyKindDefaults(Entity marker, AdrAggregateMarkerKind kind, Entity aggregate)
        {
            var defaults = m_kindSettings.GetDefaultsForAggregateSpawn(EntityManager, aggregate, kind);
            var data = new ADRHighwayMarkerData
            {
                Initialized = true,
                displayInformation = defaults.displayInformation,
                numericCustomParam1 = defaults.numericCustomParam1,
                numericCustomParam2 = defaults.numericCustomParam2,
                pylonCount = defaults.pylonCount,
                pylonSpacing = defaults.pylonSpacing,
                pylonHeight = defaults.pylonHeight,
                pylonMaterial = defaults.pylonMaterial,
                pylonFormat = defaults.pylonFormat
            };

            if (EntityManager.HasComponent<ADRHighwayMarkerData>(marker))
            {
                EntityManager.SetComponentData(marker, data);
            }
            else
            {
                EntityManager.AddComponentData(marker, data);
            }

            if (!EntityManager.HasComponent<ADRHighwayMarkerDataDirty>(marker))
            {
                EntityManager.AddComponent<ADRHighwayMarkerDataDirty>(marker);
            }
        }

        private void DestroyOwnedMarker(Entity marker, Entity aggregate)
        {
            if (marker == Entity.Null || !EntityManager.Exists(marker))
            {
                return;
            }

            if (!EntityManager.TryGetComponent(marker, out ADRNameAggregateOwnedMarker owned)
                || owned.m_Aggregate != aggregate)
            {
                return;
            }

            // Soft-delete so SearchSystem (Any=Updated|Deleted) can remove the static-tree entry
            // before CleanUp destroys the entity. Hard DestroyEntity leaves stale tree refs and
            // crashes on rapid enable/disable.
            if (!EntityManager.HasComponent<Deleted>(marker))
            {
                EntityManager.AddComponent<Deleted>(marker);
            }

            EnsureTag<Updated>(marker);
        }

        private bool IsOwnedMarkerForAggregate(Entity marker, Entity aggregate)
        {
            return marker != Entity.Null
                   && EntityManager.Exists(marker)
                   && !EntityManager.HasComponent<Deleted>(marker)
                   && EntityManager.TryGetComponent(marker, out ADRNameAggregateOwnedMarker owned)
                   && owned.m_Aggregate == aggregate;
        }

        /// <summary>MK-08: call when membership, rules, highway, or geometry change.</summary>
        public static void MarkMarkersDirty(EntityManager entityManager, Entity aggregate)
            => AdrAggregateMarkerDirtyUtil.MarkMarkersDirty(entityManager, aggregate);
    }
}