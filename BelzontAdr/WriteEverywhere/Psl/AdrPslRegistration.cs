using Belzont.Utils;
using BridgeWE;
using Colossal.Entities;
using Game.Common;
using Game.Net;
using System;
using System.Collections.Generic;
using System.Reflection;
using Unity.Entities;

namespace BelzontAdr.Psl
{
    public static class AdrPslRegistration
    {
        public static void Register()
        {
            try
            {
                var asm = typeof(AddressesCs2Mod).Assembly;
                if (!WEUpdateGroupBridge.RegisterUpdateGroupNamespace(asm, AdrUpdateGroups.Namespace))
                {
                    LogUtils.DoWarnLog($"PSL: failed to claim namespace 0x{AdrUpdateGroups.Namespace:X4}");
                    return;
                }

                WEUpdateGroupBridge.RegisterUpdateGroup(asm, AdrUpdateGroups.RoadMarkerParams, AdrUpdateGroups.HexKey(AdrUpdateGroups.RoadMarkerParams));
                WEUpdateGroupBridge.RegisterUpdateGroup(asm, AdrUpdateGroups.HighwayRouteNaming, AdrUpdateGroups.HexKey(AdrUpdateGroups.HighwayRouteNaming));
                WEUpdateGroupBridge.RegisterUpdateGroup(asm, AdrUpdateGroups.AdrNameAggregateMembership, AdrUpdateGroups.HexKey(AdrUpdateGroups.AdrNameAggregateMembership));
                WEUpdateGroupBridge.RegisterUpdateGroup(asm, AdrUpdateGroups.TrafficSignMarkerMetadata, AdrUpdateGroups.HexKey(AdrUpdateGroups.TrafficSignMarkerMetadata));

                RegisterFormulas(asm);
            }
            catch (NotImplementedException)
            {
                LogUtils.DoWarnLog("PSL: UpdateGroupBridge not patched (Write Everywhere too old?); skipping registration.");
            }
            catch (Exception ex)
            {
                LogUtils.DoWarnLog($"PSL: registration failed: {ex.Message}");
            }
        }

        public static void Refresh(params uint[] groups)
        {
            try { WEUpdateGroupBridge.RefreshGroup(groups); }
            catch (NotImplementedException) { /* WE too old */ }
        }

        public static void RefreshMarkerParams(Entity subject)
        {
            try { WEUpdateGroupBridge.RefreshGroup(subject, AdrUpdateGroups.RoadMarkerParams); }
            catch (NotImplementedException) { /* WE too old */ }
        }

        public static void RefreshTrafficSignMarkerMetadata(Entity subject)
        {
            try { WEUpdateGroupBridge.RefreshGroup(subject, AdrUpdateGroups.TrafficSignMarkerMetadata); }
            catch (NotImplementedException) { /* WE too old */ }
        }

        public static void RefreshHighwayRouteNaming()
            => Refresh(AdrUpdateGroups.HighwayRouteNaming);

        public static void RefreshBuildingAddress()
            => Refresh(AdrUpdateGroups.BuildingAddress);

        public static void RefreshEntityDisplayName()
            => Refresh(AdrUpdateGroups.EntityDisplayName);

        public static void RefreshAdrNameAggregateMembership()
            => Refresh(AdrUpdateGroups.AdrNameAggregateMembership);

        public static void RefreshRoadAggregation(Entity edge)
        {
            if (edge == Entity.Null)
                return;
            try { WEUpdateGroupBridge.RefreshGroup(edge, AdrUpdateGroups.RoadAggregation); }
            catch (NotImplementedException) { /* WE too old */ }
        }

        /// <summary>
        /// City-wide WE + ADR groups for naming/addressing/membership consumers (street plates, highway formulae).
        /// </summary>
        public static void NotifyRoadConsumersChanged()
        {
            Refresh(
                AdrUpdateGroups.BuildingAddress,
                AdrUpdateGroups.EntityDisplayName,
                AdrUpdateGroups.HighwayRouteNaming,
                AdrUpdateGroups.AdrNameAggregateMembership,
                // Null-subject: prop layouts (street plates) that list RoadAggregation; per-edge fan-out covers edge-targeted layouts.
                AdrUpdateGroups.RoadAggregation);
        }

        /// <summary>
        /// Highway registry CRUD: naming + addressing (mileage ref) without membership topology.
        /// </summary>
        public static void NotifyHighwayRegistryChanged()
        {
            Refresh(
                AdrUpdateGroups.HighwayRouteNaming,
                AdrUpdateGroups.EntityDisplayName,
                AdrUpdateGroups.BuildingAddress);
        }

        /// <summary>
        /// Shared dirty for ADR aggregate highway/membership/custom-name consumers.
        /// Marks ECS Updated, invalidates edge address caches, fans out <see cref="AdrUpdateGroups.RoadAggregation"/>
        /// to every affected edge (ADR members + sibling edges on their vanilla aggregates), MarkRoadsDirty, and PSL Refresh.
        /// </summary>
        public static void DirtyAdrAggregateConsumers(EntityManager em, Entity adrAggregate, Entity stolenFrom = default)
            => DirtyAdrAggregateConsumers(em, adrAggregate, stolenFrom, extraEdge: default);

