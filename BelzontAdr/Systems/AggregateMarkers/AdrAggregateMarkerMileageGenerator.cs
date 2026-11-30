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
            if (!AdrAggregateMarkerChainUtil.TryGetChainLengthMeters(
                    entityManager, m_adrMain, m_highwayRoutes, aggregate, elements, out float chainLength))
            {
                return;
            }

            var hwCtx = AdrRoadAddressNumbering.HighwayNumberingContext.FromAdrAggregate(
                entityManager, m_adrMain, m_highwayRoutes, aggregate);
            if (!AdrRoadAddressNumbering.TryResolveInverseAggregate(
                    entityManager, elements, hwCtx.OrientationRef, out bool isInverseAggregate))
            {
                return;
            }

            int maxChainMeters = (int)math.floor(chainLength + 0.001f);
            for (int chainMeters = 0; chainMeters <= maxChainMeters; chainMeters += interval)
            {
                if (!AdrAggregateMarkerChainUtil.TryMapChainDistanceToEdge(
                        entityManager,
                        m_adrMain,
                        m_highwayRoutes,
                        aggregate,
                        elements,
                        chainMeters,
                        out Entity edge,
                        out float curvePos,
                        out bool isReveresed))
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
                        entityManager, elements, isInverseAggregate, segmentIndex, elements[segmentIndex]) ^ isReveresed;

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
                        segmentReversed,
                        crossSection,
                        out float3 worldPos,
                        out quaternion rotation);

                    output.Add(new AdrAggregateMarkerDesiredSlot
                    {
                        slot = new AdrAggregateMarkerSlot(AdrAggregateMarkerKind.Mileage, chainMeters, role),
                        edge = edge,
                        curvePos = curvePos,
                        worldPosition = worldPos,
                        rotation = rotation
                    });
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