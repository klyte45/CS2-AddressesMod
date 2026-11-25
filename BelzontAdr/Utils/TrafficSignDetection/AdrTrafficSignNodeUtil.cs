using Colossal.Entities;
using Colossal.Mathematics;
using Game.Net;
using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;

namespace BelzontAdr
{
    /// <summary>Junction topology detectors (RefsLibrary doc 18).</summary>
    public static class AdrTrafficSignNodeUtil
    {
        private static readonly HashSet<long> s_seenNodeCode = new();

        public static void CollectRawCandidates(
            EntityManager entityManager,
            AdrMainSystem adrMain,
            AdrHighwayRoutesSystem highwayRoutes,
            in AdrTrafficSignWalkContext walk,
            HashSet<Entity> junctionNodes,
            List<AdrTrafficSignRawCandidate> output)
        {
            s_seenNodeCode.Clear();
            foreach (Entity node in junctionNodes)
            {
                if (node == Entity.Null
                    || !entityManager.Exists(node)
                    || !entityManager.TryGetBuffer(node, true, out DynamicBuffer<ConnectedEdge> connections))
                {
                    continue;
                }

                if (!TryCollectRoadLegs(entityManager, node, connections, out var roadLegs, out int roadLegCount))
                {
                    continue;
                }

                if (!PassesTwoWayGate(entityManager, roadLegs))
                {
                    // A-12 / A-13 may still apply when roads-only passes
                    if (!AllLegsAreRoad(entityManager, connections))
                    {
                        continue;
                    }
                }

                if (!AdrAggregateMarkerChainUtil.TryGetChainDistanceAtNode(
                        entityManager,
                        adrMain,
                        highwayRoutes,
                        walk.Aggregate,
                        walk.Elements,
                        node,
                        out float chainMeter))
                {
                    continue;
                }

                if (entityManager.HasComponent<Roundabout>(node))
                {
                    TryEmitNode(
                        output,
                        node,
                        chainMeter,
                        CtbWarningSignCode.A12_Rotatoria);
                    continue;
                }

                if (!AllLegsAreRoad(entityManager, connections))
                {
                    continue;
                }

                if (TryEmitMerge(
                        entityManager,
                        adrMain,
                        highwayRoutes,
                        walk,
                        node,
                        chainMeter,
                        roadLegs,
                        output))
                {
                    continue;
                }

                if (TryEmitLateralJoin(entityManager, walk, node, chainMeter, roadLegs, output))
                {
                    continue;
                }

                ClassifyCrossTY(
                    entityManager,
                    node,
                    chainMeter,
                    roadLegs,
                    roadLegCount,
                    output);
            }
        }

        private static void TryEmitNode(
            List<AdrTrafficSignRawCandidate> output,
            Entity node,
            float chainMeter,
            CtbWarningSignCode code)
        {
            long key = ((long)node.Index << 32) | (uint)(int)code;
            if (!s_seenNodeCode.Add(key))
            {
                return;
            }

            output.Add(AdrTrafficSignRawCandidate.AtChainPoint(
                code,
                TrafficSignAnchorKind.Node,
                node,
                0f,
                chainMeter,
                AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain));
        }

        private static bool AllLegsAreRoad(EntityManager entityManager, DynamicBuffer<ConnectedEdge> connections)
        {
            for (int i = 0; i < connections.Length; i++)
            {
                Entity edge = connections[i].m_Edge;
                if (edge == Entity.Null || !AdrNetKindUtil.IsRoadEdge(entityManager, edge))
                {
                    return false;
                }
            }

            return connections.Length > 0;
        }

        private static bool TryCollectRoadLegs(
            EntityManager entityManager,
            Entity node,
            DynamicBuffer<ConnectedEdge> connections,
            out List<(Entity edge, float2 dir)> roadLegs,
            out int roadLegCount)
        {
            roadLegs = new List<(Entity, float2)>(connections.Length);
            roadLegCount = 0;
            for (int i = 0; i < connections.Length; i++)
            {
                Entity edge = connections[i].m_Edge;
                if (edge == Entity.Null || !AdrNetKindUtil.IsRoadEdge(entityManager, edge))
                {
                    continue;
                }

                roadLegCount++;
                if (TryGetApproachDirection(entityManager, edge, node, out float2 dir))
                {
                    roadLegs.Add((edge, dir));
                }
            }

            return roadLegCount > 0;
        }

