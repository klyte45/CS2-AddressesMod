using BelzontAdr;
using Colossal.Entities;
using Game.Net;
using Game.Prefabs;
using Unity.Entities;
using Unity.Mathematics;

namespace BelzontAdr.Utils.AggregateMarker
{
    /// <summary>
    /// Chain-distance helpers for aggregate-owned mileage markers (walk mirrors <see cref="AdrRoadAddressNumbering.TryGetDistanceAlongAdr"/>).
    /// </summary>
    public static class AdrAggregateMarkerChainUtil
    {
        public static bool TryGetChainLengthMeters(
            EntityManager entityManager,
            AdrMainSystem adrMainSystem,
            AdrHighwayRoutesSystem highwayRoutesSystem,
            Entity aggregate,
            DynamicBuffer<ADRNameAggregateElement> buffer,
            out float chainLengthMeters)
        {
            chainLengthMeters = 0f;
            if (buffer.Length == 0)
            {
                return false;
            }

            var hwCtx = AdrRoadAddressNumbering.HighwayNumberingContext.FromAdrAggregate(
                entityManager, adrMainSystem, highwayRoutesSystem, aggregate);
            if (!AdrRoadAddressNumbering.TryResolveInverseAggregate(
                    entityManager, buffer, hwCtx.OrientationRef, out bool isInverseAggregate))
            {
                return false;
            }

            for (int i = isInverseAggregate ? buffer.Length - 1 : 0;
                 isInverseAggregate ? i >= 0 : i < buffer.Length;
                 i += isInverseAggregate ? -1 : 1)
            {
                Entity edge = buffer[i].m_Edge;
                if (edge != Entity.Null
                    && entityManager.TryGetComponent(edge, out Curve curve))
                {
                    chainLengthMeters += curve.m_Length;
                }
            }

            return chainLengthMeters > 0f;
        }

        /// <summary>
        /// Maps chain distance (meters from oriented chain start) to member edge + curve t.
        /// </summary>
        public static bool TryMapChainDistanceToEdge(
            EntityManager entityManager,
            AdrMainSystem adrMainSystem,
            AdrHighwayRoutesSystem highwayRoutesSystem,
            Entity aggregate,
            DynamicBuffer<ADRNameAggregateElement> buffer,
            float targetChainMeters,
            out Entity edge,
            out float curvePos,
            out bool isReversedSegment)
        {
            edge = Entity.Null;
            curvePos = 0f;
            isReversedSegment = false;
            if (buffer.Length == 0 || targetChainMeters < 0f)
            {
                return false;
            }

            var hwCtx = AdrRoadAddressNumbering.HighwayNumberingContext.FromAdrAggregate(
                entityManager, adrMainSystem, highwayRoutesSystem, aggregate);
            if (!AdrRoadAddressNumbering.TryResolveInverseAggregate(
                    entityManager, buffer, hwCtx.OrientationRef, out bool isInverseAggregate))
            {
                return false;
            }

            float currentDistance = 0f;
            for (int i = isInverseAggregate ? buffer.Length - 1 : 0;
                 isInverseAggregate ? i >= 0 : i < buffer.Length;
                 i += isInverseAggregate ? -1 : 1)
            {
                var element = buffer[i];
                float segmentStart = currentDistance;
                float segmentLength = 0f;
                bool hasCurve = entityManager.TryGetComponent(element.m_Edge, out Curve curve);
                if (hasCurve)
                {
                    segmentLength = curve.m_Length;
                }

                float segmentEnd = segmentStart + segmentLength;
                if (targetChainMeters <= segmentEnd + 0.001f || i == (isInverseAggregate ? 0 : buffer.Length - 1))
                {
                    if (!hasCurve || segmentLength < 0.001f)
                    {
                        if (element.m_Edge == Entity.Null)
                        {
                            return false;
                        }

                        edge = element.m_Edge;
                        curvePos = 0f;
                        return true;
                    }

                    float localMeters = math.clamp(targetChainMeters - segmentStart, 0f, segmentLength);
                    float s = segmentLength > 0.001f ? localMeters / segmentLength : 0f;
                    isReversedSegment = AdrRoadAddressNumbering.CheckSegmentReversion(
                        entityManager, buffer, isInverseAggregate, i, element);
                    curvePos = isReversedSegment ? 1f - s : s;
                    edge = element.m_Edge;
                    return edge != Entity.Null;
                }

                currentDistance = segmentEnd;
            }

            return false;
        }

