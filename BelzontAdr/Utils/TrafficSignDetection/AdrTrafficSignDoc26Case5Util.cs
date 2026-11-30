using BelzontAdr.Utils.AggregateMarker;
using Colossal.Entities;
using Game.Net;
using Game.Pathfind;
using Game.Prefabs;
using System.Collections.Generic;
using Unity.Entities;
using NetSubLane = Game.Net.SubLane;
using ObjectSubObject = Game.Objects.SubObject;
using ObjectTrafficLight = Game.Objects.TrafficLight;

namespace BelzontAdr
{
    /// <summary>
    /// Doc 26 Case 5 — mixed-kind crossings (A-39/A-40, A-16). A-50 deferred.
    /// </summary>
    public static class AdrTrafficSignDoc26Case5Util
    {
        public static void CollectAtNode(
            EntityManager entityManager,
            in AdrTrafficSignWalkContext walk,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            Entity node,
            float chainMeter,
            DynamicBuffer<ConnectedEdge> connections,
            in AdrAggregateMarkerChainUtil.ChainNodeTopology topo,
            List<AdrTrafficSignRawCandidate> output)
        {
            Entity refEdge = walk.Elements.Length > 0 ? walk.Elements[0].m_Edge : Entity.Null;
            if (!AdrNetKindUtil.TryResolveOwnerKind(entityManager, walk.Aggregate, refEdge, out AdrNetKind aggregateKind)
                || aggregateKind is AdrNetKind.None or AdrNetKind.Tram)
            {
                // Table rows are Road→* and Train→* only.
                return;
            }

            CountIncidentKinds(
                entityManager,
                connections,
                out int roadLegs,
                out int trainLegs,
                out int tramTrackLegs,
                out bool anyRoadHasTramSublane);

            bool hasTrafficLightSubObject = NodeHasTrafficLightSubObject(entityManager, node);
            var travels = new[]
            {
                AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain,
                AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AgainstChain,
            };

            for (int t = 0; t < travels.Length; t++)
            {
                var travel = travels[t];
                Entity approachEdge = travel == AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain
                    ? topo.UpstreamMemberEdge
                    : topo.DownstreamMemberEdge;
                if (approachEdge == Entity.Null
                    || !AdrTrafficSignChainGeometryUtil.IsMemberEdge(walk, approachEdge)
                    || !TryFindMemberSegment(segments, approachEdge, out var approachSegment))
                {
                    continue;
                }

                if (!AdrAggregateMarkerChainUtil.PlacementEdgeSupportsChainTravel(
                        entityManager,
                        approachEdge,
                        travelAlongPlusChain: travel
                            == AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain,
                        plusChainIsEdgeStartToEnd: !approachSegment.IsReversedOnChain))
                {
                    continue;
                }

                if (!QualifiesCase5ForApproach(
                        entityManager,
                        connections,
                        approachEdge,
                        aggregateKind))
                {
                    continue;
                }

                if (aggregateKind == AdrNetKind.Road)
                {
                    if (trainLegs > 0)
                    {
                        Emit(
                            output,
                            node,
                            approachEdge,
                            chainMeter,
                            travel,
                            hasTrafficLightSubObject
                                ? MbstWarningSignCode.A40_FerroviaComBarreira
                                : MbstWarningSignCode.A39_FerroviaSemBarreira);
                    }

                    // A-16 only when tram is present at the node but this approach edge has no tram
                    // SubLane at all (either flow). Tram-on-road approaches skip.
                    if ((tramTrackLegs > 0 || anyRoadHasTramSublane)
                        && !RoadEdgeHasTramSupportingSublane(entityManager, approachEdge))
                    {
                        Emit(
                            output,
                            node,
                            approachEdge,
                            chainMeter,
                            travel,
                            MbstWarningSignCode.A16_BondeVLT);
                    }
                }
                else if (aggregateKind == AdrNetKind.Train
                         && (roadLegs > 0 || tramTrackLegs > 0))
                {
                    Emit(
                        output,
                        node,
                        approachEdge,
                        chainMeter,
                        travel,
                        hasTrafficLightSubObject
                            ? MbstWarningSignCode.A40_FerroviaComBarreira
                            : MbstWarningSignCode.A39_FerroviaSemBarreira);
                }
            }
        }

        /// <summary>
        /// Case 5 entry — any two of Road / Train / Tram, counting tram-supporting SubLanes on roads as Tram.
        /// </summary>
        public static bool IsMixedKindJunction(
            EntityManager entityManager,
            DynamicBuffer<ConnectedEdge> connections)
        {
            bool hasRoad = false;
            bool hasTrain = false;
            bool hasTram = false;
            for (int i = 0; i < connections.Length; i++)
            {
                Entity edge = connections[i].m_Edge;
                if (edge == Entity.Null
                    || !AdrNetKindUtil.TryGetNetKind(entityManager, edge, out AdrNetKind kind))
                {
                    continue;
                }

                switch (kind)
                {
                    case AdrNetKind.Road:
                        hasRoad = true;
                        if (RoadEdgeHasTramSupportingSublane(entityManager, edge))
                        {
                            hasTram = true;
                        }

                        break;
                    case AdrNetKind.Train:
                        hasTrain = true;
                        break;
                    case AdrNetKind.Tram:
                        hasTram = true;
                        break;
                }
            }

            int distinct = (hasRoad ? 1 : 0) + (hasTrain ? 1 : 0) + (hasTram ? 1 : 0);
            return distinct >= 2;
        }

