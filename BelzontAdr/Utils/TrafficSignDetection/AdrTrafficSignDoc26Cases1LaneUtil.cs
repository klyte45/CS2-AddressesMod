using BelzontAdr.Utils.AggregateMarker;
using Colossal.Entities;
using Game.Net;
using Game.Prefabs;
using System;
using Unity.Entities;

namespace BelzontAdr
{
    /// <summary>
    /// Doc 26 Case 1a — lane-count plates (A-21a…f, A-42c/d) at a 2-leg member joint.
    /// </summary>
    public static class AdrTrafficSignDoc26Cases1LaneUtil
    {
        /// <summary>
        /// Doc 26 Case 1a table for one chain travel pass (current/next oriented by <paramref name="travel"/>).
        /// </summary>
        public static MbstWarningSignCode?[] TryResolveCase1abPlate(
            EntityManager em,
            Entity junctionNode,
            Entity currentMemberEdge,
            Entity nextMemberEdge,
            bool currentIsReversedOnChain,
            bool nextIsReversedOnChain,
            AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection travel)
        {
            Entity fromEdge;
            Entity toEdge;
            bool fromReversed;
            bool toReversed;
            if (travel == AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain)
            {
                fromEdge = currentMemberEdge;
                toEdge = nextMemberEdge;
                fromReversed = currentIsReversedOnChain;
                toReversed = nextIsReversedOnChain;
            }
            else
            {
                fromEdge = nextMemberEdge;
                toEdge = currentMemberEdge;
                fromReversed = nextIsReversedOnChain;
                toReversed = currentIsReversedOnChain;
            }

            var networkKind = GetBasicNetworkKind(em, fromEdge) & GetBasicNetworkKind(em, toEdge);
            if (networkKind == 0)
            {
                return null;
            }

            if (!em.TryGetComponent(fromEdge, out Edge fromNet)
                || !em.TryGetComponent(toEdge, out Edge toNet))
            {
                return null;
            }

            bool fromAtStart = fromNet.m_Start == junctionNode;
            bool toAtStart = toNet.m_Start == junctionNode;

            bool fromInverted = !TravelIsStartToEndOnMember(fromReversed, travel);
            bool toInverted = !TravelIsStartToEndOnMember(toReversed, travel);

            LaneReadResult fromLanesResult = MapSubLanes(em, fromEdge, networkKind, fromAtStart, fromInverted);
            LaneReadResult toLanesResult = MapSubLanes(em, toEdge, networkKind, toAtStart, toInverted);

            // Case 1b: one-way → two-way via composition. Do not infer from SubLane Invert:
            // LaneSystem.Invert swaps EdgeDelta to .yx, so opposing lanes fail
            // IsLaneConnectedToSide and never register as reverse traffic.
            bool fromIsOneWay = AdrAggregateMarkerPoseUtil.AnalyzeCrossSection(em, fromEdge).IsOneWay;
            bool toIsOneWay = AdrAggregateMarkerPoseUtil.AnalyzeCrossSection(em, toEdge).IsOneWay;

            bool fromHasMedians = AdrAggregateMarkerPoseUtil.EdgeHasSeparatedCarriageways(em, fromEdge);
            bool toHasMedians = AdrAggregateMarkerPoseUtil.EdgeHasSeparatedCarriageways(em, toEdge);

            // 1a/1b/1c–1e share one array; abort the whole joint when next node has no lane plate.
            return toLanesResult.laneCount == 0
                ? null
                : [
                toLanesResult.ConnectionsResultsAsInt == 0
                ? (fromLanesResult.ConnectionsResultsAsInt) switch
                {
                    0 => fromLanesResult.disconnectedMiddle > 0 ? MbstWarningSignCode.A42c_PistaDividida : null,
                    1 => MbstWarningSignCode.A21b_EstreitamentoEsquerda,
                    2 => MbstWarningSignCode.A21c_EstreitamentoDireita,
                    3 => fromLanesResult.laneCount - fromLanesResult.disconnectedMiddle > 2 ? MbstWarningSignCode.A21a_EstreitamentoCentro : null,
                    _ => null,
                }
                : (toLanesResult.ConnectionsResultsAsInt) switch
                {
                    0 => toLanesResult.disconnectedMiddle > 0 ? MbstWarningSignCode.A42d_FimPistaDividida : null,
                    1 => MbstWarningSignCode.A21d_AlargamentoEsquerda,
                    2 => MbstWarningSignCode.A21e_AlargamentoDireita,
                    3 => toLanesResult.laneCount - toLanesResult.disconnectedMiddle > 2 ? MbstWarningSignCode.A21f_AlargamentoCentro : null,
                    _ => null,
                },
                fromIsOneWay && !toIsOneWay ? MbstWarningSignCode.A25_MaoDuplaAdiante : null,
                fromHasMedians != toHasMedians
                    ? toHasMedians
                        ? (toIsOneWay ? MbstWarningSignCode.A42c_PistaDividida : MbstWarningSignCode.A42a_InicioPistaDupla)
                        : (!fromIsOneWay ? MbstWarningSignCode.A42b_FimPistaDupla: MbstWarningSignCode.A42d_FimPistaDividida)
                    : null];
        }

