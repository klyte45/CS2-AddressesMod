using Colossal.Entities;
using Colossal.Mathematics;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;

namespace BelzontAdr
{
    /// <summary>
    /// Chain-distance helpers for aggregate-owned mileage markers (walk mirrors <see cref="AdrRoadAddressNumbering.TryGetDistanceAlongAdr"/>).
    /// </summary>
    public static class AdrAggregateMarkerChainUtil
    {
        public static bool TryGetChainLengthMeters(
            EntityManager entityManager,
            AdrMainSystem adrMainSystem,
            AdrHighwayRoutesSystem highwayRoutesSystem,
            Entity aggregate,
            DynamicBuffer<ADRNameAggregateElement> buffer,
            out float chainLengthMeters)
        {
            chainLengthMeters = 0f;
            if (buffer.Length == 0)
            {
                return false;
            }

            var hwCtx = AdrRoadAddressNumbering.HighwayNumberingContext.FromAdrAggregate(
                entityManager, adrMainSystem, highwayRoutesSystem, aggregate);
            if (!AdrRoadAddressNumbering.TryResolveInverseAggregate(
                    entityManager, buffer, hwCtx.OrientationRef, out bool isInverseAggregate))
            {
                return false;
            }

            for (int i = isInverseAggregate ? buffer.Length - 1 : 0;
                 isInverseAggregate ? i >= 0 : i < buffer.Length;
                 i += isInverseAggregate ? -1 : 1)
            {
                Entity edge = buffer[i].m_Edge;
                if (edge != Entity.Null
                    && entityManager.TryGetComponent(edge, out Curve curve))
                {
                    chainLengthMeters += curve.m_Length;
                }
            }

            return chainLengthMeters > 0f;
        }

        /// <summary>
        /// Maps chain distance (meters from oriented chain start) to member edge + curve t.
        /// </summary>
        public static bool TryMapChainDistanceToEdge(
            EntityManager entityManager,
            AdrMainSystem adrMainSystem,
            AdrHighwayRoutesSystem highwayRoutesSystem,
            Entity aggregate,
            DynamicBuffer<ADRNameAggregateElement> buffer,
            float targetChainMeters,
            out Entity edge,
            out float curvePos)
        {
            edge = Entity.Null;
            curvePos = 0f;
            if (buffer.Length == 0 || targetChainMeters < 0f)
            {
                return false;
            }

            var hwCtx = AdrRoadAddressNumbering.HighwayNumberingContext.FromAdrAggregate(
                entityManager, adrMainSystem, highwayRoutesSystem, aggregate);
            if (!AdrRoadAddressNumbering.TryResolveInverseAggregate(
                    entityManager, buffer, hwCtx.OrientationRef, out bool isInverseAggregate))
            {
                return false;
            }

            float currentDistance = 0f;
            for (int i = isInverseAggregate ? buffer.Length - 1 : 0;
                 isInverseAggregate ? i >= 0 : i < buffer.Length;
                 i += isInverseAggregate ? -1 : 1)
            {
                var element = buffer[i];
                float segmentStart = currentDistance;
                float segmentLength = 0f;
                bool hasCurve = entityManager.TryGetComponent(element.m_Edge, out Curve curve);
                if (hasCurve)
                {
                    segmentLength = curve.m_Length;
                }

                float segmentEnd = segmentStart + segmentLength;
                if (targetChainMeters <= segmentEnd + 0.001f || i == (isInverseAggregate ? 0 : buffer.Length - 1))
                {
                    if (!hasCurve || segmentLength < 0.001f)
                    {
                        if (element.m_Edge == Entity.Null)
                        {
                            return false;
                        }

                        edge = element.m_Edge;
                        curvePos = 0f;
                        return true;
                    }

                    float localMeters = math.clamp(targetChainMeters - segmentStart, 0f, segmentLength);
                    float s = segmentLength > 0.001f ? localMeters / segmentLength : 0f;
                    bool isReversedSegment = AdrRoadAddressNumbering.CheckSegmentReversion(
                        entityManager, buffer, isInverseAggregate, i, element);
                    curvePos = isReversedSegment ? 1f - s : s;
                    edge = element.m_Edge;
                    return edge != Entity.Null;
                }

                currentDistance = segmentEnd;
            }

            return false;
        }
    }
}