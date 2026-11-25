using Colossal.Entities;
using Colossal.Mathematics;
using Game.Net;
using Game.Prefabs;
using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;

namespace BelzontAdr
{
    /// <summary>Profile / elevation detectors (RefsLibrary doc 19).</summary>
    public static class AdrTrafficSignProfileUtil
    {
        public static void CollectRawCandidates(
            EntityManager entityManager,
            in AdrTrafficSignWalkContext walk,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            List<AdrTrafficSignRawCandidate> output)
        {
            for (int i = 0; i < segments.Count; i++)
            {
                TrySteepGrade(entityManager, segments[i], output);
                TryBridge(entityManager, segments[i], output);
                TryMedianTransitions(entityManager, segments, i, output);
            }

            for (int i = 1; i < segments.Count; i++)
            {
                TryNarrowing(entityManager, segments[i - 1], segments[i], output);
                TryOneWayToTwoWay(entityManager, segments[i - 1], segments[i], output);
            }
        }

        private static void TrySteepGrade(
            EntityManager entityManager,
            in AdrTrafficSignMemberSegment segment,
            List<AdrTrafficSignRawCandidate> output)
        {
            if (!TryReadGradePercent(entityManager, segment.Edge, segment.LengthMeters, out float grade))
            {
                return;
            }

            if (grade >= AdrTrafficSignDetectorTunables.GradeSteepPercent)
            {
                EmitEdge(entityManager, segment, CtbWarningSignCode.A20b_AcliveAcentuado, output);
            }
            else if (grade <= -AdrTrafficSignDetectorTunables.GradeSteepPercent)
            {
                EmitEdge(entityManager, segment, CtbWarningSignCode.A20a_DecliveAcentuado, output);
            }
        }

        private static bool TryReadGradePercent(
            EntityManager entityManager,
            Entity edge,
            float horizLength,
            out float gradePercent)
        {
            gradePercent = 0f;
            if (horizLength < 0.001f)
            {
                return false;
            }

            float y0 = 0f;
            float y1 = 0f;
            if (entityManager.TryGetComponent(edge, out Elevation elevation))
            {
                y0 = elevation.m_Elevation[0];
                y1 = elevation.m_Elevation[1];
            }
            else if (entityManager.TryGetComponent(edge, out EdgeGeometry geom))
            {
                y0 = MathUtils.Position(geom.m_Start.m_Left, 0f).y;
                y1 = MathUtils.Position(geom.m_End.m_Left, 0f).y;
            }
            else
            {
                return false;
            }

            gradePercent = 100f * (y1 - y0) / horizLength;
            return true;
        }

        private static void TryBridge(
            EntityManager entityManager,
            in AdrTrafficSignMemberSegment segment,
            List<AdrTrafficSignRawCandidate> output)
        {
            if (!entityManager.TryGetComponent(segment.Edge, out Elevation elevation)
                || elevation.m_Elevation[0] < AdrTrafficSignDetectorTunables.ElevationBridgeMin)
            {
                return;
            }

            EmitEdge(entityManager, segment, CtbWarningSignCode.A22_Ponte, output);
        }

        private static void TryNarrowing(
            EntityManager entityManager,
            in AdrTrafficSignMemberSegment prev,
            in AdrTrafficSignMemberSegment next,
            List<AdrTrafficSignRawCandidate> output)
        {
            if (!TryCountRoadLanes(entityManager, prev.Edge, out int prevLanes, out float prevWidth)
                || !TryCountRoadLanes(entityManager, next.Edge, out int nextLanes, out float nextWidth))
            {
                return;
            }

            bool widthDrop = prevWidth - nextWidth >= AdrTrafficSignDetectorTunables.WidthDropMinMeters;
            bool laneDrop = prevLanes - nextLanes >= AdrTrafficSignDetectorTunables.LaneDropMin;
            if (!widthDrop && !laneDrop)
            {
                return;
            }

            var sectionPrev = AdrAggregateMarkerPoseUtil.AnalyzeCrossSection(entityManager, prev.Edge);
            var sectionNext = AdrAggregateMarkerPoseUtil.AnalyzeCrossSection(entityManager, next.Edge);
            bool leftOnly = sectionPrev.HasMedian == sectionNext.HasMedian
                && nextLanes < prevLanes
                && prevLanes - nextLanes == 1;
            CtbWarningSignCode code = CtbWarningSignCode.A21a_EstreitamentoCentro;
            if (leftOnly)
            {
                code = CtbWarningSignCode.A21b_EstreitamentoEsquerda;
            }
            else if (laneDrop && nextLanes < prevLanes)
            {
                code = CtbWarningSignCode.A21c_EstreitamentoDireita;
            }

            float chain = next.ChainStartMeters;
            float t = next.IsReversedOnChain ? 1f : 0f;
            output.Add(AdrTrafficSignRawCandidate.AtChainPoint(
                code,
                TrafficSignAnchorKind.EdgeCurve,
                next.Edge,
                t,
                chain,
                AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain));
        }

