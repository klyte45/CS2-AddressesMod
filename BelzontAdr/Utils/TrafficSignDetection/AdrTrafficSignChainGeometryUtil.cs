using BelzontAdr.Utils.AggregateMarker;
using Belzont.Utils;
using Colossal.Entities;
using Colossal.Mathematics;
using Game.Net;
using Game.Prefabs;
using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;

namespace BelzontAdr
{
    /// <summary>Chain-oriented directions and junction helpers for warning-sign detectors.</summary>
    public static class AdrTrafficSignChainGeometryUtil
    {
        public static bool TryGetChainEndNode(
            EntityManager entityManager,
            in AdrTrafficSignMemberSegment segment,
            out Entity node)
        {
            node = Entity.Null;
            if (!entityManager.TryGetComponent(segment.Edge, out Edge netEdge))
            {
                return false;
            }

            node = segment.IsReversedOnChain ? netEdge.m_Start : netEdge.m_End;
            return node != Entity.Null;
        }

        /// <summary>
        /// True when vehicles can travel from the chain-start node to the chain-end node on this member edge.
        /// </summary>
        public static bool TrafficFlowsWithIncreasingChain(
            EntityManager entityManager,
            in AdrTrafficSignMemberSegment segment)
        {
            if (!TryGetChainStartNode(entityManager, segment, out Entity from)
                || !TryGetChainEndNode(entityManager, segment, out Entity to))
            {
                return true;
            }

            return AdrAggregateMarkerChainUtil.EdgeAllowsTravel(entityManager, segment.Edge, from, to);
        }

        public static bool TryGetChainStartNode(
            EntityManager entityManager,
            in AdrTrafficSignMemberSegment segment,
            out Entity node)
        {
            node = Entity.Null;
            if (!entityManager.TryGetComponent(segment.Edge, out Edge netEdge))
            {
                return false;
            }

            node = segment.IsReversedOnChain ? netEdge.m_End : netEdge.m_Start;
            return node != Entity.Null;
        }

        /// <summary>
        /// Road grade % along oriented chain travel (Δ <see cref="Node.m_Position"/>.y / curve length).
        /// Uses net node world height — not edge <c>Elevation</c> (tunnel/pylon depth offset).
        /// </summary>
        public static bool TryReadChainOrientedGradePercent(
            EntityManager entityManager,
            in AdrTrafficSignMemberSegment segment,
            out float gradePercent)
        {
            gradePercent = 0f;
            float horizLength = segment.LengthMeters;
            if (horizLength < 0.001f)
            {
                return false;
            }

            if (!TryGetChainStartNode(entityManager, segment, out Entity startNode)
                || !TryGetChainEndNode(entityManager, segment, out Entity endNode)
                || !entityManager.TryGetComponent(startNode, out Node startNetNode)
                || !entityManager.TryGetComponent(endNode, out Node endNetNode))
            {
                return false;
            }

            float y0 = startNetNode.m_Position.y;
            float y1 = endNetNode.m_Position.y;
            gradePercent = 100f * (y1 - y0) / horizLength;
            return true;
        }

        /// <summary>
        /// Pylon/tunnel deck offset on <paramref name="segment"/> at the node where chain travel exits the member edge.
        /// </summary>
        public static bool TryGetEdgeDeckOffsetAtChainEnd(
            EntityManager entityManager,
            in AdrTrafficSignMemberSegment segment,
            out float deckOffsetMeters)
        {
            deckOffsetMeters = 0f;
            if (!entityManager.TryGetComponent(segment.Edge, out Elevation elevation))
            {
                return false;
            }

            deckOffsetMeters = segment.IsReversedOnChain
                ? elevation.m_Elevation[0]
                : elevation.m_Elevation[1];
            return true;
        }

