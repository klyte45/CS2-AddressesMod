using BelzontAdr.Utils.WarningSigns;
using BelzontAdr.Utils.AggregateMarker;
using Colossal.Entities;
using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;

namespace BelzontAdr
{
    /// <summary>Doc 15 warning-sign generator: WS-02 merge + advisory / precedence / spacing (WS-04 registers reconcile).</summary>
    public sealed class AdrAggregateMarkerWarningSignGenerator : IAdrAggregateMarkerGenerator
    {
        private readonly AdrMainSystem m_adrMain;
        private readonly AdrHighwayRoutesSystem m_highwayRoutes;

        private readonly List<AdrTrafficSignRawCandidate> m_rawScratch = new(64);
        private readonly List<AdrTrafficSignPlacementCandidate> m_placementScratch = new(64);
        private readonly List<AdrTrafficSignMemberSegment> m_segmentsScratch = new(64);
        public AdrAggregateMarkerWarningSignGenerator(AdrMainSystem adrMain, AdrHighwayRoutesSystem highwayRoutes)
        {
            m_adrMain = adrMain;
            m_highwayRoutes = highwayRoutes;
        }

        public AdrAggregateMarkerKind Kind => AdrAggregateMarkerKind.WarningSign;

        public void CollectDesiredSlots(
            EntityManager entityManager,
            Entity aggregate,
            List<AdrAggregateMarkerDesiredSlot> output)
        {
            if (!entityManager.TryGetComponent(aggregate, out ADRNameAggregateHighwayData highway)
                || !highway.HasHighwayRoute
                || !AdrWarningSignRulesUtil.HasAnyEnabledBinding(entityManager, aggregate)
                || !entityManager.TryGetBuffer(aggregate, true, out DynamicBuffer<ADRNameAggregateElement> elements)
                || elements.Length == 0)
            {
                return;
            }

            if (!AdrTrafficSignWalkUtil.TryBuildWalkContext(
                    entityManager,
                    m_adrMain,
                    m_highwayRoutes,
                    aggregate,
                    elements,
                    out var walk))
            {
                return;
            }

            AdrTrafficSignWalkUtil.BuildMemberSegments(entityManager, walk, m_segmentsScratch);

            AdrTrafficSignDetectorUtil.CollectRawCandidates(
                entityManager,
                m_adrMain,
                m_highwayRoutes,
                aggregate,
                elements,
                m_rawScratch);

            FilterToEnabledBindings(entityManager, aggregate, m_rawScratch);

            AdrTrafficSignPostProcessUtil.BuildPlacements(
                    entityManager,
                    m_adrMain,
                    m_highwayRoutes,
                    aggregate,
                    elements,
                    m_segmentsScratch,
                    walk.ChainLengthMeters,
                    m_rawScratch,
                    m_placementScratch);

            var hwCtx = AdrRoadAddressNumbering.HighwayNumberingContext.FromAdrAggregate(
                entityManager, m_adrMain, m_highwayRoutes, aggregate);
            if (!AdrRoadAddressNumbering.TryResolveInverseAggregate(
                    entityManager, elements, hwCtx.OrientationRef, out bool isInverseAggregate))
            {
                return;
            }

            AdrTrafficSignPostProcessUtil.SortPlacementsForEmission(m_placementScratch);

            for (int i = 0; i < m_placementScratch.Count; i++)
            {
                var placement = m_placementScratch[i];
                if (!AdrWarningSignRulesUtil.TryGetBindingPresetId(
                        entityManager,
                        aggregate,
                        placement.Raw.SignCode,
                        out _))
                {
                    continue;
                }

                TryAppendTravelDirectedSlots(
                    entityManager,
                    m_adrMain,
                    m_highwayRoutes,
                    aggregate,
                    elements,
                    isInverseAggregate,
                    m_segmentsScratch,
                    walk.ChainLengthMeters,
                    placement,
                    output);
            }
        }

