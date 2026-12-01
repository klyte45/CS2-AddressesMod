using BelzontAdr.Utils.AggregateMarker;
using Belzont.Utils;
using Colossal.Entities;
using Colossal.Mathematics;
using Game.Net;
using Game.Prefabs;
using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;
using NetCarLane = Game.Net.CarLane;
using NetSubLane = Game.Net.SubLane;

namespace BelzontAdr
{
    /// <summary>Doc 26 Cases 0–5 warning detectors (curves remain in <see cref="AdrTrafficSignCurveUtil"/>).</summary>
    public static class AdrTrafficSignDoc26Util
    {
        private readonly struct ProvisionalEmit
        {
            public readonly Entity Node;
            public readonly Entity ApproachEdge;
            public readonly float ChainMeter;
            public readonly MbstWarningSignCode Code;
            public readonly AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection Travel;
            public readonly float SideSign;

            public ProvisionalEmit(
                Entity node,
                Entity approachEdge,
                float chainMeter,
                MbstWarningSignCode code,
                AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection travel,
                float sideSign)
            {
                Node = node;
                ApproachEdge = approachEdge;
                ChainMeter = chainMeter;
                Code = code;
                Travel = travel;
                SideSign = sideSign;
            }

            public bool IsStaggerEligible
                => Code is MbstWarningSignCode.A7a_ViaLateralEsquerda
                    or MbstWarningSignCode.A7b_ViaLateralDireita;
        }

        private readonly struct GradeEpisode
        {
            public readonly Entity Edge;
            public readonly float ChainStart;
            public readonly float ChainEnd;
            /// <summary>Grade % chain start → chain end (same axis as <see cref="TryReadChainOrientedGradePercent"/>).</summary>
            public readonly float OrientedGradePercent;

            public GradeEpisode(Entity edge, float chainStart, float chainEnd, float orientedGradePercent)
            {
                Edge = edge;
                ChainStart = chainStart;
                ChainEnd = chainEnd;
                OrientedGradePercent = orientedGradePercent;
            }
        }

        private static readonly HashSet<long> s_seenApproach = new();
        private static readonly List<ProvisionalEmit> s_provisionals = new(64);
        private static readonly List<GradeEpisode> s_gradeEpisodes = new(32);

        public static void CollectRawCandidates(
            EntityManager entityManager,
            AdrMainSystem adrMain,
            AdrHighwayRoutesSystem highwayRoutes,
            in AdrTrafficSignWalkContext walk,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            HashSet<Entity> junctionNodes,
            List<AdrTrafficSignRawCandidate> output)
        {
            s_seenApproach.Clear();
            s_provisionals.Clear();
            s_gradeEpisodes.Clear();

            CollectCase1OnSegments(entityManager, walk, segments, output);
            CollectCrosswalksAtAggregateNodes(entityManager, segments, junctionNodes, output);
            CollectDeadEndsOnWalk(entityManager, walk, segments, output);
            CoalesceGradeEpisodes(entityManager, segments, output);

            var travels = new[]
            {
                AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain,
                AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AgainstChain,
            };

            foreach (Entity node in junctionNodes)
            {
                if (node == Entity.Null
                    || !entityManager.Exists(node)
                    || !entityManager.TryGetBuffer(node, true, out DynamicBuffer<ConnectedEdge> connections))
                {
                    continue;
                }

                if (!AdrAggregateMarkerChainUtil.TryResolveChainNodeTopology(
                        entityManager,
                        adrMain,
                        highwayRoutes,
                        walk.Aggregate,
                        walk.Elements,
                        node,
                        walk.ChainLengthMeters,
                        out var topo))
                {
                    continue;
                }

                float chainMeter = topo.JunctionChainMeters;
                bool mixed = IsMixedKindJunction(entityManager, connections);

                if (mixed)
                {
                    AdrTrafficSignDoc26Case5Util.CollectAtNode(
                        entityManager,
                        walk,
                        segments,
                        node,
                        chainMeter,
                        connections,
                        topo,
                        output);
                }

                int sameKindLegs = AdrTrafficSignChainGeometryUtil.CountRoadLegs(entityManager, node);
                if (mixed || sameKindLegs < 3)
                {
                    for (int t = 0; t < travels.Length; t++)
                    {
                        var travel = travels[t];
                        if (!TryResolveApproachEdge(
                                entityManager,
                                walk,
                                segments,
                                topo,
                                node,
                                travel,
                                out Entity approachEdge,
                                out _))
                        {
                            continue;
                        }

                        TryEmitCase0aFlags(entityManager, node, approachEdge, chainMeter, travel, output);
                    }

                    continue;
                }

                for (int t = 0; t < travels.Length; t++)
                {
                    var travel = travels[t];
                    if (!TryResolveApproachEdge(
                            entityManager,
                            walk,
                            segments,
                            topo,
                            node,
                            travel,
                            out Entity approachEdge,
                            out float2 uIn))
                    {
                        continue;
                    }

                    TryEmitCase0aFlags(entityManager, node, approachEdge, chainMeter, travel, output);

                    if (!TryClassifyTopologyForApproach(
                            entityManager,
                            node,
                            connections,
                            approachEdge,
                            uIn,
                            sameKindLegs,
                            travel,
                            chainMeter,
                            out var code,
                            out float sideSign))
                    {
                        continue;
                    }

                    s_provisionals.Add(new ProvisionalEmit(
                        node, approachEdge, chainMeter, code, travel, sideSign));
                }
            }

            CoalesceStaggeredAndEmit(output);
        }