        /// <summary>
        /// Doc 26 Case 5 gate: among other incident edges, ≥1 same kind as current and ≥1 foreign kind.
        /// For roads, tram-supporting SubLanes count as Tram capability.
        /// </summary>
        public static bool QualifiesCase5ForApproach(
            EntityManager entityManager,
            DynamicBuffer<ConnectedEdge> connections,
            Entity currentEdge,
            AdrNetKind currentKind)
        {
            if (currentEdge == Entity.Null || currentKind == AdrNetKind.None)
            {
                return false;
            }

            bool currentHasTram = currentKind == AdrNetKind.Road
                && RoadEdgeHasTramSupportingSublane(entityManager, currentEdge);

            bool hasSamePeer = false;
            bool hasForeign = false;
            for (int i = 0; i < connections.Length; i++)
            {
                Entity edge = connections[i].m_Edge;
                if (edge == Entity.Null || edge == currentEdge
                    || !AdrNetKindUtil.TryGetNetKind(entityManager, edge, out AdrNetKind kind)
                    || kind == AdrNetKind.None)
                {
                    continue;
                }

                if (kind == currentKind)
                {
                    hasSamePeer = true;
                    if (currentKind == AdrNetKind.Road)
                    {
                        bool otherHasTram = RoadEdgeHasTramSupportingSublane(entityManager, edge);
                        if (otherHasTram != currentHasTram)
                        {
                            hasForeign = true;
                        }
                    }

                    continue;
                }

                if (IsCase5ForeignKind(currentKind, kind))
                {
                    hasForeign = true;
                }
            }

            return hasSamePeer && hasForeign;
        }

        public static bool NodeHasTrafficLightSubObject(EntityManager entityManager, Entity node)
        {
            if (node == Entity.Null
                || !entityManager.TryGetBuffer(node, true, out DynamicBuffer<ObjectSubObject> subObjects))
            {
                return false;
            }

            for (int i = 0; i < subObjects.Length; i++)
            {
                Entity sub = subObjects[i].m_SubObject;
                if (sub != Entity.Null && entityManager.HasComponent<ObjectTrafficLight>(sub))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsCase5ForeignKind(AdrNetKind current, AdrNetKind other)
            => current switch
            {
                AdrNetKind.Road => other is AdrNetKind.Train or AdrNetKind.Tram,
                AdrNetKind.Train => other is AdrNetKind.Road or AdrNetKind.Tram,
                _ => false,
            };

        private static void CountIncidentKinds(
            EntityManager entityManager,
            DynamicBuffer<ConnectedEdge> connections,
            out int roadLegs,
            out int trainLegs,
            out int tramTrackLegs,
            out bool anyRoadHasTramSublane)
        {
            roadLegs = 0;
            trainLegs = 0;
            tramTrackLegs = 0;
            anyRoadHasTramSublane = false;
            for (int i = 0; i < connections.Length; i++)
            {
                Entity edge = connections[i].m_Edge;
                if (edge == Entity.Null
                    || !AdrNetKindUtil.TryGetNetKind(entityManager, edge, out AdrNetKind kind))
                {
                    continue;
                }

                switch (kind)
                {
                    case AdrNetKind.Road:
                        roadLegs++;
                        if (RoadEdgeHasTramSupportingSublane(entityManager, edge))
                        {
                            anyRoadHasTramSublane = true;
                        }

                        break;
                    case AdrNetKind.Train:
                        trainLegs++;
                        break;
                    case AdrNetKind.Tram:
                        tramTrackLegs++;
                        break;
                }
            }
        }

        private static bool RoadEdgeHasTramSupportingSublane(EntityManager entityManager, Entity edge)
        {
            if (!entityManager.TryGetBuffer(edge, true, out DynamicBuffer<NetSubLane> sublanes))
            {
                return false;
            }

            for (int i = 0; i < sublanes.Length; i++)
            {
                if (IsTramSupportingSublane(entityManager, sublanes[i]))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsTramSupportingSublane(EntityManager entityManager, NetSubLane sub)
        {
            if ((sub.m_PathMethods & PathMethod.Track) == 0
                || !entityManager.TryGetComponent(sub.m_SubLane, out PrefabRef prefabRef)
                || !entityManager.TryGetComponent(prefabRef.m_Prefab, out TrackLaneData trackLaneData))
            {
                return false;
            }

            return (trackLaneData.m_TrackTypes & TrackTypes.Tram) != 0;
        }

        private static bool TryFindMemberSegment(
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            Entity edge,
            out AdrTrafficSignMemberSegment segment)
        {
            segment = default;
            for (int i = 0; i < segments.Count; i++)
            {
                if (segments[i].Edge == edge)
                {
                    segment = segments[i];
                    return true;
                }
            }

            return false;
        }

        private static void Emit(
            List<AdrTrafficSignRawCandidate> output,
            Entity node,
            Entity approachEdge,
            float chainMeter,
            AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection travel,
            MbstWarningSignCode code)
        {
            var raw = AdrTrafficSignRawCandidate.AtChainPoint(
                code,
                TrafficSignAnchorKind.Node,
                node,
                0f,
                chainMeter,
                travel);
            raw.ApproachMemberEdge = approachEdge;
            output.Add(raw);
        }
    }
}