        private void TryAppendTravelDirectedSlots(
            EntityManager entityManager,
            AdrMainSystem adrMain,
            AdrHighwayRoutesSystem highwayRoutes,
            Entity aggregate,
            DynamicBuffer<ADRNameAggregateElement> elements,
            bool isInverseAggregate,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            float chainLengthMeters,
            AdrTrafficSignPlacementCandidate placement,
            List<AdrAggregateMarkerDesiredSlot> output)
        {
            if (!AdrTrafficSignChainRunUtil.RawAndApproachShareRun(segments, placement.Raw))
            {
                return;
            }

            if (!AdrAggregateMarkerChainUtil.TryMapChainDistanceToEdge(
                    entityManager,
                    adrMain,
                    highwayRoutes,
                    aggregate,
                    elements,
                    placement.Raw.ConditionChainMeter,
                    out Entity conditionEdge,
                    out _,
                    out bool conditionMapReversedOnChain))
            {
                return;
            }

            bool plusChainIsEdgeStartToEnd = !conditionMapReversedOnChain;

            if (conditionEdge == Entity.Null || !entityManager.Exists(conditionEdge))
            {
                return;
            }

            Entity supportEdge = conditionEdge;
            bool supportPlusChainIsEdgeStartToEnd = plusChainIsEdgeStartToEnd;
            if (placement.Raw.AnchorKind == TrafficSignAnchorKind.Node
                && placement.Raw.ApproachMemberEdge != Entity.Null)
            {
                supportEdge = placement.Raw.ApproachMemberEdge;
                int approachIdx = IndexOfEdge(elements, supportEdge);
                if (approachIdx >= 0)
                {
                    bool segmentReversedOnChain = AdrRoadAddressNumbering.CheckSegmentReversion(
                        entityManager,
                        elements,
                        isInverseAggregate,
                        approachIdx,
                        elements[approachIdx]);
                    supportPlusChainIsEdgeStartToEnd = !segmentReversedOnChain;
                }
            }

            var section = AdrAggregateMarkerPoseUtil.AnalyzeCrossSection(entityManager, conditionEdge);
            float conditionStart = placement.Raw.ConditionChainMeter;
            float conditionEndSpan = placement.Raw.ConditionEndChainMeter;

            void TryOneTravel(AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection travel)
            {
                bool travelAlongPlusChain = travel
                    == AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain;
                if (!AdrAggregateMarkerChainUtil.PlacementEdgeSupportsChainTravel(
                        entityManager,
                        supportEdge,
                        travelAlongPlusChain,
                        plusChainIsEdgeStartToEnd: supportPlusChainIsEdgeStartToEnd))
                {
                    return;
                }

                if (!AdrTrafficSignPlacementFlowUtil.TryGetTrafficIncreasesWithChainAtCondition(
                        entityManager,
                        adrMain,
                        highwayRoutes,
                        aggregate,
                        elements,
                        placement.Raw,
                        out bool chainIncreasesWithTravel))
                {
                    return;
                }
                float placedChain = AdrTrafficSignPlacementFlowUtil.ClampPlacedChainMeterSafety(
                    placement.PlacedChainMeter,
                    conditionStart,
                    chainIncreasesWithTravel,
                    placement.Raw.PlacementMinChainMeter,
                    chainLengthMeters);
                // Case 0b A-45: exact meter after last crossing / oriented approach start.
                if (placement.Raw.SignCode == MbstWarningSignCode.A45_SemSaida)
                {
                    placedChain = math.clamp(
                        placement.Raw.PlacementMinChainMeter,
                        0f,
                        chainLengthMeters);
                }

                AdrTrafficSignPostProcessUtil.SyncPlacementChainAndDistances(placedChain, ref placement);
                float distStart = placement.DistanceToConditionMeters;
                float distEnd = placement.DistanceToConditionEndMeters;

                if (!AdrAggregateMarkerChainUtil.TryMapChainDistanceToEdge(
                        entityManager,
                        adrMain,
                        highwayRoutes,
                        aggregate,
                        elements,
                        placedChain,
                        out Entity edge,
                        out float curvePos,
                        out bool mapIsReversed))
                {
                    return;
                }

                if (edge == Entity.Null || !entityManager.Exists(edge))
                {
                    return;
                }

                int segmentIndex = IndexOfEdge(elements, edge);
                bool segmentReversed = segmentIndex >= 0
                    && AdrRoadAddressNumbering.CheckSegmentReversion(
                        entityManager, elements, isInverseAggregate, segmentIndex, elements[segmentIndex]) ^ mapIsReversed;

                var crossSection = AdrAggregateMarkerPoseUtil.AnalyzeCrossSection(entityManager, edge);
                var lateral = AdrAggregateMarkerPoseUtil.GetDriveSideShoulderForChainTravel(
                    crossSection,
                    travelAlongPlusChain,
                    plusChainIsEdgeStartToEnd: !mapIsReversed);

                AdrAggregateMarkerPoseUtil.ComputeWorldPose(
                    entityManager,
                    edge,
                    curvePos,
                    lateral,
                    segmentReversed,
                    crossSection,
                    out float3 worldPos,
                    out quaternion rotation);

                int placedMeters = (int)math.round(placedChain);
                int conditionEnd = (int)math.round(placement.Raw.ConditionEndChainMeter);
                if (math.abs(placement.Raw.ConditionEndChainMeter - placement.Raw.ConditionChainMeter) < 0.5f)
                {
                    conditionEnd = AdrAggregateMarkerSlot.NoConditionEndSentinel;
                }

                Entity junctionNode = placement.Raw.AnchorKind == TrafficSignAnchorKind.Node
                    ? placement.Raw.ConditionAnchor
                    : Entity.Null;

                output.Add(new AdrAggregateMarkerDesiredSlot
                {
                    slot = new AdrAggregateMarkerSlot(
                        AdrAggregateMarkerKind.WarningSign,
                        placedMeters,
                        lateral,
                        junctionNode,
                        (int)placement.Raw.SignCode,
                        conditionEnd),
                    edge = edge,
                    curvePos = curvePos,
                    worldPosition = worldPos,
                    rotation = rotation,
                    warningDistanceToConditionMeters = distStart,
                    warningDistanceToConditionEndMeters = distEnd,
                    warningAnchorKind = placement.Raw.AnchorKind,
                });
            }

            if (section.IsOneWay)
            {
                if (AdrAggregateMarkerChainUtil.PlacementEdgeSupportsChainTravel(
                        entityManager,
                        supportEdge,
                        travelAlongPlusChain: true,
                        plusChainIsEdgeStartToEnd: supportPlusChainIsEdgeStartToEnd))
                {
                    TryOneTravel(AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain);
                }
                else
                {
                    TryOneTravel(AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AgainstChain);
                }

                return;
            }

            if (placement.Raw.AnchorKind == TrafficSignAnchorKind.EdgeCurve
                || placement.Raw.AnchorKind == TrafficSignAnchorKind.Node)
            {
                TryOneTravel(placement.Raw.TravelDirection);
                return;
            }

            TryOneTravel(AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain);
            TryOneTravel(AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AgainstChain);
        }

        private static void FilterToEnabledBindings(
            EntityManager entityManager,
            Entity aggregate,
            List<AdrTrafficSignRawCandidate> raw)
        {
            for (int i = raw.Count - 1; i >= 0; i--)
            {
                if (!AdrWarningSignRulesUtil.TryGetBindingPresetId(
                        entityManager,
                        aggregate,
                        raw[i].SignCode,
                        out _))
                {
                    raw.RemoveAt(i);
                }
            }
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