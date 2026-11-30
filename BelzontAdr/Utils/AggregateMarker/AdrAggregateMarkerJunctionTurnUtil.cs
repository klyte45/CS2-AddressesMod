using Colossal.Entities;
using Game.Net;
using Game.Pathfind;
using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;

namespace BelzontAdr.Utils.AggregateMarker
{
    /// <summary>
    /// Junction turn-lane checks for road-entrance incoming validation (two-way carriageways).
    /// </summary>
    public static class AdrAggregateMarkerJunctionTurnUtil
    {
        public enum ChainTravelDirection : byte
        {
            AlongChain = 0,
            AgainstChain = 1,
        }

        private static readonly List<PathNode> s_arrivalNodes = new(16);
        private static readonly List<PathNode> s_departureNodes = new(16);
        private static readonly List<Entity> s_arrivalLaneEntities = new(16);

        public static bool HasIncomingTurnOntoMember(
            EntityManager entityManager,
            Entity junctionNode,
            Entity incomingEdge,
            Entity otherNodeOnIncoming,
            Entity memberEdge,
            bool memberStartToEnd)
        {
            if (junctionNode == Entity.Null
                || incomingEdge == Entity.Null
                || memberEdge == Entity.Null
                || !entityManager.Exists(junctionNode)
                || !entityManager.Exists(incomingEdge)
                || !entityManager.Exists(memberEdge))
            {
                return false;
            }

            var incomingSection = AdrAggregateMarkerPoseUtil.AnalyzeCrossSection(entityManager, incomingEdge);
            var memberSection = AdrAggregateMarkerPoseUtil.AnalyzeCrossSection(entityManager, memberEdge);
            if (incomingSection.IsOneWay && memberSection.IsOneWay)
            {
                Entity oneWayExitNode = GetOppositeNode(entityManager, memberEdge, junctionNode);
                return AdrAggregateMarkerChainUtil.EdgeAllowsTravel(
                           entityManager,
                           incomingEdge,
                           otherNodeOnIncoming,
                           junctionNode)
                       && oneWayExitNode != Entity.Null
                       && AdrAggregateMarkerChainUtil.EdgeAllowsTravel(
                           entityManager,
                           memberEdge,
                           junctionNode,
                           oneWayExitNode);
            }

            if (HasSubLaneTurnConnection(
                    entityManager,
                    junctionNode,
                    incomingEdge,
                    memberEdge,
                    memberStartToEnd))
            {
                return true;
            }

            // On-ramps are usually one-way; fall back to composition travel when sublanes are inconclusive.
            if (!incomingSection.IsOneWay)
            {
                return false;
            }

            Entity memberExitNode = GetMemberExitNode(entityManager, memberEdge, junctionNode, memberStartToEnd);
            return memberExitNode != Entity.Null
                   && AdrAggregateMarkerChainUtil.EdgeAllowsTravel(
                       entityManager,
                       memberEdge,
                       junctionNode,
                       memberExitNode);
        }

        private static Entity GetMemberExitNode(
            EntityManager entityManager,
            Entity memberEdge,
            Entity junctionNode,
            bool memberStartToEnd)
        {
            if (!entityManager.TryGetComponent(memberEdge, out Game.Net.Edge netEdge))
            {
                return Entity.Null;
            }

            if (memberStartToEnd)
            {
                return netEdge.m_Start == junctionNode ? netEdge.m_End : netEdge.m_Start;
            }

            return netEdge.m_End == junctionNode ? netEdge.m_Start : netEdge.m_End;
        }

        private static Entity GetOppositeNode(EntityManager entityManager, Entity edge, Entity node)
        {
            if (!entityManager.TryGetComponent(edge, out Game.Net.Edge netEdge))
            {
                return Entity.Null;
            }

            return netEdge.m_Start == node ? netEdge.m_End : netEdge.m_Start;
        }

