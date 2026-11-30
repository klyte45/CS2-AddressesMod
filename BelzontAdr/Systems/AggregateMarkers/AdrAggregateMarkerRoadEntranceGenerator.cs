using BelzontAdr.Utils.AggregateMarker;
using Colossal.Entities;
using Game.Net;
using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;

namespace BelzontAdr
{
    public sealed class AdrAggregateMarkerRoadEntranceGenerator : IAdrAggregateMarkerGenerator
    {
        public const int EntranceOffsetMeters = 300;

        private readonly AdrMainSystem m_adrMain;
        private readonly AdrHighwayRoutesSystem m_highwayRoutes;

        private readonly HashSet<Entity> m_memberEdges = new();
        private readonly HashSet<Entity> m_attachmentNodes = new();
        private readonly HashSet<Entity> m_junctionNodes = new();
        private readonly List<AttachmentCandidate> m_candidates = new(16);
        private readonly List<AttachmentCandidate> m_chainJunctions = new(32);

        private struct AttachmentCandidate
        {
            public Entity Node;
            public float JunctionChainMeters;
            public AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection Direction;
        }

        public AdrAggregateMarkerRoadEntranceGenerator(AdrMainSystem adrMain, AdrHighwayRoutesSystem highwayRoutes)
        {
            m_adrMain = adrMain;
            m_highwayRoutes = highwayRoutes;
        }

        public AdrAggregateMarkerKind Kind => AdrAggregateMarkerKind.RoadEntrance;

        public void CollectDesiredSlots(
            EntityManager entityManager,
            Entity aggregate,
            List<AdrAggregateMarkerDesiredSlot> output)
        {
            if (!entityManager.TryGetComponent(aggregate, out ADRNameAggregateMarkerRules rules)
                || !rules.roadEntranceEnabled
                || !entityManager.TryGetComponent(aggregate, out ADRNameAggregateHighwayData highway)
                || !highway.HasHighwayRoute
                || !entityManager.TryGetBuffer(aggregate, true, out DynamicBuffer<ADRNameAggregateElement> elements)
                || elements.Length == 0)
            {
                return;
            }

            if (!AdrAggregateMarkerChainUtil.TryGetChainLengthMeters(
                    entityManager, m_adrMain, m_highwayRoutes, aggregate, elements, out float chainLength))
            {
                return;
            }

            m_memberEdges.Clear();
            for (int i = 0; i < elements.Length; i++)
            {
                Entity edge = elements[i].m_Edge;
                if (edge != Entity.Null)
                {
                    m_memberEdges.Add(edge);
                }
            }

            m_attachmentNodes.Clear();
            m_junctionNodes.Clear();
            m_candidates.Clear();
            m_chainJunctions.Clear();
            Colossal.Hash128 ownRoute = highway.highwayDataId;
            for (int i = 0; i < elements.Length; i++)
            {
                Entity memberEdge = elements[i].m_Edge;
                if (memberEdge == Entity.Null
                    || !entityManager.TryGetComponent(memberEdge, out Edge netEdge))
                {
                    continue;
                }

                TryAddAttachmentNode(entityManager, aggregate, elements, chainLength, ownRoute, netEdge.m_Start);
                TryAddAttachmentNode(entityManager, aggregate, elements, chainLength, ownRoute, netEdge.m_End);
            }

            for (int c = 0; c < m_candidates.Count; c++)
            {
                var candidate = m_candidates[c];
                float junctionJ = candidate.JunctionChainMeters;
                float placementA = ComputePlacementChainMeters(
                    rules,
                    junctionJ,
                    chainLength,
                    candidate.Direction);
                if (placementA < 0f)
                {
                    continue;
                }

                if (ShouldSuppress(
                        entityManager,
                        aggregate,
                        ownRoute,
                        elements,
                        m_junctionNodes,
                        m_chainJunctions,
                        m_candidates,
                        c,
                        placementA,
                        candidate.Direction))
                {
                    continue;
                }

                if (!AdrAggregateMarkerChainUtil.TryMapChainDistanceToEdge(
                        entityManager,
                        m_adrMain,
                        m_highwayRoutes,
                        aggregate,
                        elements,
                        placementA,
                        out Entity edge,
                        out float curvePos,
                        out bool isReveresed))
                {
                    continue;
                }

                if (edge == Entity.Null || !entityManager.Exists(edge))
                {
                    continue;
                }

                bool travelAlongPlusChain = candidate.Direction
                    == AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain;
                if (!AdrAggregateMarkerChainUtil.PlacementEdgeSupportsChainTravel(
                        entityManager,
                        edge,
                        travelAlongPlusChain,
                        plusChainIsEdgeStartToEnd: !isReveresed))
                {
                    continue;
                }

                int segmentIndex = IndexOfEdge(elements, edge);
                var hwCtx = AdrRoadAddressNumbering.HighwayNumberingContext.FromAdrAggregate(
                    entityManager, m_adrMain, m_highwayRoutes, aggregate);
                AdrRoadAddressNumbering.TryResolveInverseAggregate(
                    entityManager, elements, hwCtx.OrientationRef, out bool isInverseAggregate);
                bool segmentReversed = segmentIndex >= 0
                    && AdrRoadAddressNumbering.CheckSegmentReversion(
                        entityManager, elements, isInverseAggregate, segmentIndex, elements[segmentIndex]) ^ isReveresed;

                var crossSection = AdrAggregateMarkerPoseUtil.AnalyzeCrossSection(entityManager, edge);
                var lateral = AdrAggregateMarkerPoseUtil.GetDriveSideShoulderForChainTravel(
                    crossSection,
                    travelAlongPlusChain,
                    plusChainIsEdgeStartToEnd: !isReveresed);
                AdrAggregateMarkerPoseUtil.ComputeWorldPose(
                    entityManager,
                    edge,
                    curvePos,
                    lateral,
                    segmentReversed,
                    crossSection,
                    out float3 worldPos,
                    out quaternion rotation);

                int placementMeters = (int)math.round(placementA);
                output.Add(new AdrAggregateMarkerDesiredSlot
                {
                    slot = new AdrAggregateMarkerSlot(
                        AdrAggregateMarkerKind.RoadEntrance,
                        placementMeters,
                        lateral,
                        candidate.Node),
                    edge = edge,
                    curvePos = curvePos,
                    worldPosition = worldPos,
                    rotation = rotation
                });
            }
        }