        /// <summary>
        /// Chain meters at a network node on the oriented aggregate walk (segment start/end).
        /// </summary>
        public static bool TryGetChainDistanceAtNode(
            EntityManager entityManager,
            AdrMainSystem adrMainSystem,
            AdrHighwayRoutesSystem highwayRoutesSystem,
            Entity aggregate,
            DynamicBuffer<ADRNameAggregateElement> buffer,
            Entity node,
            out float chainMeters)
        {
            chainMeters = 0f;
            if (node == Entity.Null || buffer.Length == 0)
            {
                return false;
            }

            var hwCtx = AdrRoadAddressNumbering.HighwayNumberingContext.FromAdrAggregate(
                entityManager, adrMainSystem, highwayRoutesSystem, aggregate);
            if (!AdrRoadAddressNumbering.TryResolveInverseAggregate(
                    entityManager, buffer, hwCtx.OrientationRef, out bool isInverseAggregate))
            {
                return false;
            }

            float currentDistance = 0f;
            for (int i = isInverseAggregate ? buffer.Length - 1 : 0;
                 isInverseAggregate ? i >= 0 : i < buffer.Length;
                 i += isInverseAggregate ? -1 : 1)
            {
                var element = buffer[i];
                Entity edge = element.m_Edge;
                float segmentStart = currentDistance;
                float segmentLength = 0f;
                if (edge != Entity.Null
                    && entityManager.TryGetComponent(edge, out Curve curve))
                {
                    segmentLength = curve.m_Length;
                }

                float segmentEnd = segmentStart + segmentLength;
                if (edge != Entity.Null
                    && entityManager.TryGetComponent(edge, out Edge netEdge))
                {
                    bool segmentReversed = AdrRoadAddressNumbering.CheckSegmentReversion(
                        entityManager, buffer, isInverseAggregate, i, element);
                    Entity chainStartNode = segmentReversed ? netEdge.m_End : netEdge.m_Start;
                    Entity chainEndNode = segmentReversed ? netEdge.m_Start : netEdge.m_End;
                    if (node == chainStartNode)
                    {
                        chainMeters = segmentStart;
                        return true;
                    }

                    if (node == chainEndNode)
                    {
                        chainMeters = segmentEnd;
                        return true;
                    }
                }

                currentDistance = segmentEnd;
            }

            return false;
        }

        /// <summary>
        /// Oriented +chain neighbors at a node on the aggregate walk (for road-entrance incoming/outgoing rules).
        /// </summary>
        public readonly struct ChainNodeTopology
        {
            public readonly float JunctionChainMeters;
            public readonly Entity UpstreamMemberEdge;
            public readonly Entity DownstreamMemberEdge;
            public readonly bool IsChainOrigin;
            public readonly bool IsChainTerminal;

            public ChainNodeTopology(
                float junctionChainMeters,
                Entity upstreamMemberEdge,
                Entity downstreamMemberEdge,
                bool isChainOrigin,
                bool isChainTerminal)
            {
                JunctionChainMeters = junctionChainMeters;
                UpstreamMemberEdge = upstreamMemberEdge;
                DownstreamMemberEdge = downstreamMemberEdge;
                IsChainOrigin = isChainOrigin;
                IsChainTerminal = isChainTerminal;
            }
        }

        public static bool TryResolveChainNodeTopology(
            EntityManager entityManager,
            AdrMainSystem adrMainSystem,
            AdrHighwayRoutesSystem highwayRoutesSystem,
            Entity aggregate,
            DynamicBuffer<ADRNameAggregateElement> buffer,
            Entity node,
            float chainLengthMeters,
            out ChainNodeTopology topology)
        {
            topology = default;
            if (node == Entity.Null || buffer.Length == 0)
            {
                return false;
            }

            var hwCtx = AdrRoadAddressNumbering.HighwayNumberingContext.FromAdrAggregate(
                entityManager, adrMainSystem, highwayRoutesSystem, aggregate);
            if (!AdrRoadAddressNumbering.TryResolveInverseAggregate(
                    entityManager, buffer, hwCtx.OrientationRef, out bool isInverseAggregate))
            {
                return false;
            }

            float junctionJ = -1f;
            Entity upstream = Entity.Null;
            Entity downstream = Entity.Null;
            float currentDistance = 0f;
            for (int i = isInverseAggregate ? buffer.Length - 1 : 0;
                 isInverseAggregate ? i >= 0 : i < buffer.Length;
                 i += isInverseAggregate ? -1 : 1)
            {
                var element = buffer[i];
                Entity edge = element.m_Edge;
                float segmentStart = currentDistance;
                float segmentLength = 0f;
                if (edge != Entity.Null
                    && entityManager.TryGetComponent(edge, out Curve curve))
                {
                    segmentLength = curve.m_Length;
                }

                float segmentEnd = segmentStart + segmentLength;
                if (edge != Entity.Null
                    && entityManager.TryGetComponent(edge, out Edge netEdge))
                {
                    bool segmentReversed = AdrRoadAddressNumbering.CheckSegmentReversion(
                        entityManager, buffer, isInverseAggregate, i, element);
                    Entity chainStartNode = segmentReversed ? netEdge.m_End : netEdge.m_Start;
                    Entity chainEndNode = segmentReversed ? netEdge.m_Start : netEdge.m_End;
                    if (node == chainStartNode)
                    {
                        junctionJ = segmentStart;
                        downstream = edge;
                    }

                    if (node == chainEndNode)
                    {
                        junctionJ = segmentEnd;
                        upstream = edge;
                    }
                }

                currentDistance = segmentEnd;
            }

            if (junctionJ < 0f)
            {
                return false;
            }

            bool isOrigin = junctionJ <= 0.001f;
            bool isTerminal = chainLengthMeters > 0.001f
                && junctionJ >= chainLengthMeters - 0.001f;
            topology = new ChainNodeTopology(junctionJ, upstream, downstream, isOrigin, isTerminal);
            return true;
        }