        /// <param name="extraEdge">Edge already detached from ADR buffers (e.g. RemoveMember) that must still be signaled.</param>
        public static void DirtyAdrAggregateConsumers(EntityManager em, Entity adrAggregate, Entity stolenFrom, Entity extraEdge)
        {
            MarkAggregateEcsDirty(em, adrAggregate);
            MarkAggregateEcsDirty(em, stolenFrom);

            var edges = new HashSet<Entity>();
            CollectAffectedEdges(em, adrAggregate, edges);
            CollectAffectedEdges(em, stolenFrom, edges);
            if (extraEdge != Entity.Null)
                edges.Add(extraEdge);

            SignalAffectedEdges(em, edges);

            var world = World.DefaultGameObjectInjectionWorld;
            world?.GetExistingSystemManaged<AdrMainSystem>()?.MarkRoadsDirty();

            // MarkRoadsDirty already refreshes BuildingAddress + EntityDisplayName; still refresh ADR groups.
            Refresh(
                AdrUpdateGroups.HighwayRouteNaming,
                AdrUpdateGroups.AdrNameAggregateMembership);
            // BuildingAddress / EntityDisplayName: ensure even if MarkRoadsDirty was no-op (already dirty).
            RefreshBuildingAddress();
            RefreshEntityDisplayName();
        }

        /// <summary>
        /// Invalidate address caches + <see cref="AdrUpdateGroups.RoadAggregation"/> on edges (and their vanilla aggregate siblings).
        /// </summary>
        public static void SignalAffectedEdges(EntityManager em, IEnumerable<Entity> seedEdges)
        {
            var edges = new HashSet<Entity>();
            if (seedEdges != null)
            {
                foreach (var edge in seedEdges)
                {
                    if (edge != Entity.Null)
                        edges.Add(edge);
                }
            }
            ExpandVanillaAggregateSiblings(em, edges);
            foreach (var edge in edges)
            {
                AdrEdgeAddressRangeSystem.InvalidateEdge(edge);
                if (em.Exists(edge) && em.TryGetComponent(edge, out Aggregated aggregated) && aggregated.m_Aggregate != Entity.Null)
                    MarkAggregateEcsDirty(em, aggregated.m_Aggregate);
                RefreshRoadAggregation(edge);
            }
            if (edges.Count > 0)
            {
                // Also city-wide: TargetEntity for street plates is the prop, not the edge.
                Refresh(AdrUpdateGroups.RoadAggregation);
            }
        }

        private static void CollectAffectedEdges(EntityManager em, Entity aggregate, HashSet<Entity> edges)
        {
            if (aggregate == Entity.Null || !em.Exists(aggregate))
                return;

            if (em.TryGetBuffer(aggregate, true, out DynamicBuffer<ADRNameAggregateElement> adrElements))
            {
                for (int i = 0; i < adrElements.Length; i++)
                {
                    var edge = adrElements[i].m_Edge;
                    if (edge != Entity.Null)
                        edges.Add(edge);
                }
            }

            if (em.TryGetBuffer(aggregate, true, out DynamicBuffer<AggregateElement> vanillaElements))
            {
                for (int i = 0; i < vanillaElements.Length; i++)
                {
                    var edge = vanillaElements[i].m_Edge;
                    if (edge != Entity.Null)
                        edges.Add(edge);
                }
            }

            ExpandVanillaAggregateSiblings(em, edges);
        }

        private static void ExpandVanillaAggregateSiblings(EntityManager em, HashSet<Entity> edges)
        {
            if (edges.Count == 0)
                return;

            var seeds = new List<Entity>(edges);
            for (int i = 0; i < seeds.Count; i++)
            {
                var edge = seeds[i];
                if (!em.Exists(edge) || !em.TryGetComponent(edge, out Aggregated aggregated) || aggregated.m_Aggregate == Entity.Null)
                    continue;
                if (!em.TryGetBuffer(aggregated.m_Aggregate, true, out DynamicBuffer<AggregateElement> members))
                    continue;
                for (int m = 0; m < members.Length; m++)
                {
                    var sibling = members[m].m_Edge;
                    if (sibling != Entity.Null)
                        edges.Add(sibling);
                }
            }
        }

        private static void MarkAggregateEcsDirty(EntityManager em, Entity entity)
        {
            if (entity == Entity.Null || !em.Exists(entity))
                return;
            if (!em.HasComponent<Updated>(entity))
                em.AddComponent<Updated>(entity);
            if (!em.HasComponent<BatchesUpdated>(entity))
                em.AddComponent<BatchesUpdated>(entity);
        }

        private static void RegisterFormulas(Assembly assembly)
        {
            foreach (var type in assembly.GetTypes())
            {
                var cat = type.GetCustomAttribute<ModFormulaCategoryAttribute>();
                if (cat == null) continue;
                if (!WEUpdateGroupBridge.RegisterFormulaUtilityClass(type, cat.Category)) continue;

                foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
                {
                    var formula = method.GetCustomAttribute<ModFormulaAttribute>();
                    if (formula == null) continue;
                    WEUpdateGroupBridge.RegisterFormulaRequiredUpdateGroups(method, formula.RequiredUpdateGroups ?? Array.Empty<uint>());
                }
            }
        }
    }
}