        private void TryAddAttachmentNode(
            EntityManager entityManager,
            Entity aggregate,
            DynamicBuffer<ADRNameAggregateElement> elements,
            float chainLengthMeters,
            Colossal.Hash128 ownRouteId,
            Entity node)
        {
            if (node == Entity.Null
                || !entityManager.Exists(node)
                || m_junctionNodes.Contains(node))
            {
                return;
            }

            if (!entityManager.TryGetBuffer(node, true, out DynamicBuffer<ConnectedEdge> connections))
            {
                return;
            }

            if (!IsMemberNonMemberJunction(entityManager, connections))
            {
                return;
            }

            if (!AdrAggregateMarkerChainUtil.TryGetChainDistanceAtNode(
                    entityManager,
                    m_adrMain,
                    m_highwayRoutes,
                    aggregate,
                    elements,
                    node,
                    out float junctionJ))
            {
                return;
            }

            m_junctionNodes.Add(node);
            m_chainJunctions.Add(new AttachmentCandidate
            {
                Node = node,
                JunctionChainMeters = junctionJ,
                Direction = AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain,
            });

            if (!AdrAggregateMarkerChainUtil.TryResolveChainNodeTopology(
                    entityManager,
                    m_adrMain,
                    m_highwayRoutes,
                    aggregate,
                    elements,
                    node,
                    chainLengthMeters,
                    out var topology))
            {
                return;
            }

            TryAddCandidateIfIncoming(
                entityManager,
                aggregate,
                elements,
                ownRouteId,
                node,
                connections,
                topology,
                junctionJ,
                AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain);
            TryAddCandidateIfIncoming(
                entityManager,
                aggregate,
                elements,
                ownRouteId,
                node,
                connections,
                topology,
                junctionJ,
                AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AgainstChain);
        }

        private void TryAddCandidateIfIncoming(
            EntityManager entityManager,
            Entity aggregate,
            DynamicBuffer<ADRNameAggregateElement> elements,
            Colossal.Hash128 ownRouteId,
            Entity node,
            DynamicBuffer<ConnectedEdge> connections,
            in AdrAggregateMarkerChainUtil.ChainNodeTopology topology,
            float junctionJ,
            AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection direction)
        {
            if (!HasIncomingNonMemberForDirection(
                    entityManager,
                    aggregate,
                    elements,
                    ownRouteId,
                    node,
                    connections,
                    topology,
                    direction))
            {
                return;
            }

            m_attachmentNodes.Add(node);
            m_candidates.Add(new AttachmentCandidate
            {
                Node = node,
                JunctionChainMeters = junctionJ,
                Direction = direction,
            });
        }

