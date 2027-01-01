using BelzontAdr.Psl;
using Colossal.Entities;
using Game.Common;
using Game.Net;
using Game.Objects;
using Game.Tools;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;

namespace BelzontAdr
{
    /// <summary>
    /// Keeps ADR membership coherent with net tools the way vanilla keeps <see cref="Aggregated"/>:
    /// temps/replacements copy membership from <see cref="Temp.m_Original"/> (or clear it when the
    /// original had none); only truly new Created edges may be auto-enrolled (bridging chains /
    /// gap-fill). Preview must not steal membership off live originals into the ADR buffer.
    /// </summary>
    public partial class AdrNameAggregateMaintenanceSystem : SystemBase
    {
        private EntityQuery m_tempEdgesQuery;
        private EntityQuery m_createdTempEdgesQuery;
        private EntityQuery m_createdPermanentEdgesQuery;
        private EntityQuery m_adrAggregatesQuery;
        private AdrNameAggregateMembershipSystem m_membership;
        private AdrRoadGroupingController m_roadGroupingController;

        /// <summary>
        /// Created edges that had a non-null <see cref="Temp.m_Original"/> (replacements/modifies).
        /// Survives Temp strip for the rest of the Created lifetime so they are not treated as new.
        /// </summary>
        private readonly HashSet<Entity> m_knownReplacements = new HashSet<Entity>();

        /// <summary>
        /// original → replacement edges, recorded while Temp is still present so remap still works
        /// after Temp is stripped on apply (Created-only successors).
        /// </summary>
        private readonly Dictionary<Entity, List<Entity>> m_pendingRemaps = new Dictionary<Entity, List<Entity>>();

        private EntityQuery m_adrLinkedEdgesQuery;
        private EntityQuery m_updatedAdrMemberEdgesQuery;
        private EntityQuery m_changedJunctionRampsQuery;

        private ComponentLookup<ADRNameAggregated> m_adrLinkedLookup;

        /// <summary>Per-aggregate member edge sets for orphan heal (cleared/rebuilt each heal pass).</summary>
        private readonly Dictionary<Entity, HashSet<Entity>> m_healMemberIndex = new Dictionary<Entity, HashSet<Entity>>();

        private readonly HashSet<Entity> m_healedAggregates = new HashSet<Entity>();