        private static void CoalesceStaggeredAndEmit(List<AdrTrafficSignRawCandidate> output)
        {
            var skip = new HashSet<long>();
            for (int travelIndex = 0; travelIndex <= 1; travelIndex++)
            {
                var travel = travelIndex == 0
                    ? AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain
                    : AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AgainstChain;

                var row = new List<ProvisionalEmit>();
                for (int i = 0; i < s_provisionals.Count; i++)
                {
                    if (s_provisionals[i].Travel == travel && s_provisionals[i].IsStaggerEligible)
                    {
                        row.Add(s_provisionals[i]);
                    }
                }

                row.Sort(static (a, b) => a.ChainMeter.CompareTo(b.ChainMeter));
                for (int i = 0; i < row.Count - 1; i++)
                {
                    var a = row[i];
                    var b = row[i + 1];
                    float delta = b.ChainMeter - a.ChainMeter;
                    if (delta >= AdrTrafficSignDetectorTunables.StaggeredJunctionMaxMeters)
                    {
                        continue;
                    }

                    MbstWarningSignCode? stagger = ResolveA11Pair(a.Code, b.Code);
                    if (stagger == null)
                    {
                        continue;
                    }
                    long keyA = ApproachKey(a.Node, a.Travel);
                    long keyB = ApproachKey(b.Node, b.Travel);
                    skip.Add(keyA);
                    skip.Add(keyB);
                    TryEmit(output, a.Node, a.ApproachEdge, a.ChainMeter, stagger.Value, a.Travel);
                }
            }

            for (int i = 0; i < s_provisionals.Count; i++)
            {
                var p = s_provisionals[i];
                if (skip.Contains(ApproachKey(p.Node, p.Travel)))
                {
                    continue;
                }

                TryEmit(output, p.Node, p.ApproachEdge, p.ChainMeter, p.Code, p.Travel);
            }
        }

        private static long ApproachKey(Entity node, AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection travel)
            => ((long)node.Index << 32) | (uint)(int)travel;