        private bool IsMemberNonMemberJunction(EntityManager entityManager, DynamicBuffer<ConnectedEdge> connections)
        {
            bool hasMember = false;
            bool hasNonMember = false;
            for (int i = 0; i < connections.Length; i++)
            {
                Entity edge = connections[i].m_Edge;
                if (edge == Entity.Null || !entityManager.Exists(edge))
                {
                    continue;
                }

                if (m_memberEdges.Contains(edge))
                {
                    hasMember = true;
                }
                else
                {
                    hasNonMember = true;
                }
            }

            return hasMember && hasNonMember;
        }

        /// <summary>
        /// Locked rule: reassurance signs only for <em>incoming</em> attachments (on-ramps / joins), not
        /// outgoing-only exits (off-ramps / chain terminus). Same registry route beyond this aggregate is
        /// always treated as an entrance (other ADR span or membership gap), never a plain exit.
        /// Two-way carriageways use separate along- / against-chain accounting and sublane turn checks.
        /// </summary>
        private bool HasIncomingNonMemberForDirection(
            EntityManager entityManager,
            Entity aggregate,
            DynamicBuffer<ADRNameAggregateElement> elements,
            Colossal.Hash128 ownRouteId,
            Entity node,
            DynamicBuffer<ConnectedEdge> connections,
            in AdrAggregateMarkerChainUtil.ChainNodeTopology topology,
            AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection direction)
        {
            if (direction == AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain)
            {
                return HasIncomingAlongChain(
                    entityManager,
                    aggregate,
                    elements,
                    ownRouteId,
                    node,
                    connections,
                    in topology);
            }

            return HasIncomingAgainstChain(
                entityManager,
                aggregate,
                elements,
                ownRouteId,
                node,
                connections,
                in topology);
        }

        /// <summary>
        /// +chain entrances: composition incoming travel (locked EN-02 rule); turn lanes refine two-way on two-way only.
        /// </summary>
        private bool HasIncomingAlongChain(
            EntityManager entityManager,
            Entity aggregate,
            DynamicBuffer<ADRNameAggregateElement> elements,
            Colossal.Hash128 ownRouteId,
            Entity node,
            DynamicBuffer<ConnectedEdge> connections,
            in AdrAggregateMarkerChainUtil.ChainNodeTopology topology)
        {
            if (topology.IsChainTerminal)
            {
                return false;
            }

            for (int i = 0; i < connections.Length; i++)
            {
                Entity edge = connections[i].m_Edge;
                if (edge == Entity.Null
                    || !entityManager.Exists(edge)
                    || m_memberEdges.Contains(edge))
                {
                    continue;
                }

                if (IsSameHighwayRouteBeyondAggregate(
                        in topology,
                        entityManager,
                        edge,
                        ownRouteId,
                        AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain))
                {
                    return true;
                }

                if (!entityManager.TryGetComponent(edge, out Edge netEdge))
                {
                    continue;
                }

                Entity otherNode = netEdge.m_Start == node ? netEdge.m_End : netEdge.m_Start;
                if (!AdrAggregateMarkerChainUtil.EdgeAllowsTravel(entityManager, edge, otherNode, node))
                {
                    continue;
                }

                var incomingSection = AdrAggregateMarkerPoseUtil.AnalyzeCrossSection(entityManager, edge);
                if (incomingSection.IsOneWay)
                {
                    return true;
                }

                if (TryIncomingTurnOntoAnyAlongDeparture(
                        entityManager,
                        aggregate,
                        elements,
                        in topology,
                        node,
                        connections,
                        edge,
                        otherNode))
                {
                    return true;
                }

                if (HasAnyAlongMemberDeparture(
                        entityManager,
                        aggregate,
                        elements,
                        in topology,
                        node,
                        connections))
                {
                    return true;
                }
            }

            return false;
        }