        private static bool TravelIsStartToEndOnMember(
            bool isReversedOnChain,
            AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection travel)
            => travel == AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain
                ? !isReversedOnChain
                : isReversedOnChain;

        [Flags]
        public enum NetworkKind : byte
        {
            None,
            Road = 0x1,
            Tram = 0x2,
            Train = 0x4,
            Subway = 0x8,
        }

        public static NetworkKind GetBasicNetworkKind(EntityManager em, Entity edgeEntity)
        {
            NetworkKind result = 0;
            if (em.HasComponent<Game.Net.Road>(edgeEntity))
            {
                result |= NetworkKind.Road;
            }

            if (em.HasComponent<Game.Net.TrainTrack>(edgeEntity))
            {
                result |= NetworkKind.Train;
            }

            if (em.HasComponent<Game.Net.TramTrack>(edgeEntity))
            {
                result |= NetworkKind.Tram;
            }

            if (em.HasComponent<Game.Net.SubwayTrack>(edgeEntity))
            {
                result |= NetworkKind.Subway;
            }

            return result;
        }

        private static bool IsAcceptable(this NetworkKind networkKind, EntityManager em, Game.Net.SubLane s)
        {
            if ((networkKind & NetworkKind.Road) != 0 && (s.m_PathMethods & Game.Pathfind.PathMethod.Road) != 0)
            {
                return true;
            }

            if ((networkKind & (NetworkKind.Train | NetworkKind.Tram | NetworkKind.Subway)) != 0
                && (s.m_PathMethods & Game.Pathfind.PathMethod.Track) != 0)
            {
                var prefabRef = em.GetComponentData<PrefabRef>(s.m_SubLane);
                return em.TryGetComponent<TrackLaneData>(prefabRef.m_Prefab, out var trackLaneData)
                    && (
                           ((trackLaneData.m_TrackTypes & TrackTypes.Train) != 0 && (networkKind & NetworkKind.Train) != 0)
                        || ((trackLaneData.m_TrackTypes & TrackTypes.Tram) != 0 && (networkKind & NetworkKind.Tram) != 0)
                        || ((trackLaneData.m_TrackTypes & TrackTypes.Subway) != 0 && (networkKind & NetworkKind.Subway) != 0)
                    );
            }

            return false;
        }

        private static bool IsLaneConnectedToSide(EntityManager em, Game.Net.SubLane sublane, bool testWithStart)
        {
            const float tol = 0.02f;
            return em.TryGetComponent<EdgeLane>(sublane.m_SubLane, out var laneData)
                && (testWithStart
                    ? laneData.m_EdgeDelta.x <= tol
                    : laneData.m_EdgeDelta.y >= 1f - tol);
        }

        private static bool IsLaneCorrectDirection(EntityManager em, Game.Net.SubLane sublane, bool shallBeInverted)
        {
            return em.TryGetComponent<Game.Net.CarLane>(sublane.m_SubLane, out var carLaneData)
                && ((carLaneData.m_Flags & CarLaneFlags.Invert) != 0) == shallBeInverted;
        }

        private struct LaneReadResult
        {
            public bool disconnectedLeft;
            public int disconnectedMiddle;
            public bool disconnectedRight;
            public byte laneCount;
            public readonly int ConnectionsResultsAsInt => (disconnectedLeft ? 1 : 0) | (disconnectedRight ? 2 : 0);
        }

        private static LaneReadResult MapSubLanes(
            EntityManager em,
            Entity edge,
            NetworkKind acceptableKind,
            bool lookToStartEdge,
            bool lookForReverseLanes)
        {
            var sublanes = em.GetBuffer<Game.Net.SubLane>(edge, true);
            var output = new LaneReadResult();
            if ((acceptableKind & NetworkKind.Road) == 0)
            {
                return output;
            }

            for (int i = 0; i < sublanes.Length; i++)
            {
                var sublane = sublanes[i];
                if (!acceptableKind.IsAcceptable(em, sublane)
                    || !IsLaneConnectedToSide(em, sublane, lookToStartEdge)
                    || !IsLaneCorrectDirection(em, sublane, lookForReverseLanes))
                {
                    continue;
                }

                em.TryGetComponent<EdgeLane>(sublane.m_SubLane, out var edgeLaneData);
                em.TryGetComponent<Game.Net.CarLane>(sublane.m_SubLane, out var carLaneData);
                if ((carLaneData.m_Flags & CarLaneFlags.LeftLimit) != 0)
                {
                    if (lookToStartEdge
                        ? edgeLaneData.m_ConnectedStartCount == 0
                        : edgeLaneData.m_ConnectedEndCount == 0)
                    {
                        output.disconnectedLeft = true;
                    }
                }
                else if ((carLaneData.m_Flags & CarLaneFlags.RightLimit) != 0)
                {
                    if (lookToStartEdge
                        ? edgeLaneData.m_ConnectedStartCount == 0
                        : edgeLaneData.m_ConnectedEndCount == 0)
                    {
                        output.disconnectedRight = true;
                    }
                }
                else if (lookToStartEdge
                         ? edgeLaneData.m_ConnectedStartCount == 0
                         : edgeLaneData.m_ConnectedEndCount == 0)
                {
                    output.disconnectedMiddle++;
                }

                output.laneCount++;
            }

            return output;
        }
    }
}