        /// <summary>
        /// Pylon/tunnel deck offset on <paramref name="segment"/> at the node where chain travel enters the member edge.
        /// </summary>
        public static bool TryGetEdgeDeckOffsetAtChainStart(
            EntityManager entityManager,
            in AdrTrafficSignMemberSegment segment,
            out float deckOffsetMeters)
        {
            deckOffsetMeters = 0f;
            if (!entityManager.TryGetComponent(segment.Edge, out Elevation elevation))
            {
                return false;
            }

            deckOffsetMeters = segment.IsReversedOnChain
                ? elevation.m_Elevation[1]
                : elevation.m_Elevation[0];
            return true;
        }

        /// <summary>Half of <see cref="NetCompositionData.m_Width"/> for the edge composition (doc 07).</summary>
        public static bool TryGetCompositionHalfWidth(
            EntityManager entityManager,
            Entity edge,
            out float halfWidthMeters)
        {
            halfWidthMeters = 0f;
            if (!entityManager.TryGetComponent(edge, out Composition composition)
                || !entityManager.TryGetComponent(composition.m_Edge, out NetCompositionData compData))
            {
                return false;
            }

            halfWidthMeters = compData.m_Width * 0.5f;
            return halfWidthMeters > 0.001f;
        }

        public static bool EdgeCompositionHasElevatedDeck(EntityManager entityManager, Entity edge)
        {
            if (!entityManager.TryGetComponent(edge, out Composition composition)
                || !entityManager.TryGetComponent(composition.m_Edge, out NetCompositionData compData))
            {
                return false;
            }

            return (compData.m_Flags.m_General & CompositionFlags.General.Elevated) != 0;
        }

        public static bool EdgeCompositionIsTunnel(EntityManager entityManager, Entity edge)
        {
            if (!entityManager.TryGetComponent(edge, out Composition composition)
                || !entityManager.TryGetComponent(composition.m_Edge, out NetCompositionData compData))
            {
                return false;
            }

            return (compData.m_Flags.m_General & CompositionFlags.General.Tunnel) != 0;
        }

        /// <summary>
        /// Net composition at <paramref name="node"/> for <paramref name="edge"/> via
        /// <see cref="Composition.m_StartNode"/> / <see cref="Composition.m_EndNode"/>.
        /// </summary>
        public static bool TryGetNetCompositionAtEdgeNode(
            EntityManager entityManager,
            Entity edge,
            Entity node,
            out NetCompositionData netData)
        {
            netData = default;
            if (node == Entity.Null
                || !entityManager.TryGetComponent(edge, out Composition composition)
                || !entityManager.TryGetComponent(edge, out Edge netEdge))
            {
                return false;
            }

            Entity nodeComposition = Entity.Null;
            if (netEdge.m_Start == node)
            {
                nodeComposition = composition.m_StartNode;
            }
            else if (netEdge.m_End == node)
            {
                nodeComposition = composition.m_EndNode;
            }
            else
            {
                return false;
            }

            if (nodeComposition == Entity.Null
                || !entityManager.TryGetComponent(nodeComposition, out netData))
            {
                return false;
            }

            return true;
        }

        /// <summary>Case 0a / A-32b — <see cref="CompositionFlags.General.Crosswalk"/> on the node composition at the joint.</summary>
        public static bool EdgeHasMarkedCrosswalkAtNode(
            EntityManager entityManager,
            Entity edge,
            Entity node)
        {
            if (!TryGetNetCompositionAtEdgeNode(entityManager, edge, node, out NetCompositionData netData))
            {
                return false;
            }

            return (netData.m_Flags.m_General & CompositionFlags.General.Crosswalk) != 0;
        }