        private bool HasAnyAlongMemberDeparture(
            EntityManager entityManager,
            Entity aggregate,
            DynamicBuffer<ADRNameAggregateElement> elements,
            in AdrAggregateMarkerChainUtil.ChainNodeTopology topology,
            Entity node,
            DynamicBuffer<ConnectedEdge> connections)
        {
            if (topology.IsChainTerminal)
            {
                return false;
            }

            for (int m = 0; m < connections.Length; m++)
            {
                Entity memberEdge = connections[m].m_Edge;
                if (memberEdge == Entity.Null
                    || !entityManager.Exists(memberEdge)
                    || !m_memberEdges.Contains(memberEdge))
                {
                    continue;
                }

                if (TryGetMemberDepartureOnEdge(
                        entityManager,
                        aggregate,
                        elements,
                        in topology,
                        node,
                        memberEdge,
                        AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain,
                        out _))
                {
                    return true;
                }

                if (topology.DownstreamMemberEdge == memberEdge
                    && entityManager.TryGetComponent(memberEdge, out Edge netEdge)
                    && (netEdge.m_Start == node || netEdge.m_End == node))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// −chain / opposite carriageway: require a member departure edge and lane-level turn validation.
        /// </summary>
        private bool HasIncomingAgainstChain(
            EntityManager entityManager,
            Entity aggregate,
            DynamicBuffer<ADRNameAggregateElement> elements,
            Colossal.Hash128 ownRouteId,
            Entity node,
            DynamicBuffer<ConnectedEdge> connections,
            in AdrAggregateMarkerChainUtil.ChainNodeTopology topology)
        {
            if (topology.IsChainOrigin)
            {
                return false;
            }

            for (int i = 0; i < connections.Length; i++)
            {
                Entity edge = connections[i].m_Edge;
                if (edge == Entity.Null
                    || !entityManager.Exists(edge)
                    || m_memberEdges.Contains(edge))
                {
                    continue;
                }

                if (IsSameHighwayRouteBeyondAggregate(
                        in topology,
                        entityManager,
                        edge,
                        ownRouteId,
                        AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AgainstChain))
                {
                    return true;
                }

                if (!entityManager.TryGetComponent(edge, out Edge netEdge))
                {
                    continue;
                }

                Entity otherNode = netEdge.m_Start == node ? netEdge.m_End : netEdge.m_Start;
                if (!AdrAggregateMarkerChainUtil.EdgeAllowsTravel(entityManager, edge, otherNode, node))
                {
                    continue;
                }

                var incomingSection = AdrAggregateMarkerPoseUtil.AnalyzeCrossSection(entityManager, edge);
                if (incomingSection.IsOneWay
                    && HasAnyAgainstMemberDeparture(
                        entityManager,
                        aggregate,
                        elements,
                        in topology,
                        node,
                        connections))
                {
                    return true;
                }

                for (int m = 0; m < connections.Length; m++)
                {
                    Entity memberEdge = connections[m].m_Edge;
                    if (memberEdge == Entity.Null
                        || !entityManager.Exists(memberEdge)
                        || !m_memberEdges.Contains(memberEdge))
                    {
                        continue;
                    }

                    if (!TryGetMemberDepartureOnEdge(
                            entityManager,
                            aggregate,
                            elements,
                            in topology,
                            node,
                            memberEdge,
                            AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AgainstChain,
                            out bool memberStartToEnd))
                    {
                        continue;
                    }

                    if (AdrAggregateMarkerJunctionTurnUtil.HasIncomingTurnOntoMember(
                            entityManager,
                            node,
                            edge,
                            otherNode,
                            memberEdge,
                            memberStartToEnd))
                    {
                        return true;
                    }
                }

                if (HasAnyAgainstMemberDeparture(
                        entityManager,
                        aggregate,
                        elements,
                        in topology,
                        node,
                        connections))
                {
                    return true;
                }
            }

            return false;
        }

        private bool HasAnyAgainstMemberDeparture(
            EntityManager entityManager,
            Entity aggregate,
            DynamicBuffer<ADRNameAggregateElement> elements,
            in AdrAggregateMarkerChainUtil.ChainNodeTopology topology,
            Entity node,
            DynamicBuffer<ConnectedEdge> connections)
        {
            if (topology.IsChainOrigin)
            {
                return false;
            }

            for (int m = 0; m < connections.Length; m++)
            {
                Entity memberEdge = connections[m].m_Edge;
                if (memberEdge == Entity.Null
                    || !entityManager.Exists(memberEdge)
                    || !m_memberEdges.Contains(memberEdge)
                    || AdrAggregateMarkerPoseUtil.AnalyzeCrossSection(entityManager, memberEdge).IsOneWay)
                {
                    continue;
                }

                if (TryGetMemberDepartureOnEdge(
                        entityManager,
                        aggregate,
                        elements,
                        in topology,
                        node,
                        memberEdge,
                        AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AgainstChain,
                        out _))
                {
                    return true;
                }

                if (topology.UpstreamMemberEdge == memberEdge
                    && entityManager.TryGetComponent(memberEdge, out Edge netEdge)
                    && (netEdge.m_Start == node || netEdge.m_End == node))
                {
                    return true;
                }
            }

            return false;
        }

        private bool TryIncomingTurnOntoAnyAlongDeparture(
            EntityManager entityManager,
            Entity aggregate,
            DynamicBuffer<ADRNameAggregateElement> elements,
            in AdrAggregateMarkerChainUtil.ChainNodeTopology topology,
            Entity node,
            DynamicBuffer<ConnectedEdge> connections,
            Entity incomingEdge,
            Entity otherNodeOnIncoming)
        {
            for (int m = 0; m < connections.Length; m++)
            {
                Entity memberEdge = connections[m].m_Edge;
                if (memberEdge == Entity.Null
                    || !entityManager.Exists(memberEdge)
                    || !m_memberEdges.Contains(memberEdge))
                {
                    continue;
                }

                if (!TryGetMemberDepartureOnEdge(
                        entityManager,
                        aggregate,
                        elements,
                        in topology,
                        node,
                        memberEdge,
                        AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain,
                        out bool memberStartToEnd))
                {
                    continue;
                }

                if (AdrAggregateMarkerJunctionTurnUtil.HasIncomingTurnOntoMember(
                        entityManager,
                        node,
                        incomingEdge,
                        otherNodeOnIncoming,
                        memberEdge,
                        memberStartToEnd))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Whether <paramref name="memberEdge"/> at <paramref name="node"/> supports departure in the given chain direction.
        /// </summary>
        private bool TryGetMemberDepartureOnEdge(
            EntityManager entityManager,
            Entity aggregate,
            DynamicBuffer<ADRNameAggregateElement> elements,
            in AdrAggregateMarkerChainUtil.ChainNodeTopology topology,
            Entity node,
            Entity memberEdge,
            AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection direction,
            out bool memberStartToEnd)
        {
            memberStartToEnd = true;

            if (direction == AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain
                && topology.IsChainTerminal)
            {
                return false;
            }

            if (direction == AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AgainstChain
                && topology.IsChainOrigin)
            {
                return false;
            }

            if (!entityManager.TryGetComponent(memberEdge, out Edge netEdge))
            {
                return false;
            }

            int segmentIndex = IndexOfEdge(elements, memberEdge);
            if (segmentIndex < 0)
            {
                return false;
            }

            var hwCtx = AdrRoadAddressNumbering.HighwayNumberingContext.FromAdrAggregate(
                entityManager, m_adrMain, m_highwayRoutes, aggregate);
            if (!AdrRoadAddressNumbering.TryResolveInverseAggregate(
                    entityManager, elements, hwCtx.OrientationRef, out bool isInverseAggregate))
            {
                return false;
            }

            var element = elements[segmentIndex];
            bool segmentReversed = AdrRoadAddressNumbering.CheckSegmentReversion(
                entityManager,
                elements,
                isInverseAggregate,
                segmentIndex,
                element);
            Entity chainStart = segmentReversed ? netEdge.m_End : netEdge.m_Start;
            Entity chainEnd = segmentReversed ? netEdge.m_Start : netEdge.m_End;

            bool nodeOnEdge = netEdge.m_Start == node || netEdge.m_End == node;
            if (direction == AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain)
            {
                if (node == chainStart)
                {
                    memberStartToEnd = true;
                    return true;
                }

                if (nodeOnEdge
                    && memberEdge == topology.DownstreamMemberEdge
                    && topology.DownstreamMemberEdge != Entity.Null)
                {
                    memberStartToEnd = true;
                    return true;
                }

                return false;
            }

            if (node == chainEnd)
            {
                memberStartToEnd = false;
                return !AdrAggregateMarkerPoseUtil.AnalyzeCrossSection(entityManager, memberEdge).IsOneWay;
            }

            if (nodeOnEdge
                && memberEdge == topology.UpstreamMemberEdge
                && topology.UpstreamMemberEdge != Entity.Null
                && !AdrAggregateMarkerPoseUtil.AnalyzeCrossSection(entityManager, memberEdge).IsOneWay)
            {
                memberStartToEnd = false;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Non-member edge belongs to the same highway registry route but lies outside this aggregate’s membership.
        /// At +chain origin or interior gap → entrance; at +chain terminus it is continuation past the named span (exit).
        /// </summary>
        private static bool IsSameHighwayRouteBeyondAggregate(
            in AdrAggregateMarkerChainUtil.ChainNodeTopology topology,
            EntityManager entityManager,
            Entity nonMemberEdge,
            Colossal.Hash128 ownRouteId,
            AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection direction)
        {
            if (!TryResolveHighwayRouteId(entityManager, nonMemberEdge, out Colossal.Hash128 routeId)
                || routeId != ownRouteId)
            {
                return false;
            }

            return direction == AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain
                ? !topology.IsChainTerminal
                : !topology.IsChainOrigin;
        }

        private static float ComputePlacementChainMeters(
            in ADRNameAggregateMarkerRules rules,
            float junctionJ,
            float chainLength,
            AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection direction)
        {
            bool alongChain = direction == AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain;
            float anchorBase = junctionJ;
            if (rules.mileageEnabled)
            {
                int interval = math.max(1, rules.mileageIntervalMeters);
                int jFloor = (int)math.floor(junctionJ);
                if (alongChain)
                {
                    int nearestM = int.MaxValue;
                    for (int m = 0; m <= (int)math.floor(chainLength + 0.001f); m += interval)
                    {
                        if (m >= jFloor && m <= jFloor + EntranceOffsetMeters)
                        {
                            nearestM = math.min(nearestM, m);
                        }
                    }

                    if (nearestM != int.MaxValue)
                    {
                        anchorBase = nearestM;
                    }
                }
                else
                {
                    int nearestM = int.MinValue;
                    for (int m = 0; m <= (int)math.floor(chainLength + 0.001f); m += interval)
                    {
                        if (m <= jFloor && m >= jFloor - EntranceOffsetMeters)
                        {
                            nearestM = math.max(nearestM, m);
                        }
                    }

                    if (nearestM != int.MinValue)
                    {
                        anchorBase = nearestM;
                    }
                }
            }

            float placementA = alongChain
                ? anchorBase + EntranceOffsetMeters
                : anchorBase - EntranceOffsetMeters;
            if (placementA < -0.001f || placementA > chainLength + 0.001f)
            {
                return -1f;
            }

            return placementA;
        }

        private bool ShouldSuppress(
            EntityManager entityManager,
            Entity aggregate,
            Colossal.Hash128 ownRoute,
            DynamicBuffer<ADRNameAggregateElement> elements,
            HashSet<Entity> junctionNodes,
            List<AttachmentCandidate> chainJunctions,
            List<AttachmentCandidate> attachments,
            int selfIndex,
            float placementA,
            AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection direction)
        {
            var self = attachments[selfIndex];
            float junctionJ = self.JunctionChainMeters;
            bool alongChain = direction == AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain;
            float windowStart = alongChain
                ? junctionJ
                : math.min(placementA, junctionJ - EntranceOffsetMeters) - EntranceOffsetMeters;
            float windowEnd = alongChain
                ? math.max(placementA, junctionJ + EntranceOffsetMeters) + EntranceOffsetMeters
                : junctionJ;

            for (int i = 0; i < chainJunctions.Count; i++)
            {
                if (chainJunctions[i].Node == self.Node)
                {
                    continue;
                }

                float jOther = chainJunctions[i].JunctionChainMeters;
                if (alongChain)
                {
                    if (jOther > junctionJ + 0.001f && jOther < placementA - 0.001f)
                    {
                        return true;
                    }

                    if (jOther > placementA + 0.001f && jOther <= placementA + EntranceOffsetMeters)
                    {
                        return true;
                    }
                }
                else
                {
                    if (jOther < junctionJ - 0.001f && jOther > placementA + 0.001f)
                    {
                        return true;
                    }

                    if (jOther < placementA - 0.001f && jOther >= placementA - EntranceOffsetMeters)
                    {
                        return true;
                    }
                }
            }

            return HasForeignRouteReachInWindow(
                entityManager,
                aggregate,
                ownRoute,
                elements,
                junctionNodes,
                windowStart,
                windowEnd);
        }

        private bool HasForeignRouteReachInWindow(
            EntityManager entityManager,
            Entity aggregate,
            Colossal.Hash128 ownRoute,
            DynamicBuffer<ADRNameAggregateElement> elements,
            HashSet<Entity> attachmentNodes,
            float windowStart,
            float windowEnd)
        {
            var hwCtx = AdrRoadAddressNumbering.HighwayNumberingContext.FromAdrAggregate(
                entityManager, m_adrMain, m_highwayRoutes, aggregate);
            if (!AdrRoadAddressNumbering.TryResolveInverseAggregate(
                    entityManager, elements, hwCtx.OrientationRef, out bool isInverseAggregate))
            {
                return false;
            }

            float currentDistance = 0f;
            for (int i = isInverseAggregate ? elements.Length - 1 : 0;
                 isInverseAggregate ? i >= 0 : i < elements.Length;
                 i += isInverseAggregate ? -1 : 1)
            {
                var element = elements[i];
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
                        entityManager, elements, isInverseAggregate, i, element);
                    Entity chainStartNode = segmentReversed ? netEdge.m_End : netEdge.m_Start;
                    Entity chainEndNode = segmentReversed ? netEdge.m_Start : netEdge.m_End;

                    if (NodeInWindow(segmentStart, windowStart, windowEnd)
                        && !attachmentNodes.Contains(chainStartNode)
                        && NodeHasForeignRouteReach(entityManager, aggregate, ownRoute, chainStartNode))
                    {
                        return true;
                    }

                    if (NodeInWindow(segmentEnd, windowStart, windowEnd)
                        && !attachmentNodes.Contains(chainEndNode)
                        && NodeHasForeignRouteReach(entityManager, aggregate, ownRoute, chainEndNode))
                    {
                        return true;
                    }
                }

                currentDistance = segmentEnd;
            }

            return false;
        }

        private static bool NodeInWindow(float chainAtNode, float windowStart, float windowEnd)
            => chainAtNode >= windowStart - 0.001f && chainAtNode <= windowEnd + 0.001f;

        private bool NodeHasForeignRouteReach(
            EntityManager entityManager,
            Entity ownAggregate,
            Colossal.Hash128 ownRoute,
            Entity node)
        {
            if (node == Entity.Null
                || !entityManager.TryGetBuffer(node, true, out DynamicBuffer<ConnectedEdge> connections))
            {
                return false;
            }

            for (int i = 0; i < connections.Length; i++)
            {
                Entity edge = connections[i].m_Edge;
                if (edge == Entity.Null || !entityManager.Exists(edge))
                {
                    continue;
                }

                if (!m_memberEdges.Contains(edge))
                {
                    if (!TryResolveHighwayRouteId(entityManager, edge, out Colossal.Hash128 routeId)
                        || routeId != ownRoute)
                    {
                        return true;
                    }

                    continue;
                }

                if (AdrRoadAddressNumbering.TryGetAdrAggregate(entityManager, edge, out Entity otherAgg)
                    && otherAgg != ownAggregate
                    && entityManager.TryGetComponent(otherAgg, out ADRNameAggregateHighwayData otherHw)
                    && otherHw.HasHighwayRoute
                    && otherHw.highwayDataId != ownRoute)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool TryResolveHighwayRouteId(EntityManager entityManager, Entity edge, out Colossal.Hash128 routeId)
        {
            routeId = default;
            if (!AdrRoadAddressNumbering.TryGetAdrAggregate(entityManager, edge, out Entity aggregate))
            {
                return false;
            }

            if (!entityManager.TryGetComponent(aggregate, out ADRNameAggregateHighwayData highway)
                || !highway.HasHighwayRoute)
            {
                return false;
            }

            routeId = highway.highwayDataId;
            return true;
        }

        private static int IndexOfEdge(DynamicBuffer<ADRNameAggregateElement> buffer, Entity edge)
        {
            for (int i = 0; i < buffer.Length; i++)
            {
                if (buffer[i].m_Edge == edge)
                {
                    return i;
                }
            }

            return -1;
        }
    }
}