        protected override void OnCreate()
        {
            base.OnCreate();
            m_membership = World.GetOrCreateSystemManaged<AdrNameAggregateMembershipSystem>();
            m_roadGroupingController = World.GetOrCreateSystemManaged<AdrRoadGroupingController>();

            m_tempEdgesQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<Edge>(),
                    ComponentType.ReadOnly<Temp>()
                },
                None = new[]
                {
                    ComponentType.ReadOnly<Deleted>()
                }
            });

            m_updatedAdrMemberEdgesQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<Edge>(),
                    ComponentType.ReadOnly<ADRNameAggregated>(),
                    ComponentType.ReadOnly<Updated>()
                },
                None = new[]
                {
                    ComponentType.ReadOnly<Deleted>(),
                    ComponentType.ReadOnly<Temp>()
                }
            });

            // Ramp edges are deliberately ungrouped. A node move, split or
            // removal can change their connections without touching an ADR member.
            m_changedJunctionRampsQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<ADRJunctionRamp>() },
                Any = new[] { ComponentType.ReadOnly<Updated>(), ComponentType.ReadOnly<Deleted>() },
                None = new[] { ComponentType.ReadOnly<Temp>() }
            });

            m_createdTempEdgesQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<Edge>(),
                    ComponentType.ReadOnly<Created>(),
                    ComponentType.ReadOnly<Temp>()
                },
                None = new[]
                {
                    ComponentType.ReadOnly<Deleted>()
                }
            });

            m_createdPermanentEdgesQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<Edge>(),
                    ComponentType.ReadOnly<Created>()
                },
                None = new[]
                {
                    ComponentType.ReadOnly<Deleted>(),
                    ComponentType.ReadOnly<Temp>()
                }
            });

            m_adrAggregatesQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<ADRNameAggregate>(),
                    ComponentType.ReadOnly<ADRNameAggregateElement>()
                },
                None = new[]
                {
                    ComponentType.ReadOnly<Temp>(),
                    ComponentType.ReadOnly<Deleted>()
                }
            });

            m_adrLinkedEdgesQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<Edge>(),
                    ComponentType.ReadOnly<ADRNameAggregated>()
                },
                None = new[]
                {
                    ComponentType.ReadOnly<Deleted>(),
                    ComponentType.ReadOnly<Temp>()
                }
            });

            m_adrLinkedLookup = GetComponentLookup<ADRNameAggregated>(true);

            RequireAnyForUpdate(
               m_tempEdgesQuery,
               m_createdTempEdgesQuery,
               m_createdPermanentEdgesQuery,
               m_changedJunctionRampsQuery,
               m_updatedAdrMemberEdgesQuery);
        }

        protected override void OnUpdate()
        {
            if (!m_changedJunctionRampsQuery.IsEmptyIgnoreFilter)
            {
                World.GetExistingSystemManaged<AdrJunctionSystem>()?.Invalidate();
                if (m_tempEdgesQuery.IsEmptyIgnoreFilter && m_createdTempEdgesQuery.IsEmptyIgnoreFilter
                    && m_createdPermanentEdgesQuery.IsEmptyIgnoreFilter && m_updatedAdrMemberEdgesQuery.IsEmptyIgnoreFilter)
                    return;
            }

            // Replacement/modify temps: copy ADR from original, or strip if original had none.
            SyncTempEdgesFromOriginal();
            PruneKnownReplacements();

            // In-place geometry / reverse-tool updates: regenerate marker poses (facing + snap).
            var geometryDirtyAggregates = CollectAggregatesWithUpdatedMembers();

            if (m_adrAggregatesQuery.IsEmptyIgnoreFilter)
            {
                PrunePendingRemaps();
                return;
            }

            var oldToNew = BuildAppliedOldToNewMap();
            bool hadAppliedRemap = oldToNew.Count > 0;
            bool hasCreatedPermanent = !m_createdPermanentEdgesQuery.IsEmptyIgnoreFilter;
            bool netTopologyChanged = hadAppliedRemap || hasCreatedPermanent;

            HashSet<Entity> absorbedChains = hasCreatedPermanent
                ? AbsorbCreatedBridgingChains()
                : null;

            using var aggregates = m_adrAggregatesQuery.ToEntityArray(Allocator.Temp);
            bool anyChanged = false;

            for (int a = 0; a < aggregates.Length; a++)
            {
                Entity aggregate = aggregates[a];
                if (!m_membership.IsAdrNameAggregate(aggregate))
                {
                    continue;
                }

                // Backfill highway component on ADR aggregates from saves predating HW-01.
                m_membership.EnsureHighwayData(aggregate);
                // Backfill marker rules + sibling buffer from saves predating MK-01.
                m_membership.EnsureMarkerRules(aggregate);
                // Backfill stored AdrNetKind from first member when None (pre-NET-01 saves).
                m_membership.EnsureNetKind(aggregate);

                bool touched = RemapAndDropDeadMembers(aggregate, oldToNew, out bool changed);
                if (!m_membership.IsAdrNameAggregate(aggregate))
                {
                    anyChanged = true;
                    continue;
                }

                bool geometryDirty = geometryDirtyAggregates != null && geometryDirtyAggregates.Contains(aggregate);
                if (((changed && hadAppliedRemap) || geometryDirty)
                    && SuspendOwnedMarkersForMaintenance(aggregate, oldToNew, geometryDirty))
                {
                    changed = true;
                }

                if (absorbedChains != null && absorbedChains.Contains(aggregate))
                {
                    changed = true;
                }

                if ((netTopologyChanged || touched) && GapFillNewEdgesOnly(aggregate))
                {
                    changed = true;
                }

                if (geometryDirty)
                {
                    // Reverse / curve update: markers must rebuild; membership order usually unchanged.
                    AdrAggregateMarkerReconcileSystem.MarkMarkersDirty(EntityManager, aggregate);
                    anyChanged = true;
                }

                if (changed && m_membership.IsAdrNameAggregate(aggregate))
                {
                    m_membership.ResortMembers(aggregate);
                    MarkDirty(aggregate);
                    anyChanged = true;
                }
            }

            if (netTopologyChanged)
            {
                HealAllOrphanMemberLinks(aggregates);
                foreach (Entity healedAggregate in m_healedAggregates)
                {
                    if (!m_membership.IsAdrNameAggregate(healedAggregate))
                    {
                        continue;
                    }

                    m_membership.ResortMembers(healedAggregate);
                    MarkDirty(healedAggregate);
                    anyChanged = true;
                }
            }

            // Drop consumed remaps only after remap/heal had a chance to use them.
            PrunePendingRemaps(oldToNew);

            if (anyChanged) m_roadGroupingController.InvalidateSegmentCards();
            if (anyChanged || netTopologyChanged)
                World.GetExistingSystemManaged<AdrJunctionSystem>()?.OnRoadsChanged(anyChanged, oldToNew);
        }

        /// <summary>
        /// For every temp edge with an original: if the original is in an ADR, copy the link;
        /// if not, ensure the temp/replacement is not in any ADR. Marks replacements so they
        /// are never treated as "really new" after Temp is stripped.
        /// </summary>
        private void SyncTempEdgesFromOriginal()
        {
            if (m_tempEdgesQuery.IsEmptyIgnoreFilter)
            {
                return;
            }

            using var temps = m_tempEdgesQuery.ToEntityArray(Allocator.Temp);
            for (int i = 0; i < temps.Length; i++)
            {
                Entity tempEdge = temps[i];
                if (!EntityManager.TryGetComponent(tempEdge, out Temp temp)
                    || temp.m_Original == Entity.Null
                    || temp.m_Original == tempEdge
                    || !EntityManager.Exists(temp.m_Original))
                {
                    continue;
                }

                m_knownReplacements.Add(tempEdge);
                RecordPendingRemap(temp.m_Original, tempEdge);

                Entity original = temp.m_Original;
                if (EntityManager.TryGetComponent(original, out ADRNameAggregated sourceLink)
                    && sourceLink.m_Aggregate != Entity.Null
                    && m_membership.IsAdrNameAggregate(sourceLink.m_Aggregate))
                {
                    if (EntityManager.TryGetComponent(tempEdge, out ADRNameAggregated existing)
                        && existing.m_Aggregate == sourceLink.m_Aggregate
                        && existing.preventPropagation == sourceLink.preventPropagation
                        && existing.numberOverrideActive == sourceLink.numberOverrideActive
                        && existing.numberOverride == sourceLink.numberOverride)
                    {
                        continue;
                    }

                    if (EntityManager.HasComponent<ADRNameAggregated>(tempEdge))
                    {
                        EntityManager.SetComponentData(tempEdge, sourceLink);
                    }
                    else
                    {
                        EntityManager.AddComponentData(tempEdge, sourceLink);
                    }
                }
                else
                {
                    ClearAdrMembershipFromEdge(tempEdge);
                }
            }
        }

        private void RecordPendingRemap(Entity original, Entity neu)
        {
            if (original == Entity.Null
                || neu == Entity.Null
                || original == neu)
            {
                return;
            }

            if (!m_pendingRemaps.TryGetValue(original, out var list))
            {
                list = new List<Entity>(2);
                m_pendingRemaps[original] = list;
            }

            if (!list.Contains(neu))
            {
                list.Add(neu);
            }
        }

        /// <summary>
        /// Member edges Updated in place (road reverse tool, grade/curve edits, etc.).
        /// </summary>
        private HashSet<Entity> CollectAggregatesWithUpdatedMembers()
        {
            if (m_updatedAdrMemberEdgesQuery.IsEmptyIgnoreFilter)
            {
                return null;
            }

            var dirty = new HashSet<Entity>();
            using var edges = m_updatedAdrMemberEdgesQuery.ToEntityArray(Allocator.Temp);
            for (int i = 0; i < edges.Length; i++)
            {
                if (!EntityManager.TryGetComponent(edges[i], out ADRNameAggregated link)
                    || link.m_Aggregate == Entity.Null
                    || !m_membership.IsAdrNameAggregate(link.m_Aggregate))
                {
                    continue;
                }

                dirty.Add(link.m_Aggregate);
            }

            return dirty.Count > 0 ? dirty : null;
        }

        private void PruneKnownReplacements()
        {
            if (m_knownReplacements.Count == 0)
            {
                return;
            }

            m_knownReplacements.RemoveWhere(edge =>
                edge == Entity.Null
                || !EntityManager.Exists(edge)
                || EntityManager.HasComponent<Deleted>(edge)
                || !EntityManager.HasComponent<Created>(edge));
        }

        private void PrunePendingRemaps(Dictionary<Entity, List<Entity>> appliedRemaps = null)
        {
            if (m_pendingRemaps.Count == 0)
            {
                return;
            }

            var deadOriginals = new List<Entity>();
            foreach (var pair in m_pendingRemaps)
            {
                Entity original = pair.Key;
                var list = pair.Value;
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    Entity neu = list[i];
                    if (neu == Entity.Null
                        || !EntityManager.Exists(neu)
                        || EntityManager.HasComponent<Deleted>(neu))
                    {
                        list.RemoveAt(i);
                    }
                }

                bool originalGone = original == Entity.Null
                    || !EntityManager.Exists(original)
                    || EntityManager.HasComponent<Deleted>(original);
                bool applied = appliedRemaps != null && appliedRemaps.ContainsKey(original);

                // Consumed apply, or no live successors left for a gone/stale original.
                if ((applied && originalGone) || list.Count == 0)
                {
                    deadOriginals.Add(original);
                }
            }

            for (int i = 0; i < deadOriginals.Count; i++)
            {
                m_pendingRemaps.Remove(deadOriginals[i]);
            }
        }

        private bool IsReallyNewEdge(Entity edge)
        {
            if (edge == Entity.Null
                || !EntityManager.Exists(edge)
                || EntityManager.HasComponent<Deleted>(edge)
                || !EntityManager.HasComponent<Created>(edge)
                || m_knownReplacements.Contains(edge))
            {
                return false;
            }

            if (EntityManager.TryGetComponent(edge, out Temp temp))
            {
                return temp.m_Original == Entity.Null;
            }

            // Permanent Created and never seen as a Temp-with-original replacement.
            return true;
        }

        private void ClearAdrMembershipFromEdge(Entity edge)
        {
            if (!EntityManager.TryGetComponent(edge, out ADRNameAggregated link)
                || link.m_Aggregate == Entity.Null)
            {
                if (EntityManager.HasComponent<ADRNameAggregated>(edge))
                {
                    EntityManager.RemoveComponent<ADRNameAggregated>(edge);
                }
                return;
            }

            if (m_membership.IsAdrNameAggregate(link.m_Aggregate))
            {
                m_membership.RemoveMember(link.m_Aggregate, edge);
            }

            if (EntityManager.HasComponent<ADRNameAggregated>(edge))
            {
                EntityManager.RemoveComponent<ADRNameAggregated>(edge);
            }
        }

        /// <summary>
        /// Enroll a whole Created chain that bridges two propagating members of the same ADR.
        /// Candidates must be really new (not replacements of an original).
        /// </summary>
        private HashSet<Entity> AbsorbCreatedBridgingChains()
        {
            var dirtyAggregates = new HashSet<Entity>();
            using var created = m_createdPermanentEdgesQuery.ToEntityArray(Allocator.Temp);

            var candidates = new List<Entity>(created.Length);
            var candidateSet = new HashSet<Entity>();
            for (int i = 0; i < created.Length; i++)
            {
                Entity edge = created[i];
                if (!IsReallyNewEdge(edge)
                    || !EntityManager.HasComponent<Edge>(edge)
                    || AdrRoadAddressNumbering.TryGetAdrAggregate(EntityManager, edge, out _))
                {
                    continue;
                }

                if (candidateSet.Add(edge))
                {
                    candidates.Add(edge);
                }
            }

            if (candidates.Count == 0)
            {
                return dirtyAggregates;
            }

            var nodeToCandidates = new Dictionary<Entity, List<Entity>>();
            for (int i = 0; i < candidates.Count; i++)
            {
                if (!EntityManager.TryGetComponent(candidates[i], out Edge netEdge))
                {
                    continue;
                }

                AddIncident(nodeToCandidates, netEdge.m_Start, candidates[i]);
                AddIncident(nodeToCandidates, netEdge.m_End, candidates[i]);
            }

            var neighbors = new Dictionary<Entity, List<Entity>>(candidates.Count);
            for (int i = 0; i < candidates.Count; i++)
            {
                neighbors[candidates[i]] = new List<Entity>(2);
            }

            foreach (var pair in nodeToCandidates)
            {
                var atNode = pair.Value;
                for (int i = 0; i < atNode.Count; i++)
                {
                    for (int j = i + 1; j < atNode.Count; j++)
                    {
                        AddUnique(neighbors[atNode[i]], atNode[j]);
                        AddUnique(neighbors[atNode[j]], atNode[i]);
                    }
                }
            }

            var remaining = new HashSet<Entity>(candidates);
            while (remaining.Count > 0)
            {
                Entity seed = Entity.Null;
                foreach (var e in remaining)
                {
                    seed = e;
                    break;
                }

                var component = new List<Entity>();
                var queue = new Queue<Entity>();
                queue.Enqueue(seed);
                remaining.Remove(seed);
                while (queue.Count > 0)
                {
                    Entity cur = queue.Dequeue();
                    component.Add(cur);
                    if (!neighbors.TryGetValue(cur, out var nexts))
                    {
                        continue;
                    }

                    for (int i = 0; i < nexts.Count; i++)
                    {
                        if (remaining.Remove(nexts[i]))
                        {
                            queue.Enqueue(nexts[i]);
                        }
                    }
                }

                if (TryAbsorbCreatedComponent(component, candidateSet, nodeToCandidates, out Entity adr))
                {
                    dirtyAggregates.Add(adr);
                }
            }

            return dirtyAggregates;
        }

        private bool TryAbsorbCreatedComponent(
            List<Entity> component,
            HashSet<Entity> candidateSet,
            Dictionary<Entity, List<Entity>> nodeToCandidates,
            out Entity adrAggregate)
        {
            adrAggregate = Entity.Null;

            var componentSet = new HashSet<Entity>(component);
            var endNodes = new List<Entity>();
            foreach (var pair in nodeToCandidates)
            {
                Entity node = pair.Key;
                int degree = 0;
                var atNode = pair.Value;
                for (int i = 0; i < atNode.Count; i++)
                {
                    if (componentSet.Contains(atNode[i]))
                    {
                        degree++;
                    }
                }

                if (degree == 1)
                {
                    endNodes.Add(node);
                }
            }

            if (endNodes.Count < 2)
            {
                return false;
            }

            var adrEndNodes = new Dictionary<Entity, HashSet<Entity>>();
            for (int n = 0; n < endNodes.Count; n++)
            {
                Entity endNode = endNodes[n];
                if (!EntityManager.TryGetBuffer(endNode, true, out DynamicBuffer<ConnectedEdge> connected))
                {
                    continue;
                }

                for (int c = 0; c < connected.Length; c++)
                {
                    Entity other = connected[c].m_Edge;
                    if (other == Entity.Null
                        || candidateSet.Contains(other)
                        || !EntityManager.TryGetComponent(other, out ADRNameAggregated link)
                        || link.m_Aggregate == Entity.Null
                        || link.preventPropagation
                        || !m_membership.IsAdrNameAggregate(link.m_Aggregate))
                    {
                        continue;
                    }

                    if (!adrEndNodes.TryGetValue(link.m_Aggregate, out var ends))
                    {
                        ends = new HashSet<Entity>();
                        adrEndNodes[link.m_Aggregate] = ends;
                    }

                    ends.Add(endNode);
                }
            }

            Entity chosen = Entity.Null;
            foreach (var pair in adrEndNodes)
            {
                if (pair.Value.Count >= 2)
                {
                    chosen = pair.Key;
                    break;
                }
            }

            if (chosen == Entity.Null)
            {
                return false;
            }

            bool addedAny = false;
            for (int i = 0; i < component.Count; i++)
            {
                if (m_membership.AddMember(chosen, component[i]))
                {
                    addedAny = true;
                }
            }

            if (!addedAny)
            {
                return false;
            }

            adrAggregate = chosen;
            return true;
        }

        private static void AddIncident(Dictionary<Entity, List<Entity>> nodeToEdges, Entity node, Entity edge)
        {
            if (node == Entity.Null)
            {
                return;
            }

            if (!nodeToEdges.TryGetValue(node, out var list))
            {
                list = new List<Entity>(2);
                nodeToEdges[node] = list;
            }

            if (!list.Contains(edge))
            {
                list.Add(edge);
            }
        }

        private static void AddUnique(List<Entity> list, Entity value)
        {
            if (!list.Contains(value))
            {
                list.Add(value);
            }
        }

        private Dictionary<Entity, List<Entity>> BuildAppliedOldToNewMap()
        {
            var map = new Dictionary<Entity, List<Entity>>();

            void AddMapping(Entity original, Entity neu)
            {
                if (original == Entity.Null
                    || neu == Entity.Null
                    || original == neu
                    || !EntityManager.Exists(neu)
                    || EntityManager.HasComponent<Deleted>(neu))
                {
                    return;
                }

                bool originalDeleted = !EntityManager.Exists(original)
                    || EntityManager.HasComponent<Deleted>(original);
                if (!originalDeleted)
                {
                    return;
                }

                m_knownReplacements.Add(neu);

                if (!map.TryGetValue(original, out var list))
                {
                    list = new List<Entity>(2);
                    map[original] = list;
                }

                if (!list.Contains(neu))
                {
                    list.Add(neu);
                }
            }

            // Live Created+Temp with deleted original (apply still in flight).
            if (!m_createdTempEdgesQuery.IsEmptyIgnoreFilter)
            {
                using var created = m_createdTempEdgesQuery.ToEntityArray(Allocator.Temp);
                for (int i = 0; i < created.Length; i++)
                {
                    Entity neu = created[i];
                    if (!EntityManager.TryGetComponent(neu, out Temp temp)
                        || temp.m_Original == Entity.Null
                        || temp.m_Original == neu)
                    {
                        continue;
                    }

                    RecordPendingRemap(temp.m_Original, neu);
                    AddMapping(temp.m_Original, neu);
                }
            }

            // After Temp strip, successors remain only as Created — use recorded remaps.
            foreach (var pair in m_pendingRemaps)
            {
                Entity original = pair.Key;
                var successors = pair.Value;
                for (int i = 0; i < successors.Count; i++)
                {
                    AddMapping(original, successors[i]);
                }
            }

            return map;
        }

        /// <summary>
        /// Edges that still carry <see cref="ADRNameAggregated"/> for an aggregate but are missing
        /// from that aggregate's element buffer (failed remap after Temp strip) are re-inserted once,
        /// with mirrored flags — O(A + E) single pass over linked edges.
        /// </summary>
        private void HealAllOrphanMemberLinks(NativeArray<Entity> aggregates)
        {
            m_healedAggregates.Clear();
            if (m_adrLinkedEdgesQuery.IsEmptyIgnoreFilter)
            {
                return;
            }

            BuildHealMemberIndex(aggregates);

            m_adrLinkedLookup.Update(this);

            using var linked = m_adrLinkedEdgesQuery.ToEntityArray(Allocator.Temp);
            for (int i = 0; i < linked.Length; i++)
            {
                Entity edge = linked[i];
                if (!m_adrLinkedLookup.HasComponent(edge))
                {
                    continue;
                }

                ADRNameAggregated link = m_adrLinkedLookup[edge];
                Entity aggregate = link.m_Aggregate;
                if (aggregate == Entity.Null
                    || !m_membership.IsAdrNameAggregate(aggregate)
                    || !m_healMemberIndex.TryGetValue(aggregate, out HashSet<Entity> members)
                    || members.Contains(edge))
                {
                    continue;
                }

                DynamicBuffer<ADRNameAggregateElement> buffer = EntityManager.GetBuffer<ADRNameAggregateElement>(aggregate);
                var element = new ADRNameAggregateElement(edge)
                {
                    preventPropagation = link.preventPropagation,
                    numberOverrideActive = link.numberOverrideActive,
                    numberOverride = link.numberOverride
                };
                buffer.Add(element);
                ApplyLink(edge, aggregate, element);
                members.Add(edge);
                m_healedAggregates.Add(aggregate);
            }
        }

        private void BuildHealMemberIndex(NativeArray<Entity> aggregates)
        {
            foreach (HashSet<Entity> members in m_healMemberIndex.Values)
            {
                members.Clear();
            }

            m_healMemberIndex.Clear();

            for (int a = 0; a < aggregates.Length; a++)
            {
                Entity aggregate = aggregates[a];
                if (!m_membership.IsAdrNameAggregate(aggregate))
                {
                    continue;
                }

                if (!m_healMemberIndex.TryGetValue(aggregate, out HashSet<Entity> members))
                {
                    members = new HashSet<Entity>();
                    m_healMemberIndex[aggregate] = members;
                }

                DynamicBuffer<ADRNameAggregateElement> buffer = EntityManager.GetBuffer<ADRNameAggregateElement>(aggregate);
                for (int i = 0; i < buffer.Length; i++)
                {
                    Entity edge = buffer[i].m_Edge;
                    if (edge != Entity.Null)
                    {
                        members.Add(edge);
                    }
                }
            }
        }

        private bool RemapAndDropDeadMembers(
            Entity aggregate,
            Dictionary<Entity, List<Entity>> oldToNew,
            out bool changed)
        {
            changed = false;
            bool droppedDead = false;
            var buffer = EntityManager.GetBuffer<ADRNameAggregateElement>(aggregate);
            if (buffer.Length == 0)
            {
                m_membership.DestroyAggregate(aggregate);
                changed = true;
                return true;
            }

            var snapshot = new List<ADRNameAggregateElement>(buffer.Length);
            for (int i = 0; i < buffer.Length; i++)
            {
                snapshot.Add(buffer[i]);
            }

            var rebuilt = new List<ADRNameAggregateElement>(snapshot.Count);
            var seen = new HashSet<Entity>();

            for (int i = 0; i < snapshot.Count; i++)
            {
                var element = snapshot[i];
                Entity oldEdge = element.m_Edge;
                if (oldEdge == Entity.Null)
                {
                    droppedDead = true;
                    changed = true;
                    continue;
                }

                if (oldToNew.TryGetValue(oldEdge, out var successors) && successors.Count > 0)
                {
                    int mappedCount = 0;
                    for (int s = 0; s < successors.Count; s++)
                    {
                        Entity neu = successors[s];
                        if (neu == Entity.Null
                            || !EntityManager.Exists(neu)
                            || EntityManager.HasComponent<Deleted>(neu)
                            || !seen.Add(neu))
                        {
                            continue;
                        }

                        var mapped = element;
                        mapped.m_Edge = neu;
                        rebuilt.Add(mapped);
                        ApplyLink(neu, aggregate, mapped);
                        mappedCount++;
                        changed = true;
                    }

                    if (mappedCount > 0)
                    {
                        if (EntityManager.Exists(oldEdge)
                            && EntityManager.TryGetComponent(oldEdge, out ADRNameAggregated oldLink)
                            && oldLink.m_Aggregate == aggregate)
                        {
                            EntityManager.RemoveComponent<ADRNameAggregated>(oldEdge);
                        }
                        continue;
                    }
                }

                bool dead = !EntityManager.Exists(oldEdge) || EntityManager.HasComponent<Deleted>(oldEdge);
                if (dead)
                {
                    if (EntityManager.Exists(oldEdge)
                        && EntityManager.TryGetComponent(oldEdge, out ADRNameAggregated deadLink)
                        && deadLink.m_Aggregate == aggregate)
                    {
                        EntityManager.RemoveComponent<ADRNameAggregated>(oldEdge);
                    }
                    droppedDead = true;
                    changed = true;
                    continue;
                }

                if (!seen.Add(oldEdge))
                {
                    continue;
                }

                rebuilt.Add(element);
                ApplyLink(oldEdge, aggregate, element);
            }

            if (!changed && rebuilt.Count == snapshot.Count)
            {
                return false;
            }

            buffer = EntityManager.GetBuffer<ADRNameAggregateElement>(aggregate);
            buffer.Clear();
            for (int i = 0; i < rebuilt.Count; i++)
            {
                buffer.Add(rebuilt[i]);
            }

            if (buffer.Length == 0)
            {
                m_membership.DestroyAggregate(aggregate);
                return true;
            }

            return droppedDead;
        }

        /// <summary>
        /// Gap-fill only really new Created edges between propagating members — never re-add
        /// long-lived excluded segments.
        /// </summary>
        private bool GapFillNewEdgesOnly(Entity aggregate)
        {
            if (!m_membership.IsAdrNameAggregate(aggregate))
            {
                return false;
            }

            var buffer = EntityManager.GetBuffer<ADRNameAggregateElement>(aggregate, true);
            if (buffer.Length < 2)
            {
                return false;
            }

            var membership = new HashSet<Entity>();
            var flagsByEdge = new Dictionary<Entity, ADRNameAggregateElement>();
            var vanillaAggregates = new HashSet<Entity>();

            for (int i = 0; i < buffer.Length; i++)
            {
                Entity edge = buffer[i].m_Edge;
                if (edge == Entity.Null)
                {
                    continue;
                }
                membership.Add(edge);
                flagsByEdge[edge] = buffer[i];
                if (EntityManager.TryGetComponent(edge, out Aggregated aggregated)
                    && aggregated.m_Aggregate != Entity.Null)
                {
                    vanillaAggregates.Add(aggregated.m_Aggregate);
                }
            }

            bool added = false;
            foreach (Entity vanilla in vanillaAggregates)
            {
                if (!EntityManager.TryGetBuffer(vanilla, true, out DynamicBuffer<AggregateElement> vanillaElements)
                    || vanillaElements.Length < 3)
                {
                    continue;
                }

                var memberIndexes = new List<int>();
                for (int i = 0; i < vanillaElements.Length; i++)
                {
                    Entity edge = vanillaElements[i].m_Edge;
                    if (edge != Entity.Null && membership.Contains(edge))
                    {
                        memberIndexes.Add(i);
                    }
                }

                for (int m = 0; m < memberIndexes.Count - 1; m++)
                {
                    int ia = memberIndexes[m];
                    int ib = memberIndexes[m + 1];
                    if (ib <= ia + 1)
                    {
                        continue;
                    }

                    Entity edgeA = vanillaElements[ia].m_Edge;
                    Entity edgeB = vanillaElements[ib].m_Edge;
                    if (!flagsByEdge.TryGetValue(edgeA, out var flagsA)
                        || !flagsByEdge.TryGetValue(edgeB, out var flagsB)
                        || flagsA.preventPropagation
                        || flagsB.preventPropagation)
                    {
                        continue;
                    }

                    for (int g = ia + 1; g < ib; g++)
                    {
                        Entity gapEdge = vanillaElements[g].m_Edge;
                        if (gapEdge == Entity.Null
                            || !EntityManager.Exists(gapEdge)
                            || EntityManager.HasComponent<Deleted>(gapEdge)
                            || EntityManager.HasComponent<Temp>(gapEdge)
                            || membership.Contains(gapEdge)
                            || !IsReallyNewEdge(gapEdge)
                            || AdrRoadAddressNumbering.TryGetAdrAggregate(EntityManager, gapEdge, out _))
                        {
                            continue;
                        }

                        if (m_membership.AddMember(aggregate, gapEdge))
                        {
                            membership.Add(gapEdge);
                            added = true;
                        }
                    }
                }
            }

            return added;
        }

        private void ApplyLink(Entity edge, Entity aggregate, ADRNameAggregateElement element)
        {
            if (edge == Entity.Null || !EntityManager.Exists(edge))
            {
                return;
            }

            var link = new ADRNameAggregated
            {
                m_Aggregate = aggregate,
                preventPropagation = element.preventPropagation,
                numberOverrideActive = element.numberOverrideActive,
                numberOverride = element.numberOverride
            };

            if (EntityManager.HasComponent<ADRNameAggregated>(edge))
            {
                EntityManager.SetComponentData(edge, link);
            }
            else
            {
                EntityManager.AddComponentData(edge, link);
            }
        }

        /// <summary>
        /// Drop <see cref="Updated"/> so vanilla <see cref="Game.Objects.SearchSystem"/> will not
        /// call <see cref="Game.Net.SearchSystem.GetLayers"/> on stale owners mid-tool. Do not add
        /// <see cref="Deleted"/> here — <see cref="Game.EndFrameBarrier"/> may still play ECB
        /// commands against these entities later in the frame.
        /// </summary>
        private bool SuspendOwnedMarkersForMaintenance(
            Entity aggregate,
            Dictionary<Entity, List<Entity>> oldToNew,
            bool memberEdgesUpdatedInPlace)
        {
            if (!EntityManager.TryGetBuffer(aggregate, true, out DynamicBuffer<ADRNameAggregateMarker> markers)
                || markers.Length == 0)
            {
                return false;
            }

            var liveMemberEdges = new HashSet<Entity>();
            if (EntityManager.TryGetBuffer(aggregate, true, out DynamicBuffer<ADRNameAggregateElement> members))
            {
                for (int i = 0; i < members.Length; i++)
                {
                    Entity memberEdge = members[i].m_Edge;
                    if (memberEdge != Entity.Null)
                    {
                        liveMemberEdges.Add(memberEdge);
                    }
                }
            }

            bool changed = false;
            for (int i = 0; i < markers.Length; i++)
            {
                Entity marker = markers[i].m_Marker;
                if (marker == Entity.Null
                    || !EntityManager.Exists(marker)
                    || EntityManager.HasComponent<Deleted>(marker)
                    || !EntityManager.TryGetComponent(marker, out ADRNameAggregateOwnedMarker owned)
                    || owned.m_Aggregate != aggregate)
                {
                    continue;
                }

                Entity edge = owned.m_Edge;
                bool suspend = edge == Entity.Null
                    || !EntityManager.Exists(edge)
                    || EntityManager.HasComponent<Deleted>(edge)
                    || oldToNew.ContainsKey(edge)
                    || !liveMemberEdges.Contains(edge);

                EntityManager.TryGetComponent(marker, out Owner owner);
                if (memberEdgesUpdatedInPlace)
                {
                    if (EntityManager.HasComponent<Updated>(edge)
                        || (owner.m_Owner != Entity.Null && EntityManager.HasComponent<Updated>(owner.m_Owner)))
                    {
                        suspend = true;
                    }
                }

                if (!suspend && owner.m_Owner != Entity.Null)
                {
                    Entity ownerEdge = owner.m_Owner;
                    if (ownerEdge != edge
                        && (oldToNew.ContainsKey(ownerEdge)
                            || !EntityManager.Exists(ownerEdge)
                            || EntityManager.HasComponent<Deleted>(ownerEdge)))
                    {
                        suspend = true;
                    }
                }

                if (!suspend)
                {
                    continue;
                }

                if (EntityManager.HasComponent<Updated>(marker))
                {
                    EntityManager.RemoveComponent<Updated>(marker);
                    changed = true;
                }

                if (EntityManager.HasComponent<BatchesUpdated>(marker))
                {
                    EntityManager.RemoveComponent<BatchesUpdated>(marker);
                    changed = true;
                }
            }

            if (changed)
            {
                AdrAggregateMarkerReconcileSystem.MarkMarkersDirty(EntityManager, aggregate);
            }

            return changed;
        }

        private void MarkDirty(Entity entity)
        {
            AdrPslRegistration.DirtyAdrAggregateConsumers(EntityManager, entity);
            AdrAggregateMarkerReconcileSystem.MarkMarkersDirty(EntityManager, entity);
        }
    }
}