        private static void TryEmit(
            List<AdrTrafficSignRawCandidate> output,
            Entity node,
            Entity approachEdge,
            float chainMeter,
            MbstWarningSignCode code,
            AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection travel)
        {
            long key = ApproachKey(node, travel);
            if (!s_seenApproach.Add(key))
            {
                return;
            }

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

        private static bool TryResolveApproachEdge(
            EntityManager entityManager,
            in AdrTrafficSignWalkContext walk,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            in AdrAggregateMarkerChainUtil.ChainNodeTopology topo,
            Entity node,
            AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection travel,
            out Entity approachEdge,
            out float2 uIn)
        {
            approachEdge = Entity.Null;
            uIn = default;
            approachEdge = travel == AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain
                ? topo.UpstreamMemberEdge
                : topo.DownstreamMemberEdge;
            if (approachEdge == Entity.Null)
            {
                return false;
            }

            if (topo.UpstreamMemberEdge != Entity.Null
                && topo.DownstreamMemberEdge != Entity.Null
                && !AdrTrafficSignChainRunUtil.TryGetOrientedAdjacentSegmentIndicesAtNode(
                    entityManager,
                    segments,
                    topo.UpstreamMemberEdge,
                    topo.DownstreamMemberEdge,
                    node,
                    out _,
                    out _))
            {
                return false;
            }

            if (!TryFindMemberSegmentForApproachEdge(segments, approachEdge, topo.JunctionChainMeters, out var segment))
            {
                return false;
            }

            if (!AdrTrafficSignChainGeometryUtil.TryGetApproachUnitIntoNodeForTravel(
                    entityManager,
                    approachEdge,
                    node,
                    segment,
                    travel,
                    out uIn))
            {
                return false;
            }

            Entity edgeForGate = approachEdge;
            bool plusChainIsStartToEnd = !segment.IsReversedOnChain;
            bool travelAlongPlus = travel == AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain;
            if (!AdrAggregateMarkerChainUtil.PlacementEdgeSupportsChainTravel(
                    entityManager,
                    edgeForGate,
                    travelAlongPlus,
                    plusChainIsStartToEnd))
            {
                return false;
            }

            if (!AdrTrafficSignChainGeometryUtil.IsMemberEdge(walk, approachEdge))
            {
                return false;
            }

            if (!AdrTrafficSignChainRunUtil.TryGetConnectivityRunIndexAtGlobalChain(
                    segments,
                    topo.JunctionChainMeters,
                    out int junctionRun)
                || segment.ContiguousRunIndex != junctionRun)
            {
                return false;
            }

            return true;
        }

        private static bool TryFindMemberSegmentForApproachEdge(
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            Entity approachEdge,
            float junctionChainMeters,
            out AdrTrafficSignMemberSegment segment)
        {
            segment = default;
            for (int i = 0; i < segments.Count; i++)
            {
                if (segments[i].Edge == approachEdge)
                {
                    segment = segments[i];
                    return true;
                }
            }

            int segIndex = AdrTrafficSignChainGeometryUtil.FindMemberSegmentIndexAtChain(segments, junctionChainMeters);
            if (segIndex < 0)
            {
                return false;
            }

            segment = segments[segIndex];
            return true;
        }

        private static void TryEmitCase0aFlags(
            EntityManager entityManager,
            Entity node,
            Entity approachEdge,
            float chainMeter,
            AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection travel,
            List<AdrTrafficSignRawCandidate> output)
        {
            if (entityManager.HasComponent<Roundabout>(node))
            {
                EmitNodeSign(output, node, approachEdge, chainMeter, MbstWarningSignCode.A12_Rotatoria, travel);
            }

            if (TryEmitTrafficLights(entityManager, node))
            {
                EmitNodeSign(output, node, approachEdge, chainMeter, MbstWarningSignCode.A14_Semaforo, travel);
            }

            if (TryEmitStopAhead(entityManager, node, approachEdge))
            {
                EmitNodeSign(output, node, approachEdge, chainMeter, MbstWarningSignCode.A15_ParadaObrigatoriaAdiante, travel);
            }
        }

        /// <summary>
        /// Doc 26 Cases 2–4 at a same-kind junction for one approach.
        /// Three road legs: Bezier azimuths → <see cref="ResolveCase2PlateFromNodeAzimuths"/> (Case 2a/2b).
        /// </summary>
        private static bool TryClassifyTopologyForApproach(
            EntityManager entityManager,
            Entity node,
            DynamicBuffer<ConnectedEdge> connections,
            Entity approachEdge,
            float2 uIn,
            int sameKindLegCount,
            AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection travel,
            float chainMeter,
            out MbstWarningSignCode code,
            out float sideSign)
        {
            code = MbstWarningSignCode.None;
            sideSign = 0f;

            if (entityManager.HasComponent<Roundabout>(node))
            {
                return false;
            }

            if (sameKindLegCount == 4)
            {
                code = MbstWarningSignCode.A6a_CruzamentoVias;
                return true;
            }

            if (sameKindLegCount >= 5)
            {
                code = MbstWarningSignCode.A6b_CruzamentoComplexo;
                return true;
            }

            if (sameKindLegCount != 3)
            {
                return false;
            }

            if (!AdrTrafficSignChainGeometryUtil.TryGetDoc26DepartingBezierAzimuthDegrees(
                    entityManager,
                    approachEdge,
                    node,
                    out float currentAzimuthDeg)
                || !TryGetOtherRoadBezierAzimuths(
                    entityManager,
                    node,
                    connections,
                    approachEdge,
                    out float segment1AzimuthDeg,
                    out float segment2AzimuthDeg))
            {
                return false;
            }

            AdrDoc26Case2PlateCode plate = ResolveCase2PlateFromNodeAzimuths(
                currentAzimuthDeg,
                segment1AzimuthDeg,
                segment2AzimuthDeg,
                node,
                approachEdge);
            code = ToWarningSignCode(plate);
            if (code == MbstWarningSignCode.None)
            {
                code = MbstWarningSignCode.A9_BifurcacaoY;
            }


            return true;
        }

        private static bool TryGetOtherRoadBezierAzimuths(
            EntityManager entityManager,
            Entity node,
            DynamicBuffer<ConnectedEdge> connections,
            Entity approachEdge,
            out float segment1AzimuthDeg,
            out float segment2AzimuthDeg)
        {
            segment1AzimuthDeg = 0f;
            segment2AzimuthDeg = 0f;
            int found = 0;
            for (int i = 0; i < connections.Length; i++)
            {
                Entity edge = connections[i].m_Edge;
                if (edge == Entity.Null
                    || edge == approachEdge
                    || !AdrNetKindUtil.IsRoadEdge(entityManager, edge))
                {
                    continue;
                }

                if (!AdrTrafficSignChainGeometryUtil.TryGetDoc26DepartingBezierAzimuthDegrees(
                        entityManager,
                        edge,
                        node,
                        out float azimuthDeg))
                {
                    continue;
                }

                if (found == 0)
                {
                    segment1AzimuthDeg = azimuthDeg;
                }
                else if (found == 1)
                {
                    segment2AzimuthDeg = azimuthDeg;
                }
                else
                {
                    return false;
                }

                found++;
            }

            return found == 2;
        }

        private static bool TryEmitTrafficLights(EntityManager entityManager, Entity node)
        {
            if (!entityManager.HasComponent<TrafficLights>(node))
            {
                return false;
            }

            if (entityManager.TryGetComponent(node, out TrafficLights lights)
                && (lights.m_Flags & TrafficLightFlags.LevelCrossing) != 0)
            {
                return false;
            }

            return true;
        }

        private static bool TryEmitStopAhead(EntityManager entityManager, Entity node, Entity approachEdge)
        {
            if (entityManager.HasComponent<TrafficLights>(node))
            {
                return false;
            }

            return EdgeApproachHasStop(entityManager, approachEdge);
        }

        /// <summary>
        /// Doc 26 Case 2 — classifies a 3-leg road node for one approach (Cases 2a and 2b).
        /// </summary>
        /// <remarks>
        /// <para>
        /// Azimuths come from <c>nodeXZ.GetAngleToPoint(controlXZ)</c>
        /// (<see cref="Belzont.Utils.FloatNExtensions.GetAngleToPoint"/>) on each leg —
        /// see <see cref="AdrTrafficSignChainGeometryUtil.TryGetDoc26DepartingBezierAzimuthDegrees"/>.
        /// </para>
        /// <para>
        /// Rotates the frame so the approach sits at doc azimuth 180°, then:
        /// (1) both other legs nearly collinear with the approach → <see cref="AdrDoc26Case2PlateCode.A9_BifurcacaoY"/>;
        /// (2) one leg collinear with approach → α table on the other leg (<see cref="AdrDoc26Case2PlateCode.A7a_ViaLateralEsquerda"/> … <see cref="AdrDoc26Case2PlateCode.A10a_EntroncamentoObliquoEsquerda"/>);
        /// (3) the two other legs form the through line → stem uses <see cref="AdrDoc26Case2PlateCode.A8_IntersecaoT"/> or A-13 by side;
        /// (4) otherwise Y → A-9.
        /// Collinearity uses <see cref="AdrTrafficSignDetectorTunables.Case2StraightAlignmentDeg"/> (<c>|α| &gt; 180° − θ</c>).
        /// </para>
        /// <paramref name="refNode"/> / <paramref name="refSegment"/> are for DEBUG logging only.
        /// </remarks>
        public static AdrDoc26Case2PlateCode ResolveCase2PlateFromNodeAzimuths(
            float currentSegmentAngleFromNodeDeg,
            float segment1AngleFromNodeDeg,
            float segment2AngleFromNodeDeg,
            Entity refNode,
            Entity refSegment)
        {
            float straightThreshold = 180f - AdrTrafficSignDetectorTunables.Case2StraightAlignmentDeg;
            float normalizationFactor = 540f - currentSegmentAngleFromNodeDeg;

            const float inboundAngle = 180f;
            float outboundAngle1 = (segment1AngleFromNodeDeg + normalizationFactor) % 360f;
            float outboundAngle2 = (segment2AngleFromNodeDeg + normalizationFactor) % 360f;

            float α1 = outboundAngle1 - inboundAngle;
            float α2 = outboundAngle2 - inboundAngle;

            AdrDoc26Case2PlateCode PlateFromBranchAngle(float α)
            {
#if DEBUG && ADR_DEBUG_SIGNDIST
                LogUtils.DoInfoLog(
                    $"ResolveCase2PlateFromNodeAzimuths NODE {refNode} from EDGE {refSegment}: "
                    + $"α1={α1}; α2={α2}; α3={outboundAngle1 - outboundAngle2}; branch α={α}");
#endif
                return α switch
                {
                    < -105 => AdrDoc26Case2PlateCode.A10b_EntroncamentoObliquoDireita,
                    < -75 => AdrDoc26Case2PlateCode.A7b_ViaLateralDireita,
                    < 0 => AdrDoc26Case2PlateCode.A13b_ConfluenciaDireita,
                    < 75 => AdrDoc26Case2PlateCode.A13a_ConfluenciaEsquerda,
                    < 105 => AdrDoc26Case2PlateCode.A7a_ViaLateralEsquerda,
                    _ => AdrDoc26Case2PlateCode.A10a_EntroncamentoObliquoEsquerda,
                };
            }

            if (math.abs(α1) > straightThreshold && math.abs(α2) > straightThreshold)
            {
#if DEBUG && ADR_DEBUG_SIGNDIST
                LogUtils.DoInfoLog(
                    $"ResolveCase2PlateFromNodeAzimuths NODE {refNode} from EDGE {refSegment}: "
                    + $"α1={α1}; α2={α2}; α3={outboundAngle1 - outboundAngle2}; Y");
#endif
                return AdrDoc26Case2PlateCode.A9_BifurcacaoY;
            }

            if (math.abs(α1) > straightThreshold)
            {
                return PlateFromBranchAngle(α2);
            }

            if (math.abs(α2) > straightThreshold)
            {
                return PlateFromBranchAngle(α1);
            }

            float α3 = outboundAngle1 - outboundAngle2;
            if (math.abs(α3) > straightThreshold)
            {
                float negativeSide = math.min(outboundAngle1, outboundAngle2);
#if DEBUG && ADR_DEBUG_SIGNDIST
                LogUtils.DoInfoLog(
                    $"ResolveCase2PlateFromNodeAzimuths NODE {refNode} from EDGE {refSegment}: "
                    + $"α1={α1}; α2={α2}; α3={outboundAngle1 - outboundAngle2}; negativeSide={negativeSide}");
#endif
                return negativeSide switch
                {
                    < 60 => AdrDoc26Case2PlateCode.A13b_ConfluenciaDireita,
                    < 120 => AdrDoc26Case2PlateCode.A8_IntersecaoT,
                    _ => AdrDoc26Case2PlateCode.A13a_ConfluenciaEsquerda,
                };
            }

            return AdrDoc26Case2PlateCode.A9_BifurcacaoY;
        }

        public static MbstWarningSignCode ToWarningSignCode(AdrDoc26Case2PlateCode plate)
            => plate switch
            {
                AdrDoc26Case2PlateCode.A10b_EntroncamentoObliquoDireita => MbstWarningSignCode.A10b_EntroncamentoObliquoDireita,
                AdrDoc26Case2PlateCode.A7b_ViaLateralDireita => MbstWarningSignCode.A7b_ViaLateralDireita,
                AdrDoc26Case2PlateCode.A13b_ConfluenciaDireita => MbstWarningSignCode.A13b_ConfluenciaDireita,
                AdrDoc26Case2PlateCode.A13a_ConfluenciaEsquerda => MbstWarningSignCode.A13a_ConfluenciaEsquerda,
                AdrDoc26Case2PlateCode.A7a_ViaLateralEsquerda => MbstWarningSignCode.A7a_ViaLateralEsquerda,
                AdrDoc26Case2PlateCode.A10a_EntroncamentoObliquoEsquerda => MbstWarningSignCode.A10a_EntroncamentoObliquoEsquerda,
                AdrDoc26Case2PlateCode.A8_IntersecaoT => MbstWarningSignCode.A8_IntersecaoT,
                AdrDoc26Case2PlateCode.A9_BifurcacaoY => MbstWarningSignCode.A9_BifurcacaoY,
                _ => MbstWarningSignCode.None,
            };

        private static MbstWarningSignCode? ResolveA11Pair(MbstWarningSignCode first, MbstWarningSignCode second)
        {
            if (first == MbstWarningSignCode.A7a_ViaLateralEsquerda && second == MbstWarningSignCode.A7b_ViaLateralDireita)
            {
                return MbstWarningSignCode.A11a_JuncoesSucessivasEsquerdaPrimeiro;
            }

            if (first == MbstWarningSignCode.A7b_ViaLateralDireita && second == MbstWarningSignCode.A7a_ViaLateralEsquerda)
            {
                return MbstWarningSignCode.A11b_JuncoesSucessivasDireitaPrimeiro;
            }

            if (first == MbstWarningSignCode.A7a_ViaLateralEsquerda && second == MbstWarningSignCode.A7a_ViaLateralEsquerda)
            {
                return MbstWarningSignCode.A11c_JuncoesSucessivasEsquerda;
            }

            if (first == MbstWarningSignCode.A7b_ViaLateralDireita && second == MbstWarningSignCode.A7b_ViaLateralDireita)
            {
                return MbstWarningSignCode.A11d_JuncoesSucessivasDireita;
            }

            return null;
        }

        private static void EmitNodeSign(
            List<AdrTrafficSignRawCandidate> output,
            Entity node,
            Entity approachEdge,
            float chainMeter,
            MbstWarningSignCode code,
            AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection travel)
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

        private static bool EdgeApproachHasStop(EntityManager entityManager, Entity edge)
        {
            if (edge == Entity.Null)
            {
                return false;
            }

            if (!entityManager.TryGetBuffer(edge, true, out DynamicBuffer<NetSubLane> subLanes))
            {
                return false;
            }

            for (int i = 0; i < subLanes.Length; i++)
            {
                Entity laneEntity = subLanes[i].m_SubLane;
                if (entityManager.TryGetComponent(laneEntity, out NetCarLane carLane)
                    && (carLane.m_Flags & CarLaneFlags.Stop) != 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static void CollectCase1OnSegments(
            EntityManager entityManager,
            in AdrTrafficSignWalkContext walk,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            List<AdrTrafficSignRawCandidate> output)
        {
            for (int i = 0; i < segments.Count; i++)
            {
                QueueGradeEpisode(entityManager, segments[i]);
            }

            for (int i = 1; i < segments.Count; i++)
            {
                TryEmitCase1aLaneChange(entityManager, segments[i - 1], segments[i], output);
                TryEmitNarrowBridge(entityManager, segments[i - 1], segments[i], output);
            }
        }

        private static bool GradesShareCoalesceSign(float gradeA, float gradeB)
            => gradeA >= AdrTrafficSignDetectorTunables.GradeSteepPercent
                ? gradeB >= AdrTrafficSignDetectorTunables.GradeSteepPercent
                : gradeB <= -AdrTrafficSignDetectorTunables.GradeSteepPercent;

        private static void QueueGradeEpisode(EntityManager entityManager, in AdrTrafficSignMemberSegment segment)
        {
            if (!TryReadGradePercent(entityManager, segment, out float grade))
            {
                return;
            }

            if (math.abs(grade) < AdrTrafficSignDetectorTunables.GradeSteepPercent)
            {
                return;
            }

            s_gradeEpisodes.Add(new GradeEpisode(
                segment.Edge,
                segment.ChainStartMeters,
                segment.ChainEndMeters,
                grade));
        }

        private static void CoalesceGradeEpisodes(
            EntityManager entityManager,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            List<AdrTrafficSignRawCandidate> output)
        {
            if (s_gradeEpisodes.Count == 0)
            {
                return;
            }

            s_gradeEpisodes.Sort(static (a, b) => a.ChainStart.CompareTo(b.ChainStart));
            int i = 0;
            while (i < s_gradeEpisodes.Count)
            {
                var start = s_gradeEpisodes[i];
                float endChain = start.ChainEnd;
                int j = i + 1;
                while (j < s_gradeEpisodes.Count
                       && GradesShareCoalesceSign(
                            start.OrientedGradePercent,
                            s_gradeEpisodes[j].OrientedGradePercent)
                       && s_gradeEpisodes[j].ChainStart - endChain
                            < AdrTrafficSignDetectorTunables.GradeChainGapMeters)
                {
                    endChain = s_gradeEpisodes[j].ChainEnd;
                    j++;
                }

                if (TryFindMemberSegmentForEdge(segments, start.Edge, out var segment))
                {
                    float steep = AdrTrafficSignDetectorTunables.GradeSteepPercent;
                    float orientedGrade = start.OrientedGradePercent;
                    float orientedLow = start.ChainStart;
                    float orientedHigh = endChain;
                    AdrTrafficSignChainGeometryUtil.ForEachSignableChainTravel(
                        entityManager,
                        segment,
                        travel =>
                        {
                            float travelGrade = travel
                                == AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain
                                ? orientedGrade
                                : -orientedGrade;
                            MbstWarningSignCode code;
                            if (travelGrade >= steep)
                            {
                                code = MbstWarningSignCode.A20b_AcliveAcentuado;
                            }
                            else if (travelGrade <= -steep)
                            {
                                code = MbstWarningSignCode.A20a_DecliveAcentuado;
                            }
                            else
                            {
                                return;
                            }

                            AdrTrafficSignChainGeometryUtil.BuildOrientedChainSpanConditionForTravel(
                                orientedLow,
                                orientedHigh,
                                travel,
                                out float conditionStart,
                                out float conditionEnd);
                            if (!AdrTrafficSignChainGeometryUtil.TryGetCurvePosAtGlobalChainOnWalk(
                                    segments,
                                    conditionStart,
                                    out Entity anchorEdge,
                                    out float curvePos))
                            {
                                anchorEdge = start.Edge;
                                curvePos = 0f;
                            }

                            output.Add(AdrTrafficSignRawCandidate.AtChainSpan(
                                code,
                                TrafficSignAnchorKind.EdgeCurve,
                                anchorEdge,
                                curvePos,
                                conditionStart,
                                conditionEnd,
                                travel));
                        });
                }

                i = j;
            }
        }

        private static bool TryFindMemberSegmentForEdge(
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

        private static bool TryReadGradePercent(
            EntityManager entityManager,
            in AdrTrafficSignMemberSegment segment,
            out float gradePercent)
            => AdrTrafficSignChainGeometryUtil.TryReadChainOrientedGradePercent(entityManager, segment, out gradePercent);

        private static void TryEmitCase1aLaneChange(
            EntityManager entityManager,
            in AdrTrafficSignMemberSegment prev,
            in AdrTrafficSignMemberSegment next,
            List<AdrTrafficSignRawCandidate> output)
        {
            if (!AdrTrafficSignChainGeometryUtil.TryGetJunctionBetweenSegments(entityManager, prev, next, out Entity junction)
                || !AdrTrafficSignChainGeometryUtil.IsDoc26Case1MemberJoint(
                    entityManager,
                    junction,
                    prev.Edge,
                    next.Edge))
            {
                return;
            }

            TryEmitCase1JointPasses(
                entityManager,
                prev,
                next,
                static (em, j, p, n, travel) => AdrTrafficSignDoc26Cases1LaneUtil.TryResolveCase1abPlate(
                    em,
                    j,
                    p.Edge,
                    n.Edge,
                    p.IsReversedOnChain,
                    n.IsReversedOnChain,
                    travel),
                output);
        }

        private static void TryEmitNarrowBridge(
            EntityManager entityManager,
            in AdrTrafficSignMemberSegment prev,
            in AdrTrafficSignMemberSegment next,
            List<AdrTrafficSignRawCandidate> output)
        {
            if (!AdrTrafficSignChainGeometryUtil.TryGetJunctionBetweenSegments(entityManager, prev, next, out Entity junction)
                || !AdrTrafficSignChainGeometryUtil.IsDoc26Case1MemberJoint(
                    entityManager,
                    junction,
                    prev.Edge,
                    next.Edge))
            {
                return;
            }

            if (!IsGroundSegmentAtJointApproach(entityManager, prev)
                || !IsElevatedOrBridgeSegmentAtJointDeparture(entityManager, next))
            {
                return;
            }

            if (!AdrTrafficSignChainGeometryUtil.TryGetCompositionHalfWidth(entityManager, prev.Edge, out float groundHalfWidth)
                || !AdrTrafficSignChainGeometryUtil.TryGetCompositionHalfWidth(entityManager, next.Edge, out float bridgeHalfWidth)
                || bridgeHalfWidth >= groundHalfWidth)
            {
                return;
            }

            TryEmitCase1JointPasses(
                entityManager,
                prev,
                next,
                static (_, _, _, _, travel) => travel
                    == AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain
                    ? [MbstWarningSignCode.A22_Ponte]
                    : null,
                output);
        }

        /// <summary>Case 1g — ground approach on <paramref name="upstream"/> at the shared joint (chain end).</summary>
        private static bool IsGroundSegmentAtJointApproach(
            EntityManager entityManager,
            in AdrTrafficSignMemberSegment upstream)
        {
            if (AdrTrafficSignChainGeometryUtil.EdgeCompositionHasElevatedDeck(entityManager, upstream.Edge)
                || AdrTrafficSignChainGeometryUtil.EdgeCompositionIsTunnel(entityManager, upstream.Edge))
            {
                return false;
            }

            if (!AdrTrafficSignChainGeometryUtil.TryGetEdgeDeckOffsetAtChainEnd(entityManager, upstream, out float deckOffset))
            {
                return false;
            }

            return deckOffset < AdrTrafficSignDetectorTunables.ElevationBridgeMin;
        }

        /// <summary>Case 1g — elevated/bridge departure on <paramref name="downstream"/> at the shared joint (chain start).</summary>
        private static bool IsElevatedOrBridgeSegmentAtJointDeparture(
            EntityManager entityManager,
            in AdrTrafficSignMemberSegment downstream)
        {
            if (AdrTrafficSignChainGeometryUtil.EdgeCompositionHasElevatedDeck(entityManager, downstream.Edge))
            {
                return true;
            }

            if (AdrTrafficSignChainGeometryUtil.TryGetEdgeDeckOffsetAtChainStart(entityManager, downstream, out float deckOffset)
                && deckOffset >= AdrTrafficSignDetectorTunables.ElevationBridgeMin)
            {
                return true;
            }

            return false;
        }

        private delegate MbstWarningSignCode?[] Case1JointPlateResolver(
            EntityManager entityManager,
            Entity junction,
            AdrTrafficSignMemberSegment prev,
            AdrTrafficSignMemberSegment next,
            AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection travel);

        /// <summary>Doc 26 §143 — one detect/emission per signable chain travel at a member joint.</summary>
        private static void TryEmitCase1JointPasses(
            EntityManager entityManager,
            in AdrTrafficSignMemberSegment prev,
            in AdrTrafficSignMemberSegment next,
            Case1JointPlateResolver resolvePlate,
            List<AdrTrafficSignRawCandidate> output)
        {
            if (!AdrTrafficSignChainGeometryUtil.TryGetJunctionBetweenSegments(entityManager, prev, next, out Entity junction))
            {
                return;
            }

            bool plusPrev = !prev.IsReversedOnChain;
            bool plusNext = !next.IsReversedOnChain;

            if (AdrAggregateMarkerChainUtil.PlacementEdgeSupportsChainTravel(
                    entityManager,
                    prev.Edge,
                    travelAlongPlusChain: true,
                    plusPrev))
            {
                if (resolvePlate(entityManager, junction, prev, next, AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain)
                    is { } alongCode)
                {
                    foreach (var i in alongCode)
                    {
                        if (i is MbstWarningSignCode j)
                            EmitEdgeAtJointForTravel(junction, prev, next, j, AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain, output);
                    }
                }
            }

            if (AdrAggregateMarkerChainUtil.PlacementEdgeSupportsChainTravel(
                    entityManager,
                    next.Edge,
                    travelAlongPlusChain: false,
                    plusNext))
            {
                if (resolvePlate(entityManager, junction, prev, next, AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AgainstChain)
                    is { } againstCode)
                {
                    foreach (var i in againstCode)
                        if (i is MbstWarningSignCode j)
                            EmitEdgeAtJointForTravel(junction, prev, next, j, AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AgainstChain, output);
                }
            }
        }

        /// <summary>
        /// Same advisory contract as Case 2 <see cref="EmitNodeSign"/>: oriented junction chain meter + approach member edge.
        /// </summary>
        private static void EmitEdgeAtJointForTravel(
            Entity junction,
            in AdrTrafficSignMemberSegment prev,
            in AdrTrafficSignMemberSegment next,
            MbstWarningSignCode code,
            AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection travel,
            List<AdrTrafficSignRawCandidate> output)
        {
            float junctionChain = prev.ChainEndMeters;
            if (math.abs(junctionChain - next.ChainStartMeters) > 0.1f)
            {
                junctionChain = (prev.ChainEndMeters + next.ChainStartMeters) * 0.5f;
            }

            Entity approachEdge = travel == AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain
                ? prev.Edge
                : next.Edge;
            EmitNodeSign(output, junction, approachEdge, junctionChain, code, travel);
        }

        /// <summary>
        /// Case 0a A-32b — at each walk node, any incident member edge with a marked crosswalk on its node composition.
        /// </summary>
        private static void CollectCrosswalksAtAggregateNodes(
            EntityManager entityManager,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            HashSet<Entity> junctionNodes,
            List<AdrTrafficSignRawCandidate> output)
        {
            foreach (Entity node in junctionNodes)
            {
                if (node == Entity.Null
                    || !AdrTrafficSignChainGeometryUtil.AnyAggregateMemberHasMarkedCrosswalkAtNode(
                        entityManager,
                        node,
                        segments))
                {
                    continue;
                }

                for (int i = 0; i < segments.Count; i++)
                {
                    var segment = segments[i];
                    if (!AdrTrafficSignChainGeometryUtil.MemberSegmentTouchesNode(entityManager, segment, node)
                        || !AdrTrafficSignChainGeometryUtil.TryGetChainMeterAtNodeOnMember(
                            entityManager,
                            segment,
                            node,
                            out float chainMeter))
                    {
                        continue;
                    }

                    AdrTrafficSignChainGeometryUtil.ForEachSignableChainTravel(
                        entityManager,
                        segment,
                        travel =>
                        {
                            if (!AdrTrafficSignChainGeometryUtil.ChainTravelApproachesNodeOnMember(
                                    entityManager,
                                    segment,
                                    node,
                                    travel))
                            {
                                return;
                            }

                            EmitNodeSign(
                                output,
                                node,
                                segment.Edge,
                                chainMeter,
                                MbstWarningSignCode.A32b_PassagemPedestres,
                                travel);
                        });
                }
            }
        }

        private static void CollectDeadEndsOnWalk(
            EntityManager entityManager,
            in AdrTrafficSignWalkContext walk,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            List<AdrTrafficSignRawCandidate> output)
        {
            if (segments.Count == 0)
            {
                return;
            }

            AdrNetKind aggregateKind = AdrNetKind.None;
            Entity refEdge = walk.Elements.Length > 0 ? walk.Elements[0].m_Edge : segments[0].Edge;
            AdrNetKindUtil.TryResolveOwnerKind(entityManager, walk.Aggregate, refEdge, out aggregateKind);

            TryDeadEndAtOrientedWalkTerminus(
                entityManager,
                segments,
                segments[0],
                atOrientedLow: true,
                aggregateKind,
                output);
            TryDeadEndAtOrientedWalkTerminus(
                entityManager,
                segments,
                segments[segments.Count - 1],
                atOrientedLow: false,
                aggregateKind,
                output);
        }

        /// <summary>
        /// Case 0b — oriented walk low: approached on <see cref="ChainTravelDirection.AgainstChain"/>; high: <see cref="ChainTravelDirection.AlongChain"/>.
        /// </summary>
        private static void TryDeadEndAtOrientedWalkTerminus(
            EntityManager entityManager,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            in AdrTrafficSignMemberSegment segment,
            bool atOrientedLow,
            AdrNetKind aggregateKind,
            List<AdrTrafficSignRawCandidate> output)
        {
            Entity node = Entity.Null;
            if (atOrientedLow)
            {
                if (!AdrTrafficSignChainGeometryUtil.TryGetChainStartNode(entityManager, segment, out node))
                {
                    return;
                }
            }
            else if (!AdrTrafficSignChainGeometryUtil.TryGetChainEndNode(entityManager, segment, out node))
            {
                return;
            }

            if (node == Entity.Null || !IsDeadEndNode(entityManager, node))
            {
                return;
            }

            float terminusChain = atOrientedLow ? segment.ChainStartMeters : segment.ChainEndMeters;
            var approachingTravel = atOrientedLow
                ? AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AgainstChain
                : AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain;
            if (!TryResolveDeadEndPlacementAfterLastCrossing(
                    entityManager,
                    segments,
                    terminusChain,
                    atOrientedLow,
                    aggregateKind,
                    out float placementChain,
                    out Entity approachEdge))
            {
                return;
            }

            AdrTrafficSignChainGeometryUtil.ForEachSignableChainTravel(
                entityManager,
                segment,
                travel =>
                {
                    if (travel != approachingTravel)
                    {
                        return;
                    }

                    var raw = AdrTrafficSignRawCandidate.AtChainPoint(
                        MbstWarningSignCode.A45_SemSaida,
                        TrafficSignAnchorKind.Node,
                        node,
                        0f,
                        terminusChain,
                        travel);
                    raw.ApproachMemberEdge = approachEdge;
                    // Case 0b: exact placement at segment start after last crosswalk (spacing post-process only).
                    raw.PlacementMinChainMeter = placementChain;
                    output.Add(raw);
                });
        }

        /// <summary>
        /// Case 0b — oriented walk start, or chain start of the member segment immediately after the last
        /// qualifying crossing (marked crosswalk at a 3+ same-kind junction) before the dead end.
        /// </summary>
        private static bool TryResolveDeadEndPlacementAfterLastCrossing(
            EntityManager entityManager,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            float terminusChain,
            bool terminusAtOrientedLow,
            AdrNetKind aggregateKind,
            out float placementChain,
            out Entity approachEdge)
        {
            placementChain = 0f;
            approachEdge = Entity.Null;
            if (segments.Count == 0)
            {
                return false;
            }

            // No qualifying crossing → oriented chain start for the approaching travel.
            // AlongChain (high terminus): walk low. AgainstChain (low terminus): walk high.
            // PlacementMin may be 0 — post-process must not treat that as "unset advisory".
            if (!terminusAtOrientedLow)
            {
                placementChain = segments[0].ChainStartMeters;
                approachEdge = segments[0].Edge;
            }
            else
            {
                var last = segments[segments.Count - 1];
                placementChain = last.ChainEndMeters;
                approachEdge = last.Edge;
            }

            const float jointSlack = 0.02f;
            if (!terminusAtOrientedLow)
            {
                float lastCrossing = -1f;
                for (int i = 0; i + 1 < segments.Count; i++)
                {
                    if (!AdrTrafficSignChainGeometryUtil.TryGetChainEndNode(
                            entityManager,
                            segments[i],
                            out Entity node))
                    {
                        continue;
                    }

                    float crossingChain = segments[i].ChainEndMeters;
                    if (crossingChain >= terminusChain - jointSlack
                        || !AdrTrafficSignChainGeometryUtil.QualifiesDeadEndCrossingNode(
                            entityManager,
                            node,
                            segments,
                            aggregateKind))
                    {
                        continue;
                    }

                    if (crossingChain > lastCrossing + 0.001f)
                    {
                        lastCrossing = crossingChain;
                        // Enter next member at its chain start (joint = crossing meter).
                        placementChain = segments[i + 1].ChainStartMeters;
                        approachEdge = segments[i + 1].Edge;
                    }
                }
            }
            else
            {
                float lastCrossing = float.MaxValue;
                for (int i = segments.Count - 1; i >= 1; i--)
                {
                    if (!AdrTrafficSignChainGeometryUtil.TryGetChainStartNode(
                            entityManager,
                            segments[i],
                            out Entity node))
                    {
                        continue;
                    }

                    float crossingChain = segments[i].ChainStartMeters;
                    if (crossingChain <= terminusChain + jointSlack
                        || !AdrTrafficSignChainGeometryUtil.QualifiesDeadEndCrossingNode(
                            entityManager,
                            node,
                            segments,
                            aggregateKind))
                    {
                        continue;
                    }

                    if (crossingChain < lastCrossing - 0.001f)
                    {
                        lastCrossing = crossingChain;
                        // AgainstChain: enter previous member at its chain end (joint = crossing meter).
                        placementChain = segments[i - 1].ChainEndMeters;
                        approachEdge = segments[i - 1].Edge;
                    }
                }
            }

            return approachEdge != Entity.Null;
        }

        private static Entity GetNode(EntityManager entityManager, Entity edge, bool atEnd)
        {
            if (!entityManager.TryGetComponent(edge, out Edge netEdge))
            {
                return Entity.Null;
            }

            return atEnd ? netEdge.m_End : netEdge.m_Start;
        }

        private static bool IsDeadEndNode(EntityManager entityManager, Entity node)
        {           
            // Map-border / highway exit nodes look like 1-leg stubs but are not cul-de-sacs.
            if (entityManager.HasComponent<Game.Net.OutsideConnection>(node))
            {
                return false;
            }

            if (!entityManager.TryGetBuffer(node, true, out DynamicBuffer<ConnectedEdge> connections))
            {
                return false;
            }

            int roadLegs = 0;
            for (int i = 0; i < connections.Length; i++)
            {
                if (AdrNetKindUtil.IsRoadEdge(entityManager, connections[i].m_Edge))
                {
                    roadLegs++;
                }
            }

            return roadLegs <= 1;
        }

        /// <summary>
        /// Case 5 entry gate — any two of Road / Train / Tram at the node.
        /// Tram-on-road (SubLane with <see cref="TrackTypes.Tram"/>) counts as Tram presence so A-16
        /// nodes are not skipped when every edge still classifies as <see cref="AdrNetKind.Road"/>.
        /// </summary>
        private static bool IsMixedKindJunction(EntityManager entityManager, DynamicBuffer<ConnectedEdge> connections)
            => AdrTrafficSignDoc26Case5Util.IsMixedKindJunction(entityManager, connections);

    }
}