        /// <summary>
        /// Whether vehicles can travel along <paramref name="edge"/> from <paramref name="fromNode"/> to
        /// <paramref name="toNode"/> (one-way aware; two-way allows both directions when road lanes exist).
        /// </summary>
        public static bool EdgeAllowsTravel(
            EntityManager entityManager,
            Entity edge,
            Entity fromNode,
            Entity toNode)
        {
            if (edge == Entity.Null
                || fromNode == Entity.Null
                || toNode == Entity.Null
                || !entityManager.TryGetComponent(edge, out Edge netEdge))
            {
                return false;
            }

            bool fromStart = fromNode == netEdge.m_Start;
            bool fromEnd = fromNode == netEdge.m_End;
            if (!fromStart && !fromEnd)
            {
                return false;
            }

            bool toStart = toNode == netEdge.m_Start;
            bool toEnd = toNode == netEdge.m_End;
            if ((!toStart && !toEnd) || fromNode == toNode)
            {
                return false;
            }

            bool startToEnd = fromStart && toEnd;
            bool endToStart = fromEnd && toStart;
            if (!startToEnd && !endToStart)
            {
                return false;
            }

            var section = AdrAggregateMarkerPoseUtil.AnalyzeCrossSection(entityManager, edge);
            if (!section.IsOneWay)
            {
                return true;
            }

            return EdgeAllowsOneWayDirection(entityManager, edge, startToEnd);
        }

        private static bool EdgeAllowsOneWayDirection(EntityManager entityManager, Entity edge, bool startToEnd)
        {
            if (!entityManager.TryGetComponent(edge, out Composition composition)
                || !entityManager.TryGetBuffer(composition.m_Edge, true, out DynamicBuffer<NetCompositionLane> lanes))
            {
                return false;
            }

            int forwardRoad = 0;
            int backwardRoad = 0;
            for (int i = 0; i < lanes.Length; i++)
            {
                var lane = lanes[i];
                if ((lane.m_Flags & LaneFlags.Road) == 0)
                {
                    continue;
                }

                if ((lane.m_Flags & LaneFlags.Invert) != 0)
                {
                    backwardRoad++;
                }
                else
                {
                    forwardRoad++;
                }
            }

            if (forwardRoad == 0 && backwardRoad == 0)
            {
                return false;
            }

            return startToEnd ? forwardRoad > 0 : backwardRoad > 0;
        }

        /// <summary>
        /// Whether the placement segment has road lanes for chain-oriented travel (sign faces oncoming traffic).
        /// Mirrors <see cref="AdrAggregateMarkerPoseUtil.GetDriveSideShoulderForChainTravel"/> travel axis.
        /// </summary>
        public static bool PlacementEdgeSupportsChainTravel(
            EntityManager entityManager,
            Entity edge,
            bool travelAlongPlusChain,
            bool plusChainIsEdgeStartToEnd)
        {
            if (!entityManager.TryGetComponent(edge, out Edge netEdge))
            {
                return false;
            }

            bool travelIsStartToEnd = travelAlongPlusChain
                ? plusChainIsEdgeStartToEnd
                : !plusChainIsEdgeStartToEnd;
            Entity from = travelIsStartToEnd ? netEdge.m_Start : netEdge.m_End;
            Entity to = travelIsStartToEnd ? netEdge.m_End : netEdge.m_Start;
            return EdgeAllowsTravel(entityManager, edge, from, to);
        }
    }
}