        public static bool HasSubLaneTurnConnection(
            EntityManager entityManager,
            Entity junctionNode,
            Entity incomingEdge,
            Entity memberEdge,
            bool memberStartToEnd)
        {
            if (!entityManager.TryGetComponent(incomingEdge, out Game.Net.Edge incomingNetEdge)
                || !entityManager.TryGetComponent(memberEdge, out Game.Net.Edge memberNetEdge))
            {
                return false;
            }

            float incomingArriveDelta = incomingNetEdge.m_End == junctionNode ? 1f : 0f;
            float memberNodeDelta = memberNetEdge.m_Start == junctionNode ? 0f : 1f;

            s_arrivalNodes.Clear();
            s_departureNodes.Clear();
            s_arrivalLaneEntities.Clear();
            CollectIncomingArrivalPathNodes(
                entityManager,
                incomingEdge,
                incomingArriveDelta,
                s_arrivalNodes,
                s_arrivalLaneEntities);
            CollectMemberDeparturePathNodes(
                entityManager,
                memberEdge,
                memberNodeDelta,
                memberStartToEnd,
                s_departureNodes);

            if (s_arrivalNodes.Count == 0 || s_departureNodes.Count == 0)
            {
                return false;
            }

            if (TryFindConnectingIntersectionLane(entityManager, junctionNode, incomingEdge, memberEdge, s_arrivalNodes, s_departureNodes))
            {
                return true;
            }

            return TryFindOverlapConnection(entityManager, s_arrivalLaneEntities, s_departureNodes);
        }

        /// <summary>
        /// Path nodes where incoming traffic meets the junction (start or end of edge per arrive delta).
        /// </summary>
        private static void CollectIncomingArrivalPathNodes(
            EntityManager entityManager,
            Entity edge,
            float arriveDelta,
            List<PathNode> output,
            List<Entity> laneEntities)
        {
            if (!entityManager.TryGetBuffer(edge, true, out DynamicBuffer<SubLane> subLanes))
            {
                return;
            }

            bool arriveAtEnd = arriveDelta > 0.5f;
            for (int i = 0; i < subLanes.Length; i++)
            {
                var subLane = subLanes[i];
                if (!IsValidDrivingSubLane(entityManager, subLane))
                {
                    continue;
                }

                Entity laneEntity = subLane.m_SubLane;
                if (!entityManager.TryGetComponent(laneEntity, out EdgeLane edgeLane)
                    || !entityManager.TryGetComponent(laneEntity, out Lane laneData))
                {
                    continue;
                }

                if (arriveAtEnd)
                {
                    if (EdgeDeltaMatches(edgeLane.m_EdgeDelta.y, 1f))
                    {
                        output.Add(laneData.m_EndNode.StripCurvePos());
                        laneEntities.Add(laneEntity);
                    }
                }
                else if (EdgeDeltaMatches(edgeLane.m_EdgeDelta.x, 0f))
                {
                    output.Add(laneData.m_StartNode.StripCurvePos());
                    laneEntities.Add(laneEntity);
                }
            }
        }

        private static bool EdgeDeltaMatches(float value, float target)
            => math.abs(value - target) < 0.001f;

        private static void CollectMemberDeparturePathNodes(
            EntityManager entityManager,
            Entity memberEdge,
            float memberNodeDelta,
            bool memberStartToEnd,
            List<PathNode> output)
        {
            if (!entityManager.TryGetBuffer(memberEdge, true, out DynamicBuffer<SubLane> subLanes))
            {
                return;
            }

            for (int i = 0; i < subLanes.Length; i++)
            {
                var subLane = subLanes[i];
                if (!IsValidDrivingSubLane(entityManager, subLane))
                {
                    continue;
                }

                Entity laneEntity = subLane.m_SubLane;
                if (!entityManager.TryGetComponent(laneEntity, out EdgeLane edgeLane)
                    || !entityManager.TryGetComponent(laneEntity, out Lane laneData))
                {
                    continue;
                }

                if (memberStartToEnd)
                {
                    if (EdgeDeltaMatches(edgeLane.m_EdgeDelta.x, memberNodeDelta))
                    {
                        output.Add(laneData.m_StartNode.StripCurvePos());
                    }
                }
                else if (EdgeDeltaMatches(edgeLane.m_EdgeDelta.y, memberNodeDelta))
                {
                    output.Add(laneData.m_EndNode.StripCurvePos());
                }
            }
        }