        private static void TryOneWayToTwoWay(
            EntityManager entityManager,
            in AdrTrafficSignMemberSegment prev,
            in AdrTrafficSignMemberSegment next,
            List<AdrTrafficSignRawCandidate> output)
        {
            var s0 = AdrAggregateMarkerPoseUtil.AnalyzeCrossSection(entityManager, prev.Edge);
            var s1 = AdrAggregateMarkerPoseUtil.AnalyzeCrossSection(entityManager, next.Edge);
            if (!s0.IsOneWay || s1.IsOneWay)
            {
                return;
            }

            EmitEdge(entityManager, next, CtbWarningSignCode.A25_MaoDuplaAdiante, output);
        }

        private static void TryMedianTransitions(
            EntityManager entityManager,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            int index,
            List<AdrTrafficSignRawCandidate> output)
        {
            var seg = segments[index];
            var section = AdrAggregateMarkerPoseUtil.AnalyzeCrossSection(entityManager, seg.Edge);
            if (section.IsOneWay)
            {
                return;
            }

            bool hasPrev = index > 0;
            bool hasNext = index + 1 < segments.Count;
            var prevSection = hasPrev
                ? AdrAggregateMarkerPoseUtil.AnalyzeCrossSection(entityManager, segments[index - 1].Edge)
                : default;
            var nextSection = hasNext
                ? AdrAggregateMarkerPoseUtil.AnalyzeCrossSection(entityManager, segments[index + 1].Edge)
                : default;

            if (hasPrev && !prevSection.HasMedian && section.HasMedian)
            {
                EmitEdge(entityManager, seg, CtbWarningSignCode.A42a_InicioPistaDupla, output);
            }

            if (hasPrev && prevSection.HasMedian && !section.HasMedian)
            {
                EmitEdge(entityManager, seg, CtbWarningSignCode.A42b_FimPistaDupla, output);
            }

            if (section.HasMedian)
            {
                EmitEdge(entityManager, seg, CtbWarningSignCode.A42c_PistaDividida, output);
            }
        }

        private static bool TryCountRoadLanes(
            EntityManager entityManager,
            Entity edge,
            out int roadLanes,
            out float width)
        {
            roadLanes = 0;
            width = 0f;
            if (!entityManager.TryGetComponent(edge, out Composition composition)
                || !entityManager.TryGetComponent(composition.m_Edge, out NetCompositionData comp))
            {
                return false;
            }

            width = comp.m_Width;
            if (!entityManager.TryGetBuffer(composition.m_Edge, true, out DynamicBuffer<NetCompositionLane> lanes))
            {
                return roadLanes > 0;
            }

            for (int i = 0; i < lanes.Length; i++)
            {
                if ((lanes[i].m_Flags & LaneFlags.Road) != 0)
                {
                    roadLanes++;
                }
            }

            return true;
        }

        private static void EmitEdge(
            EntityManager entityManager,
            in AdrTrafficSignMemberSegment segment,
            CtbWarningSignCode code,
            List<AdrTrafficSignRawCandidate> output)
        {
            float t = segment.IsReversedOnChain ? 1f : 0f;
            output.Add(AdrTrafficSignRawCandidate.AtChainPoint(
                code,
                TrafficSignAnchorKind.EdgeCurve,
                segment.Edge,
                t,
                segment.ChainStartMeters,
                AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain));
        }
    }
}