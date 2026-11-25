using Colossal.Entities;
using Colossal.Mathematics;
using Game.Net;
using Game.Prefabs;
using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;
using NetCarLane = Game.Net.CarLane;
using NetGate = Game.Net.Gate;
using NetSubLane = Game.Net.SubLane;
using ObjectTransform = Game.Objects.Transform;

namespace BelzontAdr
{
    /// <summary>Cross-net proximity detectors (RefsLibrary doc 20).</summary>
    public static class AdrTrafficSignProximityUtil
    {
        public static void CollectRawCandidates(
            EntityManager entityManager,
            AdrMainSystem adrMain,
            AdrHighwayRoutesSystem highwayRoutes,
            in AdrTrafficSignWalkContext walk,
            HashSet<Entity> junctionNodes,
            List<AdrTrafficSignRawCandidate> output)
        {
            foreach (Entity node in junctionNodes)
            {
                if (node == Entity.Null || !entityManager.Exists(node))
                {
                    continue;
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

                if (!entityManager.TryGetBuffer(node, true, out DynamicBuffer<ConnectedEdge> connections))
                {
                    continue;
                }

                TryRailAtNode(entityManager, node, chainMeter, connections, output);
                TryTramAtNode(entityManager, node, chainMeter, connections, output);
                TrySignalAtNode(entityManager, node, chainMeter, connections, output);
            }

            TryCrosswalksAlongWalk(entityManager, walk, output);
            TrySchoolsNearWalk(entityManager, walk, output);
        }

        private static void TryRailAtNode(
            EntityManager entityManager,
            Entity node,
            float chainMeter,
            DynamicBuffer<ConnectedEdge> connections,
            List<AdrTrafficSignRawCandidate> output)
        {
            bool hasTrain = false;
            bool memberRoad = false;
            for (int i = 0; i < connections.Length; i++)
            {
                Entity edge = connections[i].m_Edge;
                if (edge == Entity.Null)
                {
                    continue;
                }

                if (AdrNetKindUtil.TryGetNetKind(entityManager, edge, out AdrNetKind kind))
                {
                    if (kind == AdrNetKind.Train)
                    {
                        hasTrain = true;
                    }
                    else if (kind == AdrNetKind.Road && EdgeHasCarRoadLane(entityManager, edge))
                    {
                        memberRoad = true;
                    }
                }
            }

            if (!hasTrain || !memberRoad)
            {
                return;
            }

            bool gated = entityManager.HasComponent<NetGate>(node);
            var code = gated
                ? CtbWarningSignCode.A40_FerroviaComBarreira
                : CtbWarningSignCode.A39_FerroviaSemBarreira;
            if (!gated && !HasLevelCrossingContext(entityManager, connections))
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

        private static void TryTramAtNode(
            EntityManager entityManager,
            Entity node,
            float chainMeter,
            DynamicBuffer<ConnectedEdge> connections,
            List<AdrTrafficSignRawCandidate> output)
        {
            bool hasTram = false;
            bool memberRoad = false;
            for (int i = 0; i < connections.Length; i++)
            {
                Entity edge = connections[i].m_Edge;
                if (edge == Entity.Null)
                {
                    continue;
                }

                if (AdrNetKindUtil.TryGetNetKind(entityManager, edge, out AdrNetKind kind))
                {
                    if (kind == AdrNetKind.Tram)
                    {
                        hasTram = true;
                    }
                    else if (kind == AdrNetKind.Road && EdgeHasCarRoadLane(entityManager, edge))
                    {
                        memberRoad = true;
                    }
                }
            }

            if (!hasTram || !memberRoad)
            {
                return;
            }

            output.Add(AdrTrafficSignRawCandidate.AtChainPoint(
                CtbWarningSignCode.A16_BondeVLT,
                TrafficSignAnchorKind.Node,
                node,
                0f,
                chainMeter,
                AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain));
        }

        private static void TrySignalAtNode(
            EntityManager entityManager,
            Entity node,
            float chainMeter,
            DynamicBuffer<ConnectedEdge> connections,
            List<AdrTrafficSignRawCandidate> output)
        {
            if (!entityManager.HasComponent<TrafficLights>(node))
            {
                return;
            }

            if (!AllConnectionsAreRoad(entityManager, connections))
            {
                return;
            }

            float maxSpeed = 0f;
            for (int i = 0; i < connections.Length; i++)
            {
                maxSpeed = math.max(maxSpeed, GetMaxCarLaneSpeed(entityManager, connections[i].m_Edge));
            }

            if (maxSpeed < AdrTrafficSignDetectorTunables.SpeedSignalWarnMinMs)
            {
                return;
            }

            output.Add(AdrTrafficSignRawCandidate.AtChainPoint(
                CtbWarningSignCode.A14_Semaforo,
                TrafficSignAnchorKind.Node,
                node,
                0f,
                chainMeter,
                AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain));
        }

        private static void TryCrosswalksAlongWalk(
            EntityManager entityManager,
            in AdrTrafficSignWalkContext walk,
            List<AdrTrafficSignRawCandidate> output)
        {
            for (int i = 0; i < walk.Elements.Length; i++)
            {
                Entity edge = walk.Elements[i].m_Edge;
                if (edge == Entity.Null
                    || !entityManager.TryGetComponent(edge, out Composition composition))
                {
                    continue;
                }

                if (!entityManager.TryGetComponent(composition.m_Edge, out NetCompositionData netData))
                {
                    continue;
                }

                if ((netData.m_Flags.m_General & CompositionFlags.General.Crosswalk) == 0)
                {
                    continue;
                }

                float chain = 0f;
                for (int j = walk.IsInverseAggregate ? walk.Elements.Length - 1 : 0;
                     walk.IsInverseAggregate ? j > i : j < i;
                     j += walk.IsInverseAggregate ? -1 : 1)
                {
                    Entity e = walk.Elements[j].m_Edge;
                    if (e != Entity.Null && entityManager.TryGetComponent(e, out Curve c))
                    {
                        chain += c.m_Length;
                    }
                }

                output.Add(AdrTrafficSignRawCandidate.AtChainPoint(
                    CtbWarningSignCode.A32b_PassagemPedestres,
                    TrafficSignAnchorKind.EdgeCurve,
                    edge,
                    0.5f,
                    chain,
                    AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain));
            }
        }

        private static void TrySchoolsNearWalk(
            EntityManager entityManager,
            in AdrTrafficSignWalkContext walk,
            List<AdrTrafficSignRawCandidate> output)
        {
            using var schools = entityManager.CreateEntityQuery(ComponentType.ReadOnly<Game.Buildings.School>());
            using var entities = schools.ToEntityArray(Unity.Collections.Allocator.Temp);
            for (int i = 0; i < entities.Length; i++)
            {
                Entity school = entities[i];
                if (!entityManager.TryGetComponent(school, out ObjectTransform transform))
                {
                    continue;
                }

                float nearestChain = FindNearestChainMeter(entityManager, walk, transform.m_Position);
                if (nearestChain < 0f
                    || nearestChain > walk.ChainLengthMeters + AdrTrafficSignDetectorTunables.ProximityScanMarginMeters)
                {
                    continue;
                }

                output.Add(AdrTrafficSignRawCandidate.AtChainPoint(
                    CtbWarningSignCode.A33a_AreaEscolar,
                    TrafficSignAnchorKind.ChainMeter,
                    walk.Aggregate,
                    0f,
                    math.clamp(nearestChain, 0f, walk.ChainLengthMeters),
                    AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain));
            }
        }

        private static float FindNearestChainMeter(
            EntityManager entityManager,
            in AdrTrafficSignWalkContext walk,
            float3 worldPos)
        {
            float best = -1f;
            float bestDist = float.MaxValue;
            float chain = 0f;
            for (int i = walk.IsInverseAggregate ? walk.Elements.Length - 1 : 0;
                 walk.IsInverseAggregate ? i >= 0 : i < walk.Elements.Length;
                 i += walk.IsInverseAggregate ? -1 : 1)
            {
                Entity edge = walk.Elements[i].m_Edge;
                float len = 0f;
                if (edge != Entity.Null && entityManager.TryGetComponent(edge, out Curve curve))
                {
                    len = curve.m_Length;
                    if (entityManager.TryGetComponent(edge, out EdgeGeometry geom))
                    {
                        float3 p0 = MathUtils.Position(geom.m_Start.m_Left, 0f);
                        float3 p1 = MathUtils.Position(geom.m_End.m_Left, 0f);
                        float d0 = math.distance(worldPos, p0);
                        float d1 = math.distance(worldPos, p1);
                        float d = math.min(d0, d1);
                        if (d < bestDist)
                        {
                            bestDist = d;
                            best = chain;
                        }
                    }
                }

                chain += len;
            }

            return bestDist <= AdrTrafficSignDetectorTunables.ProximityScanMarginMeters ? best : -1f;
        }

        private static bool AllConnectionsAreRoad(EntityManager entityManager, DynamicBuffer<ConnectedEdge> connections)
        {
            for (int i = 0; i < connections.Length; i++)
            {
                if (!AdrNetKindUtil.IsRoadEdge(entityManager, connections[i].m_Edge))
                {
                    return false;
                }
            }

            return connections.Length > 0;
        }

        private static bool EdgeHasCarRoadLane(EntityManager entityManager, Entity edge)
        {
            if (!entityManager.TryGetComponent(edge, out Composition composition)
                || !entityManager.TryGetBuffer(composition.m_Edge, true, out DynamicBuffer<NetCompositionLane> lanes))
            {
                return false;
            }

            for (int i = 0; i < lanes.Length; i++)
            {
                if ((lanes[i].m_Flags & LaneFlags.Road) != 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static float GetMaxCarLaneSpeed(EntityManager entityManager, Entity edge)
        {
            if (!entityManager.TryGetComponent(edge, out Composition composition)
                || !entityManager.TryGetBuffer(composition.m_Edge, true, out DynamicBuffer<NetCompositionLane> lanes))
            {
                return 0f;
            }

            float max = 0f;
            for (int i = 0; i < lanes.Length; i++)
            {
                if ((lanes[i].m_Flags & LaneFlags.Road) == 0)
                {
                    continue;
                }

                // CarLane speed is on lane entities in world; composition stores lane refs only — use RoadData when present.
                max = math.max(max, 0f);
            }

            if (max > 0f)
            {
                return max;
            }

            if (entityManager.TryGetBuffer(edge, true, out DynamicBuffer<NetSubLane> subLanes))
            {
                for (int i = 0; i < subLanes.Length; i++)
                {
                    Entity laneEntity = subLanes[i].m_SubLane;
                    if (entityManager.TryGetComponent(laneEntity, out NetCarLane carLane))
                    {
                        max = math.max(max, carLane.m_SpeedLimit);
                    }
                }
            }

            return max;
        }

        private static bool HasLevelCrossingContext(EntityManager entityManager, DynamicBuffer<ConnectedEdge> connections)
        {
            for (int i = 0; i < connections.Length; i++)
            {
                Entity edge = connections[i].m_Edge;
                if (!entityManager.TryGetComponent(edge, out Composition composition)
                    || !entityManager.TryGetComponent(composition.m_Edge, out NetCompositionData netData))
                {
                    continue;
                }

                if ((netData.m_Flags.m_General & CompositionFlags.General.LevelCrossing) != 0)
                {
                    return true;
                }
            }

            return false;
        }
    }
}