        private static bool TryFindConnectingIntersectionLane(
            EntityManager entityManager,
            Entity junctionNode,
            Entity incomingEdge,
            Entity memberEdge,
            List<PathNode> arrivalNodes,
            List<PathNode> departureNodes)
        {
            if (entityManager.TryGetBuffer(junctionNode, true, out DynamicBuffer<SubLane> nodeSubLanes)
                && ScanSubLaneBufferForTurn(entityManager, nodeSubLanes, arrivalNodes, departureNodes))
            {
                return true;
            }

            if (entityManager.TryGetBuffer(incomingEdge, true, out DynamicBuffer<SubLane> incomingSubLanes)
                && ScanSubLaneBufferForTurn(entityManager, incomingSubLanes, arrivalNodes, departureNodes))
            {
                return true;
            }

            if (entityManager.TryGetBuffer(memberEdge, true, out DynamicBuffer<SubLane> memberSubLanes)
                && ScanSubLaneBufferForTurn(entityManager, memberSubLanes, arrivalNodes, departureNodes))
            {
                return true;
            }

            return false;
        }

        private static bool ScanSubLaneBufferForTurn(
            EntityManager entityManager,
            DynamicBuffer<SubLane> subLanes,
            List<PathNode> arrivalNodes,
            List<PathNode> departureNodes)
        {
            for (int i = 0; i < subLanes.Length; i++)
            {
                var subLane = subLanes[i];
                if (!IsValidDrivingSubLane(entityManager, subLane))
                {
                    continue;
                }

                Entity laneEntity = subLane.m_SubLane;
                if (entityManager.HasComponent<EdgeLane>(laneEntity)
                    || !entityManager.TryGetComponent(laneEntity, out Lane laneData))
                {
                    continue;
                }

                PathNode start = laneData.m_StartNode.StripCurvePos();
                PathNode end = laneData.m_EndNode.StripCurvePos();
                if (NodeInList(arrivalNodes, start) && NodeInList(departureNodes, end))
                {
                    return true;
                }

                if (NodeInList(arrivalNodes, end) && NodeInList(departureNodes, start))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool TryFindOverlapConnection(
            EntityManager entityManager,
            List<Entity> arrivalLaneEntities,
            List<PathNode> departureNodes)
        {
            for (int a = 0; a < arrivalLaneEntities.Count; a++)
            {
                Entity arrivalLane = arrivalLaneEntities[a];
                if (arrivalLane == Entity.Null
                    || !entityManager.TryGetBuffer(arrivalLane, true, out DynamicBuffer<LaneOverlap> overlaps))
                {
                    continue;
                }

                for (int o = 0; o < overlaps.Length; o++)
                {
                    Entity otherLane = overlaps[o].m_Other;
                    if (otherLane == Entity.Null || !entityManager.TryGetComponent(otherLane, out Lane otherLaneData))
                    {
                        continue;
                    }

                    PathNode otherStart = otherLaneData.m_StartNode.StripCurvePos();
                    PathNode otherEnd = otherLaneData.m_EndNode.StripCurvePos();
                    if (NodeInList(departureNodes, otherStart) || NodeInList(departureNodes, otherEnd))
                    {
                        if (IsValidDrivingSubLaneEntity(entityManager, otherLane))
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private static bool IsValidDrivingSubLane(EntityManager entityManager, in SubLane subLane)
        {
            if (subLane.m_PathMethods == 0)
            {
                return false;
            }

            Entity laneEntity = subLane.m_SubLane;
            if (entityManager.HasComponent<SlaveLane>(laneEntity))
            {
                return false;
            }

            return IsValidDrivingSubLaneEntity(entityManager, laneEntity);
        }

        private static bool IsValidDrivingSubLaneEntity(EntityManager entityManager, Entity laneEntity)
        {
            if (!entityManager.Exists(laneEntity))
            {
                return false;
            }

            if (entityManager.TryGetComponent(laneEntity, out CarLane carLane))
            {
                return (carLane.m_Flags & CarLaneFlags.Unsafe) == 0;
            }

            return true;
        }

        private static bool NodeInList(List<PathNode> nodes, PathNode candidate)
        {
            for (int i = 0; i < nodes.Count; i++)
            {
                if (nodes[i].EqualsIgnoreCurvePos(candidate))
                {
                    return true;
                }
            }

            return false;
        }
    }
}