        /// <summary>
        /// Any aggregate member edge incident on <paramref name="node"/> has
        /// <see cref="CompositionFlags.General.Crosswalk"/> on its node composition.
        /// </summary>
        public static bool AnyAggregateMemberHasMarkedCrosswalkAtNode(
            EntityManager entityManager,
            Entity node,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments)
        {
            if (node == Entity.Null)
            {
                return false;
            }

            for (int i = 0; i < segments.Count; i++)
            {
                if (!MemberSegmentTouchesNode(entityManager, segments[i], node))
                {
                    continue;
                }

                if (EdgeHasMarkedCrosswalkAtNode(entityManager, segments[i].Edge, node))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Case 0b dead-end approach anchor: cap-reference junction (3+ legs / roundabout), or
        /// marked crosswalk at a 3+ same-kind junction (doc 26).
        /// Cap-reference matches walk advisory-span splits so A-45 is not stuck at walk 0 / chain end
        /// when intersections lack a painted crosswalk flag.
        /// </summary>
        public static bool QualifiesDeadEndCrossingNode(
            EntityManager entityManager,
            Entity node,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            AdrNetKind aggregateKind)
        {
            if (node == Entity.Null || aggregateKind == AdrNetKind.None)
            {
                return false;
            }

            if (AdrTrafficSignChainRunUtil.IsCapReferenceNode(entityManager, node))
            {
                return true;
            }

            return AnyAggregateMemberHasMarkedCrosswalkAtNode(entityManager, node, segments)
                && CountSameKindLegs(entityManager, node, aggregateKind)
                    >= AdrTrafficSignDetectorTunables.ComplexJunctionMinLegs;
        }

        public static bool MemberSegmentTouchesNode(
            EntityManager entityManager,
            in AdrTrafficSignMemberSegment segment,
            Entity node)
        {
            return (TryGetChainStartNode(entityManager, segment, out Entity start) && start == node)
                || (TryGetChainEndNode(entityManager, segment, out Entity end) && end == node);
        }

        public static bool TryGetChainMeterAtNodeOnMember(
            EntityManager entityManager,
            in AdrTrafficSignMemberSegment segment,
            Entity node,
            out float chainMeter)
        {
            chainMeter = 0f;
            if (TryGetChainEndNode(entityManager, segment, out Entity end) && end == node)
            {
                chainMeter = segment.ChainEndMeters;
                return true;
            }

            if (TryGetChainStartNode(entityManager, segment, out Entity start) && start == node)
            {
                chainMeter = segment.ChainStartMeters;
                return true;
            }

            return false;
        }

        /// <summary>
        /// <paramref name="travel"/> on <paramref name="segment"/> approaches <paramref name="node"/> along chain meters.
        /// </summary>
        public static bool ChainTravelApproachesNodeOnMember(
            EntityManager entityManager,
            in AdrTrafficSignMemberSegment segment,
            Entity node,
            AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection travel)
        {
            bool plusChainIsEdgeStartToEnd = !segment.IsReversedOnChain;
            bool travelAlongPlusChain = travel
                == AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain;
            if (!AdrAggregateMarkerChainUtil.PlacementEdgeSupportsChainTravel(
                    entityManager,
                    segment.Edge,
                    travelAlongPlusChain,
                    plusChainIsEdgeStartToEnd))
            {
                return false;
            }

            if (TryGetChainEndNode(entityManager, segment, out Entity end)
                && end == node)
            {
                return travel == AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain;
            }

            if (TryGetChainStartNode(entityManager, segment, out Entity start)
                && start == node)
            {
                return travel == AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AgainstChain;
            }

            return false;
        }

        /// <summary>
        /// Road lane counts on left/right of composition X for +chain travel on <paramref name="edge"/>
        /// (lanes whose direction matches chain flow; center X ≈ 0 counts toward both sides).
        /// </summary>
        public static bool TryCountTravelSideRoadLanes(
            EntityManager entityManager,
            Entity edge,
            bool isReversedOnChain,
            out int travelLeftLanes,
            out int travelRightLanes)
        {
            travelLeftLanes = 0;
            travelRightLanes = 0;
            if (!entityManager.TryGetComponent(edge, out Composition composition)
                || !entityManager.TryGetBuffer(composition.m_Edge, true, out DynamicBuffer<NetCompositionLane> lanes))
            {
                return false;
            }

            bool travelStartToEnd = !isReversedOnChain;
            int compLeft = 0;
            int compRight = 0;
            int compCenter = 0;
            for (int i = 0; i < lanes.Length; i++)
            {
                var lane = lanes[i];
                if ((lane.m_Flags & LaneFlags.Road) == 0)
                {
                    continue;
                }

                bool laneForward = (lane.m_Flags & LaneFlags.Invert) == 0;
                bool laneMatchesTravel = travelStartToEnd ? laneForward : !laneForward;
                if (!laneMatchesTravel)
                {
                    continue;
                }

                float x = lane.m_Position.x;
                if (x < -0.01f)
                {
                    compLeft++;
                }
                else if (x > 0.01f)
                {
                    compRight++;
                }
                else
                {
                    compCenter++;
                }
            }

            compLeft += compCenter;
            compRight += compCenter;

            if (isReversedOnChain)
            {
                travelLeftLanes = compRight;
                travelRightLanes = compLeft;
            }
            else
            {
                travelLeftLanes = compLeft;
                travelRightLanes = compRight;
            }

            return true;
        }

        /// <summary>Lane gain/loss at a 2-leg member segment joint (doc 19).</summary>
        public static bool HasLaneCountChangeBetweenSegments(
            EntityManager entityManager,
            in AdrTrafficSignMemberSegment prev,
            in AdrTrafficSignMemberSegment next)
        {
            if (!TryCountTravelSideRoadLanes(entityManager, prev.Edge, prev.IsReversedOnChain, out int prevLeft, out int prevRight)
                || !TryCountTravelSideRoadLanes(entityManager, next.Edge, next.IsReversedOnChain, out int nextLeft, out int nextRight))
            {
                return false;
            }

            int laneMin = AdrTrafficSignDetectorTunables.LaneDropMin;
            int leftDelta = math.abs(nextLeft - prevLeft);
            int rightDelta = math.abs(nextRight - prevRight);
            return leftDelta >= laneMin || rightDelta >= laneMin;
        }

        public static int FindMemberSegmentIndexAtChain(
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            float chainMeter)
        {
            for (int i = 0; i < segments.Count; i++)
            {
                if (chainMeter >= segments[i].ChainStartMeters - 0.01f
                    && chainMeter <= segments[i].ChainEndMeters + 0.01f)
                {
                    return i;
                }
            }

            return -1;
        }

        public static bool TryGetOrientedMemberJoint(
            EntityManager entityManager,
            in AdrTrafficSignMemberSegment upstream,
            in AdrTrafficSignMemberSegment downstream,
            out Entity node)
        {
            node = Entity.Null;
            if (TryGetChainEndNode(entityManager, upstream, out Entity upstreamEnd)
                && TryGetChainStartNode(entityManager, downstream, out Entity downstreamStart)
                && upstreamEnd == downstreamStart
                && upstreamEnd != Entity.Null)
            {
                node = upstreamEnd;
                return true;
            }

            return false;
        }

        public static bool TryGetJunctionBetweenSegments(
            EntityManager entityManager,
            in AdrTrafficSignMemberSegment upstream,
            in AdrTrafficSignMemberSegment downstream,
            out Entity node)
            => TryGetOrientedMemberJoint(entityManager, upstream, downstream, out node);

        /// <summary>Doc 26 Case 1 — exactly two road legs and they are the upstream/downstream member edges.</summary>
        public static bool IsDoc26Case1MemberJoint(
            EntityManager entityManager,
            Entity node,
            Entity upstreamEdge,
            Entity downstreamEdge)
        {
            if (node == Entity.Null || CountRoadLegs(entityManager, node) != 2)
            {
                return false;
            }

            if (!entityManager.TryGetBuffer(node, true, out DynamicBuffer<ConnectedEdge> connections))
            {
                return false;
            }

            bool sawUpstream = false;
            bool sawDownstream = false;
            int roadLegs = 0;
            for (int i = 0; i < connections.Length; i++)
            {
                Entity edge = connections[i].m_Edge;
                if (edge == Entity.Null || !AdrNetKindUtil.IsRoadEdge(entityManager, edge))
                {
                    continue;
                }

                roadLegs++;
                if (edge == upstreamEdge)
                {
                    sawUpstream = true;
                }
                else if (edge == downstreamEdge)
                {
                    sawDownstream = true;
                }
            }

            return roadLegs == 2 && sawUpstream && sawDownstream;
        }

        /// <summary>Unit XZ direction of +chain travel arriving at <paramref name="node"/> on <paramref name="upstreamAlongChain"/>.</summary>
        public static bool TryGetTravelDirectionIntoNode(
            EntityManager entityManager,
            Entity upstreamAlongChain,
            Entity node,
            out float2 dir)
        {
            dir = default;
            return TryGetApproachDirection(entityManager, upstreamAlongChain, node, out dir);
        }

        public static bool TryGetApproachDirection(
            EntityManager entityManager,
            Entity edge,
            Entity node,
            out float2 dir)
        {
            dir = default;
            if (!TryGetOutboundDirection(entityManager, edge, node, out float2 outbound))
            {
                return false;
            }

            dir = -outbound;
            return math.lengthsq(dir) > 0.0001f;
        }

        /// <summary>
        /// Unit vector into <paramref name="node"/> along traffic on <paramref name="travel"/> for a member approach edge (doc 26 §1).
        /// </summary>
        public static bool TryGetApproachUnitIntoNodeForTravel(
            EntityManager entityManager,
            Entity approachEdge,
            Entity node,
            in AdrTrafficSignMemberSegment memberSegment,
            AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection travel,
            out float2 uIn)
        {
            uIn = default;
            if (!entityManager.TryGetComponent(approachEdge, out Edge netEdge))
            {
                return false;
            }

            bool plusChainIsStartToEnd = !memberSegment.IsReversedOnChain;
            bool travelAlongPlus = travel == AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain;
            bool flowStartToEnd = travelAlongPlus == plusChainIsStartToEnd;
            Entity from = flowStartToEnd ? netEdge.m_Start : netEdge.m_End;
            Entity to = flowStartToEnd ? netEdge.m_End : netEdge.m_Start;
            if (to != node)
            {
                return false;
            }

            if (!AdrAggregateMarkerChainUtil.EdgeAllowsTravel(entityManager, approachEdge, from, to))
            {
                return false;
            }

            return TryGetDoc26ApproachIncomingDirection(entityManager, approachEdge, node, out uIn);
        }

        /// <summary>
        /// Doc 26 Case 2a — traffic into the node (b→a at start node, c→d at end node), inverse of <see cref="TryGetDoc26DepartingOutboundDirection"/>.
        /// </summary>
        public static bool TryGetDoc26ApproachIncomingDirection(
            EntityManager entityManager,
            Entity edge,
            Entity node,
            out float2 uIn)
        {
            uIn = default;
            if (!TryGetDoc26DepartingOutboundDirection(entityManager, edge, node, out float2 uOut))
            {
                return false;
            }

            uIn = math.normalizesafe(-uOut, uOut);
            return math.lengthsq(uIn) > 0.0001f;
        }

        /// <summary>
        /// Departing from <paramref name="node"/> along <paramref name="edge"/> (b−a at start, c−d at end).
        /// </summary>
        public static bool TryGetDoc26DepartingOutboundDirection(
            EntityManager entityManager,
            Entity edge,
            Entity node,
            out float2 uOut)
        {
            uOut = default;
            if (!entityManager.TryGetComponent(edge, out Edge netEdge)
                || !entityManager.TryGetComponent(edge, out Curve curve))
            {
                return false;
            }

            float3 a = curve.m_Bezier.a;
            float3 b = curve.m_Bezier.b;
            float3 c = curve.m_Bezier.c;
            float3 d = curve.m_Bezier.d;
            float2 chord;
            if (node == netEdge.m_Start)
            {
                chord = (b - a).xz;
            }
            else if (node == netEdge.m_End)
            {
                chord = (c - d).xz;
            }
            else
            {
                return false;
            }

            uOut = math.normalizesafe(chord, new float2(0f, 1f));
            return math.lengthsq(uOut) > 0.0001f;
        }

        public static bool TryGetNodePositionXZ(EntityManager entityManager, Entity node, out float2 nodeXZ)
        {
            nodeXZ = default;
            if (!entityManager.TryGetComponent(node, out Node netNode))
            {
                return false;
            }

            nodeXZ = netNode.m_Position.xz;
            return true;
        }

        /// <summary>
        /// Doc 26 Case 2 — departing azimuth at <paramref name="node"/>:
        /// <c>nodeXZ.GetAngleToPoint(controlXZ)</c> (start node → bezier <c>b</c>, end node → <c>c</c>).
        /// First argument to <see cref="FloatNExtensions.GetAngleToPoint"/> is always the node position.
        /// </summary>
        public static bool TryGetDoc26DepartingBezierAzimuthDegrees(
            EntityManager entityManager,
            Entity edge,
            Entity node,
            out float azimuthDeg)
        {
            azimuthDeg = 0f;
            if (!TryGetNodePositionXZ(entityManager, node, out float2 nodeXZ)
                || !entityManager.TryGetComponent(edge, out Edge netEdge)
                || !entityManager.TryGetComponent(edge, out Curve curve))
            {
                return false;
            }

            float2 controlXZ;
            if (node == netEdge.m_Start)
            {
                controlXZ = curve.m_Bezier.b.xz;
            }
            else if (node == netEdge.m_End)
            {
                controlXZ = curve.m_Bezier.c.xz;
            }
            else
            {
                return false;
            }

            azimuthDeg = nodeXZ.GetAngleToPoint(controlXZ);
            return true;
        }

        /// <summary>
        /// Two departing <see cref="TryGetDoc26DepartingBezierAzimuthDegrees"/> values differ by ~180° (straight-through pair).
        /// Case 2 straight logic in production uses <see cref="AdrTrafficSignDoc26Util.ResolveCase2PlateFromNodeAzimuths"/> instead of this helper.
        /// </summary>
        public static bool AreDepartingAzimuthsStraightThrough(float aDeg, float bDeg, float toleranceDeg)
        {
            float separation = CircularDistanceDegrees(aDeg, bDeg);
            return math.abs(separation - 180f) <= toleranceDeg;
        }

        public static float CircularDistanceDegrees(float aDeg, float bDeg)
        {
            float d = math.abs(aDeg - bDeg) % 360f;
            return math.min(d, 360f - d);
        }

        /// <summary>Unit XZ direction from <paramref name="node"/> outward along <paramref name="edge"/>.</summary>
        public static bool TryGetOutboundDirection(
            EntityManager entityManager,
            Entity edge,
            Entity node,
            out float2 dir)
        {
            dir = default;
            if (!entityManager.TryGetComponent(edge, out Edge netEdge)
                || !entityManager.TryGetComponent(edge, out Curve curve))
            {
                return false;
            }

            bool atStart = node == netEdge.m_Start;
            bool atEnd = node == netEdge.m_End;
            if (!atStart && !atEnd)
            {
                return false;
            }

            float t = atStart ? 0f : 1f;
            float2 tan = MathUtils.Tangent(curve.m_Bezier, t).xz;
            dir = math.normalizesafe(atStart ? tan : -tan, new float2(0f, 1f));
            return math.lengthsq(dir) > 0.0001f;
        }

        public static int CountRoadLegs(EntityManager entityManager, Entity node)
            => CountSameKindLegs(entityManager, node, AdrNetKind.Road);

        public static int CountSameKindLegs(EntityManager entityManager, Entity node, AdrNetKind kind)
        {
            if (node == Entity.Null
                || kind == AdrNetKind.None
                || !entityManager.TryGetBuffer(node, true, out DynamicBuffer<ConnectedEdge> connections))
            {
                return 0;
            }

            int count = 0;
            for (int i = 0; i < connections.Length; i++)
            {
                Entity edge = connections[i].m_Edge;
                if (edge == Entity.Null)
                {
                    continue;
                }

                if (kind == AdrNetKind.Road)
                {
                    if (AdrNetKindUtil.IsRoadEdge(entityManager, edge))
                    {
                        count++;
                    }
                }
                else if (AdrNetKindUtil.TryGetNetKind(entityManager, edge, out AdrNetKind edgeKind)
                         && edgeKind == kind)
                {
                    count++;
                }
            }

            return count;
        }

        public static bool IsMemberEdge(in AdrTrafficSignWalkContext walk, Entity edge)
        {
            if (edge == Entity.Null)
            {
                return false;
            }

            for (int i = 0; i < walk.Elements.Length; i++)
            {
                if (walk.Elements[i].m_Edge == edge)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Oriented aggregate span <c>[low, high]</c> → traffic condition entry / exit (doc 17 §6; same invert as curves).
        /// </summary>
        public static void BuildOrientedChainSpanConditionForTravel(
            float orientedChainLow,
            float orientedChainHigh,
            AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection travel,
            out float conditionStartChainMeter,
            out float conditionEndChainMeter)
        {
            if (orientedChainHigh < orientedChainLow)
            {
                (orientedChainLow, orientedChainHigh) = (orientedChainHigh, orientedChainLow);
            }

            if (travel == AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain)
            {
                conditionStartChainMeter = orientedChainLow;
                conditionEndChainMeter = orientedChainHigh;
            }
            else
            {
                conditionStartChainMeter = orientedChainHigh;
                conditionEndChainMeter = orientedChainLow;
            }
        }

        public static bool TryGetCurvePosAtGlobalChainOnWalk(
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            float globalChainMeter,
            out Entity edge,
            out float curvePos)
        {
            edge = Entity.Null;
            curvePos = 0f;
            if (!AdrTrafficSignChainRunUtil.TryGetMemberSegmentForChainMeter(segments, globalChainMeter, out int segIndex))
            {
                return false;
            }

            var segment = segments[segIndex];
            edge = segment.Edge;
            float along = globalChainMeter - segment.ChainStartMeters;
            float t = segment.LengthMeters > 0.001f ? along / segment.LengthMeters : 0f;
            if (segment.IsReversedOnChain)
            {
                t = 1f - t;
            }

            curvePos = math.clamp(t, 0f, 1f);
            return edge != Entity.Null;
        }

        /// <summary>
        /// Doc 26 §“For all usages” — emit only travels the member edge supports (mirrors curve <c>ForEachSignableTravelDirection</c>).
        /// </summary>
        public static void ForEachSignableChainTravel(
            EntityManager entityManager,
            in AdrTrafficSignMemberSegment segment,
            System.Action<AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection> emit)
        {
            var section = AdrAggregateMarkerPoseUtil.AnalyzeCrossSection(entityManager, segment.Edge);
            bool plusChainIsEdgeStartToEnd = !segment.IsReversedOnChain;
            if (!section.IsOneWay)
            {
                if (AdrAggregateMarkerChainUtil.PlacementEdgeSupportsChainTravel(
                        entityManager,
                        segment.Edge,
                        travelAlongPlusChain: true,
                        plusChainIsEdgeStartToEnd))
                {
                    emit(AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain);
                }

                if (AdrAggregateMarkerChainUtil.PlacementEdgeSupportsChainTravel(
                        entityManager,
                        segment.Edge,
                        travelAlongPlusChain: false,
                        plusChainIsEdgeStartToEnd))
                {
                    emit(AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AgainstChain);
                }

                return;
            }

            if (TrafficFlowsWithIncreasingChain(entityManager, segment))
            {
                if (AdrAggregateMarkerChainUtil.PlacementEdgeSupportsChainTravel(
                        entityManager,
                        segment.Edge,
                        travelAlongPlusChain: true,
                        plusChainIsEdgeStartToEnd))
                {
                    emit(AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain);
                }
            }
            else if (AdrAggregateMarkerChainUtil.PlacementEdgeSupportsChainTravel(
                         entityManager,
                         segment.Edge,
                         travelAlongPlusChain: false,
                         plusChainIsEdgeStartToEnd))
            {
                emit(AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AgainstChain);
            }
        }
    }
}