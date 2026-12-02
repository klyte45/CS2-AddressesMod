using BelzontAdr.Utils.AggregateMarker;
using Unity.Entities;
using Unity.Mathematics;

namespace BelzontAdr
{
    /// <summary>Traffic-aligned advisory placement upstream of <see cref="AdrTrafficSignRawCandidate.ConditionChainMeter"/> (curve start).</summary>
    public static class AdrTrafficSignPlacementFlowUtil
    {
        private const float BeforeConditionStartMarginMeters = 0.01f;

        public static bool TrafficIncreasesWithChainForRaw(in AdrTrafficSignRawCandidate raw)
            => ChainMetersIncreaseWithTravelAtEdge(
                raw.TravelDirection == AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain);

        public static bool TryGetTrafficIncreasesWithChainAtCondition(
            EntityManager entityManager,
            AdrMainSystem adrMain,
            AdrHighwayRoutesSystem highwayRoutes,
            Entity aggregate,
            DynamicBuffer<ADRNameAggregateElement> elements,
            in AdrTrafficSignRawCandidate raw,
            out bool trafficIncreasesWithChain)
        {
            trafficIncreasesWithChain = TrafficIncreasesWithChainForRaw(raw);
            if (raw.AnchorKind == TrafficSignAnchorKind.Node)
            {
                return true;
            }

            if (raw.AnchorKind != TrafficSignAnchorKind.EdgeCurve
                || !AdrAggregateMarkerChainUtil.TryMapChainDistanceToEdge(
                    entityManager,
                    adrMain,
                    highwayRoutes,
                    aggregate,
                    elements,
                    raw.ConditionChainMeter,
                    out Entity edge,
                    out _,
                    out _)
                || edge == Entity.Null)
            {
                return true;
            }

            if (IndexOfEdge(elements, edge) < 0)
            {
                return true;
            }

            return true;
        }

        /// <summary>
        /// Whether oriented aggregate chain meters increase when driving this travel direction.
        /// Do not re-apply <c>isInverseAggregate</c> — walk / map already bake orientation.
        /// </summary>
        public static bool ChainMetersIncreaseWithTravelAtEdge(bool travelAlongPlusChain)
            => travelAlongPlusChain;

        public static float ComputeUpstreamIdealChainMeter(
            float conditionStartChainMeter,
            float advisoryMeters,
            bool trafficIncreasesWithChain)
            => trafficIncreasesWithChain
                ? conditionStartChainMeter - advisoryMeters
                : conditionStartChainMeter + advisoryMeters;

        /// <summary>Increases toward the warned condition along travel (Along = +chain, Against = −chain).</summary>
        public static float ToFlowChainMeter(float orientedChainMeter, bool trafficIncreasesWithChain)
            => trafficIncreasesWithChain ? orientedChainMeter : -orientedChainMeter;

        public static float FromFlowChainMeter(float flowChainMeter, bool trafficIncreasesWithChain)
            => trafficIncreasesWithChain ? flowChainMeter : -flowChainMeter;

        public static void OrientedIntervalToFlow(
            float orientedLow,
            float orientedHigh,
            bool trafficIncreasesWithChain,
            out float flowMin,
            out float flowMax)
        {
            float f0 = ToFlowChainMeter(orientedLow, trafficIncreasesWithChain);
            float f1 = ToFlowChainMeter(orientedHigh, trafficIncreasesWithChain);
            flowMin = math.min(f0, f1);
            flowMax = math.max(f0, f1);
        }

        /// <summary>
        /// Hard clamps only — post-process spacing/advisory already set <paramref name="placedChainMeter"/>.
        /// Does not re-apply advisory ideal or spacing.
        /// </summary>
        public static float ClampPlacedChainMeterSafety(
            float placedChainMeter,
            float conditionStartChainMeter,
            bool chainIncreasesWithTravel,
            float placementMinChainMeter,
            float chainLengthMeters)
        {
            float placed = placedChainMeter;
            float capBeforeStart = conditionStartChainMeter - BeforeConditionStartMarginMeters;
            float capAfterStart = conditionStartChainMeter + BeforeConditionStartMarginMeters;
            if (chainIncreasesWithTravel)
            {
                if (placementMinChainMeter > 0.001f)
                {
                    placed = math.max(placed, math.min(placementMinChainMeter, capBeforeStart));
                }

                placed = math.min(placed, capBeforeStart);
            }
            else
            {
                // Against: upstream = higher chain meters — PlacementMin is a ceiling (mirror of Along floor).
                if (placementMinChainMeter > 0.001f)
                {
                    placed = math.min(placed, math.max(placementMinChainMeter, capAfterStart));
                }

                // Never downstream of hazard start (Against: lower chain meter than condition).
                if (placed + 0.001f < capAfterStart)
                {
                    placed = capAfterStart;
                }
            }

            return math.clamp(placed, 0f, chainLengthMeters);
        }

        public static void ComputeDistanceMetadata(
            float placedChainMeter,
            float conditionStartChainMeter,
            float conditionEndChainMeter,
            bool chainIncreasesWithTravel,
            out float distanceToConditionStart,
            out float distanceToConditionEnd)
        {
            // Against-travel spans: entry chain > exit chain — only collapse point conditions.
            if (math.abs(conditionEndChainMeter - conditionStartChainMeter) < 0.001f)
            {
                conditionEndChainMeter = conditionStartChainMeter;
            }

            if (chainIncreasesWithTravel)
            {
                distanceToConditionStart = math.max(0f, conditionStartChainMeter - placedChainMeter);
                distanceToConditionEnd = math.max(distanceToConditionStart, conditionEndChainMeter - placedChainMeter);
            }
            else
            {
                distanceToConditionStart = math.max(0f, placedChainMeter - conditionStartChainMeter);
                distanceToConditionEnd = math.max(distanceToConditionStart, placedChainMeter - conditionEndChainMeter);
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