        private static bool PassesTwoWayGate(EntityManager entityManager, List<(Entity edge, float2 dir)> roadLegs)
        {
            for (int i = 0; i < roadLegs.Count; i++)
            {
                var section = AdrAggregateMarkerPoseUtil.AnalyzeCrossSection(entityManager, roadLegs[i].edge);
                if (!section.IsOneWay)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool TryGetApproachDirection(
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

        private static bool TryEmitMerge(
            EntityManager entityManager,
            AdrMainSystem adrMain,
            AdrHighwayRoutesSystem highwayRoutes,
            in AdrTrafficSignWalkContext walk,
            Entity node,
            float chainMeter,
            List<(Entity edge, float2 dir)> roadLegs,
            List<AdrTrafficSignRawCandidate> output)
        {
            if (!AdrAggregateMarkerChainUtil.TryResolveChainNodeTopology(
                    entityManager,
                    adrMain,
                    highwayRoutes,
                    walk.Aggregate,
                    walk.Elements,
                    node,
                    walk.ChainLengthMeters,
                    out var topo)
                || topo.DownstreamMemberEdge == Entity.Null)
            {
                return false;
            }

            var memberSection = AdrAggregateMarkerPoseUtil.AnalyzeCrossSection(
                entityManager, topo.DownstreamMemberEdge);
            if (memberSection.IsOneWay)
            {
                return false;
            }

            for (int i = 0; i < roadLegs.Count; i++)
            {
                var leg = roadLegs[i];
                if (leg.edge == topo.DownstreamMemberEdge || leg.edge == topo.UpstreamMemberEdge)
                {
                    continue;
                }

                var incomingSection = AdrAggregateMarkerPoseUtil.AnalyzeCrossSection(entityManager, leg.edge);
                if (!incomingSection.IsOneWay)
                {
                    continue;
                }

                if (!entityManager.TryGetComponent(leg.edge, out Edge netEdge))
                {
                    continue;
                }

                Entity otherNode = netEdge.m_Start == node ? netEdge.m_End : netEdge.m_Start;
                bool memberStartToEnd = entityManager.TryGetComponent(topo.DownstreamMemberEdge, out Edge memberEdge)
                    && memberEdge.m_Start == node;
                if (!AdrAggregateMarkerJunctionTurnUtil.HasIncomingTurnOntoMember(
                        entityManager,
                        node,
                        leg.edge,
                        otherNode,
                        topo.DownstreamMemberEdge,
                        memberStartToEnd))
                {
                    continue;
                }

                bool mergeFromLeft = leg.dir.y > 0f;
                var code = mergeFromLeft
                    ? CtbWarningSignCode.A13a_ConfluenciaEsquerda
                    : CtbWarningSignCode.A13b_ConfluenciaDireita;
                TryEmitNode(output, node, chainMeter, code);
                return true;
            }

            return false;
        }

        private static bool TryEmitLateralJoin(
            EntityManager entityManager,
            in AdrTrafficSignWalkContext walk,
            Entity node,
            float chainMeter,
            List<(Entity edge, float2 dir)> roadLegs,
            List<AdrTrafficSignRawCandidate> output)
        {
            if (roadLegs.Count != 3)
            {
                return false;
            }

            // Heuristic: one non-member lateral when 3 road legs
            int memberLegs = 0;
            float2 memberDir = default;
            float2 lateralDir = default;
            bool lateralLeft = false;
            for (int i = 0; i < roadLegs.Count; i++)
            {
                bool isMember = false;
                for (int e = 0; e < walk.Elements.Length; e++)
                {
                    if (walk.Elements[e].m_Edge == roadLegs[i].edge)
                    {
                        isMember = true;
                        break;
                    }
                }

                if (isMember)
                {
                    memberLegs++;
                    memberDir = roadLegs[i].dir;
                }
                else
                {
                    lateralDir = roadLegs[i].dir;
                }
            }

            if (memberLegs != 2 || math.lengthsq(lateralDir) < 0.0001f)
            {
                return false;
            }

            float cross = memberDir.x * lateralDir.y - memberDir.y * lateralDir.x;
            lateralLeft = cross > 0f;
            var code = lateralLeft
                ? CtbWarningSignCode.A7a_ViaLateralEsquerda
                : CtbWarningSignCode.A7b_ViaLateralDireita;
            TryEmitNode(output, node, chainMeter, code);
            return true;
        }

        private static void ClassifyCrossTY(
            EntityManager entityManager,
            Entity node,
            float chainMeter,
            List<(Entity edge, float2 dir)> roadLegs,
            int roadLegCount,
            List<AdrTrafficSignRawCandidate> output)
        {
            if (roadLegs.Count < 3)
            {
                return;
            }

            float minAngle = 180f;
            float maxAngle = 0f;
            for (int i = 0; i < roadLegs.Count; i++)
            {
                for (int j = i + 1; j < roadLegs.Count; j++)
                {
                    float dot = math.clamp(math.dot(roadLegs[i].dir, roadLegs[j].dir), -1f, 1f);
                    float angle = math.degrees(math.acos(dot));
                    minAngle = math.min(minAngle, angle);
                    maxAngle = math.max(maxAngle, angle);
                }
            }

            CtbWarningSignCode code;
            if (minAngle < AdrTrafficSignDetectorTunables.AngleTvsYDeg)
            {
                code = CtbWarningSignCode.A9_BifurcacaoY;
            }
            else if (maxAngle > AdrTrafficSignDetectorTunables.AngleTvsYDeg)
            {
                code = CtbWarningSignCode.A8_IntersecaoT;
            }
            else if (roadLegCount >= AdrTrafficSignDetectorTunables.MinRoadLegsForCross)
            {
                code = CtbWarningSignCode.A6_CruzamentoVias;
            }
            else
            {
                return;
            }

            TryEmitNode(output, node, chainMeter, code);
        }
    }
}