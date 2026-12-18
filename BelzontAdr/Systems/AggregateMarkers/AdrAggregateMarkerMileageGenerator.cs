using BelzontAdr.Utils.AggregateMarker;
using Colossal.Entities;
using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;

namespace BelzontAdr
{
    public sealed class AdrAggregateMarkerMileageGenerator : IAdrAggregateMarkerGenerator
    {
        private readonly AdrMainSystem m_adrMain;
        private readonly AdrHighwayRoutesSystem m_highwayRoutes;

        private readonly List<AdrAggregateMarkerLateralRole> m_roleScratch = new(4);
        private readonly List<AdrAggregateOrientedChainUtil.OrientedChain> m_chainScratch = new(4);

        public AdrAggregateMarkerMileageGenerator(AdrMainSystem adrMain, AdrHighwayRoutesSystem highwayRoutes)
        {
            m_adrMain = adrMain;
            m_highwayRoutes = highwayRoutes;
        }

        public AdrAggregateMarkerKind Kind => AdrAggregateMarkerKind.Mileage;

        public void CollectDesiredSlots(
            EntityManager entityManager,
            Entity aggregate,
            List<AdrAggregateMarkerDesiredSlot> output)
        {
            if (!entityManager.TryGetComponent(aggregate, out ADRNameAggregateMarkerRules rules)
                || !rules.mileageEnabled
                || !entityManager.TryGetComponent(aggregate, out ADRNameAggregateHighwayData highway)
                || !highway.HasHighwayRoute
                || !entityManager.TryGetBuffer(aggregate, true, out DynamicBuffer<ADRNameAggregateElement> elements)
                || elements.Length == 0)
            {
                return;
            }

            int interval = math.max(1, rules.mileageIntervalMeters);
            var hwCtx = AdrRoadAddressNumbering.HighwayNumberingContext.FromAdrAggregate(
                entityManager, m_adrMain, m_highwayRoutes, aggregate);

            AdrAggregateOrientedChainUtil.BuildOrientedChains(
                entityManager, elements, hwCtx.OrientationRef, m_chainScratch);
            if (m_chainScratch.Count == 0)
            {
                return;
            }

            int baselineMeters = (int)math.round(hwCtx.ChainStartBaselineMeters);

            for (int c = 0; c < m_chainScratch.Count; c++)
            {
                var chain = m_chainScratch[c];
                if (chain.Members.Count == 0 || chain.LengthMeters <= 0.001f)
                {
                    continue;
                }

                // Orient per chain toward origin; numbering continues via NumberingOffsetMeters (no restart).
                int offsetMeters = (int)math.round(chain.NumberingOffsetMeters);
                int effectiveBaseline = hwCtx.ReverseCounting
                    ? baselineMeters - offsetMeters
                    : baselineMeters + offsetMeters;
                int firstLocalMeters = FirstChainMetersForDisplayMultiple(
                    effectiveBaseline, interval, hwCtx.ReverseCounting);
                int maxLocalMeters = (int)math.floor(chain.LengthMeters + 0.001f);
                for (int localMeters = firstLocalMeters; localMeters <= maxLocalMeters; localMeters += interval)
                {
                    if (!AdrAggregateOrientedChainUtil.TryMapLocalDistanceToEdge(
                            entityManager,
                            chain,
                            localMeters,
                            out Entity edge,
                            out float curvePos,
                            out bool traverseEndToStart))
                    {
                        continue;
                    }

                    if (edge == Entity.Null || !entityManager.Exists(edge))
                    {
                        continue;
                    }

                    int aggregateChainMeters = offsetMeters + localMeters;
                    var crossSection = AdrAggregateMarkerPoseUtil.AnalyzeCrossSection(entityManager, edge);
                    m_roleScratch.Clear();
                    AdrAggregateMarkerPoseUtil.AddLateralRoles(crossSection, m_roleScratch);

                    for (int r = 0; r < m_roleScratch.Count; r++)
                    {
                        var role = m_roleScratch[r];
                        AdrAggregateMarkerPoseUtil.ComputeWorldPose(
                            entityManager,
                            edge,
                            curvePos,
                            role,
                            traverseEndToStart,
                            crossSection,
                            out float3 worldPos,
                            out quaternion rotation);

                        output.Add(new AdrAggregateMarkerDesiredSlot
                        {
                            slot = new AdrAggregateMarkerSlot(
                                AdrAggregateMarkerKind.Mileage,
                                aggregateChainMeters,
                                traverseEndToStart ? (AdrAggregateMarkerLateralRole)((int)role ^ 0x1) : role,
                                chainAnchor: chain.AnchorEdge),
                            edge = edge,
                            curvePos = curvePos,
                            worldPosition = worldPos,
                            rotation = rotation
                        });
                    }
                }
            }
        }

        /// <summary>
        /// Smallest geometric chain meter <c>d ∈ [0, ∞)</c> where displayed mileage
        /// <c>baseline ± d</c> is a multiple of <paramref name="intervalMeters"/>.
        /// Forward: <c>baseline + d ≡ 0</c>; reverse: <c>baseline − d ≡ 0</c>.
        /// </summary>
        private static int FirstChainMetersForDisplayMultiple(int baselineMeters, int intervalMeters, bool reverseCounting)
        {
            int interval = math.max(1, intervalMeters);
            int baselineMod = PositiveMod(baselineMeters, interval);
            if (reverseCounting)
            {
                return baselineMod;
            }

            return baselineMod == 0 ? 0 : interval - baselineMod;
        }

        private static int PositiveMod(int value, int modulus)
        {
            int r = value % modulus;
            return r < 0 ? r + modulus : r;
        }
    }
}
