using BelzontAdr.Psl;
using Colossal.Entities;
using Game;
using Game.Buildings;
using Game.Net;
using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Entities;

namespace BelzontAdr
{
    /// <summary>
    /// Builds <see cref="AdrEdgeNodeInformation"/> for edges (moved from VTO EdgeExtraDataUpdater).
    /// Refreshes WE overridable <see cref="AdrUpdateGroups.BuildingAddress"/> when ranges are written.
    /// </summary>
    public partial class AdrEdgeAddressRangeSystem : GameSystemBase
    {
        private EndFrameBarrier m_endFrameBarrier;
        private readonly Queue<Action<EntityCommandBuffer>> m_actionsToRun = new();
        private readonly HashSet<Entity> m_edgesToWork = new();
        private static AdrEdgeAddressRangeSystem Instance { get; set; }

        public static void EnqueueToRun(Action<EntityCommandBuffer> action)
        {
            Instance.m_actionsToRun.Enqueue(action);
        }

        public static void UpdateEdgeData(Entity edge)
        {
            Instance?.m_edgesToWork.Add(edge);
        }

        /// <summary>Queue removal of <see cref="AdrEdgeNodeInformation"/> so ranges rebuild on next formula pass.</summary>
        public static void InvalidateEdge(Entity edge)
        {
            if (Instance is null || edge == Entity.Null)
                return;
            var em = Instance.EntityManager;
            if (!em.Exists(edge) || !em.HasComponent<AdrEdgeNodeInformation>(edge))
                return;
            var edgeEntity = edge;
            EnqueueToRun(ecb => ecb.RemoveComponent<AdrEdgeNodeInformation>(edgeEntity));
        }

        /// <summary>Invalidate all edges listed on an ADR name-aggregate member buffer.</summary>
        public static void InvalidateAggregateEdges(Entity adrAggregate)
        {
            if (Instance is null || adrAggregate == Entity.Null)
                return;
            var em = Instance.EntityManager;
            if (!em.Exists(adrAggregate)
                || !em.TryGetBuffer(adrAggregate, true, out DynamicBuffer<ADRNameAggregateElement> elements))
                return;
            for (int i = 0; i < elements.Length; i++)
                InvalidateEdge(elements[i].m_Edge);
        }

        protected override void OnCreate()
        {
            base.OnCreate();
            Instance = this;
        }

        protected override void OnStartRunning()
        {
            base.OnStartRunning();
            m_endFrameBarrier = World.GetExistingSystemManaged<EndFrameBarrier>();
        }

        protected override void OnUpdate()
        {
            EntityCommandBuffer ecb = default;
            if (m_actionsToRun.Count > 0)
            {
                ecb = m_endFrameBarrier.CreateCommandBuffer();
                while (m_actionsToRun.TryDequeue(out var action))
                {
                    action(ecb);
                }
            }
            if (m_edgesToWork.Count > 0)
            {
                var itemsToWork = m_edgesToWork.ToArray();
                m_edgesToWork.Clear();
                foreach (var edge in itemsToWork)
                {
                    if (EntityManager.HasComponent<AdrEdgeNodeInformation>(edge))
                    {
                        continue;
                    }
                    if (!ecb.IsCreated) ecb = m_endFrameBarrier.CreateCommandBuffer();

                    var edgeNodesData = EntityManager.GetComponentData<Edge>(edge);

                    BuildingUtils.GetAddress(EntityManager, default, edge, 0.05f, out _, out var startNumber);
                    BuildingUtils.GetAddress(EntityManager, default, edge, 0.95f, out _, out var endNumber);

                    if (endNumber < startNumber)
                    {
                        (startNumber, endNumber) = (endNumber, startNumber);
                    }
                    var edgeNodeInfo = new AdrEdgeNodeInformation
                    {
                        minNumber = startNumber,
                        maxNumber = endNumber,
                        VersionIdentifier = Guid.NewGuid()
                    };
                    ecb.AddComponent(edge, edgeNodeInfo);
                    AdrPslRegistration.RefreshBuildingAddress();
                    if (EntityManager.TryGetComponent<Aggregated>(edge, out var agg))
                    {
                        if (EntityManager.TryGetBuffer<ConnectedEdge>(edgeNodesData.m_Start, true, out var startEdges) &&
                         startEdges.Length == 2)
                        {
                            var otherEdge = startEdges[0].m_Edge == edge ? startEdges[1].m_Edge : startEdges[0].m_Edge;
                            if (!EntityManager.HasComponent<AdrEdgeNodeInformation>(edge)
                                && EntityManager.TryGetComponent<Aggregated>(otherEdge, out var otherAgg)
                                && otherAgg.m_Aggregate == agg.m_Aggregate)
                            {
                                m_edgesToWork.Add(otherEdge);
                            }
                        }
                        if (EntityManager.TryGetBuffer<ConnectedEdge>(edgeNodesData.m_End, true, out var endEdges) &&
                         endEdges.Length == 2)
                        {
                            var otherEdge = endEdges[0].m_Edge == edge ? endEdges[1].m_Edge : endEdges[0].m_Edge;
                            if (!EntityManager.HasComponent<AdrEdgeNodeInformation>(edge)
                                && EntityManager.TryGetComponent<Aggregated>(otherEdge, out var otherAgg)
                                && otherAgg.m_Aggregate == agg.m_Aggregate)
                            {
                                m_edgesToWork.Add(otherEdge);
                            }
                        }
                    }
                }
            }
        }
    }
}
