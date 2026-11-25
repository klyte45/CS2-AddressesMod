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
                || !AdrCtbWarningSignRulesUtil.HasAnyEnabledBinding(entityManager, aggregate)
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

            for (int i = 0; i < m_placementScratch.Count; i++)
            {
                var placement = m_placementScratch[i];
                if (!AdrCtbWarningSignRulesUtil.TryGetBindingPresetId(
                        entityManager,
                        aggregate,
                        placement.Raw.SignCode,
                        out _))
                {
                    continue;
                }

                int placedMeters = (int)math.round(placement.PlacedChainMeter);
                if (!AdrAggregateMarkerChainUtil.TryMapChainDistanceToEdge(
                        entityManager,
                        m_adrMain,
                        m_highwayRoutes,
                        aggregate,
                        elements,
                        placedMeters,
                        out Entity edge,
                        out float curvePos,
                        out bool isReversed))
                {
                    continue;
                }

                if (edge == Entity.Null || !entityManager.Exists(edge))
                {
                    continue;
                }

                int segmentIndex = IndexOfEdge(elements, edge);
                bool segmentReversed = segmentIndex >= 0
                    && AdrRoadAddressNumbering.CheckSegmentReversion(
                        entityManager, elements, isInverseAggregate, segmentIndex, elements[segmentIndex]) ^ isReversed;

                var crossSection = AdrAggregateMarkerPoseUtil.AnalyzeCrossSection(entityManager, edge);
                bool travelAlongPlusChain = IsTravelAlongIncreasingChain(placement.Raw.TravelDirection, isInverseAggregate);
                var lateral = AdrAggregateMarkerPoseUtil.GetDriveSideShoulderForChainTravel(
                    crossSection,
                    travelAlongPlusChain,
                    plusChainIsEdgeStartToEnd: !isReversed);

                AdrAggregateMarkerPoseUtil.ComputeWorldPose(
                    entityManager,
                    edge,
                    curvePos,
                    lateral,
                    segmentReversed,
                    crossSection,
                    out float3 worldPos,
                    out quaternion rotation);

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
                    warningDistanceToConditionMeters = placement.DistanceToConditionMeters,
                    warningDistanceToConditionEndMeters = placement.DistanceToConditionEndMeters,
                });
            }
        }

        private static void FilterToEnabledBindings(
            EntityManager entityManager,
            Entity aggregate,
            List<AdrTrafficSignRawCandidate> raw)
        {
            for (int i = raw.Count - 1; i >= 0; i--)
            {
                if (!AdrCtbWarningSignRulesUtil.TryGetBindingPresetId(
                        entityManager,
                        aggregate,
                        raw[i].SignCode,
                        out _))
                {
                    raw.RemoveAt(i);
                }
            }
        }

        private static bool IsTravelAlongIncreasingChain(
            AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection travel,
            bool isInverseAggregate)
        {
            bool along = travel == AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain;
            return isInverseAggregate ? !along : along;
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