using System.Collections.Generic;
using Colossal.Entities;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;

namespace BelzontAdr
{
    /// <summary>Contiguous run metadata, cap-reference nodes, and global ↔ run-local chain meters.</summary>
    public static class AdrTrafficSignChainRunUtil
    {
        public static void StampContiguousRunIndices(
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            List<AdrTrafficSignRawCandidate> raw)
        {
            for (int i = 0; i < raw.Count; i++)
            {
                var item = raw[i];
                if (TryGetConnectivityRunIndexAtGlobalChain(segments, item.ConditionChainMeter, out int run))
                {
                    item.ContiguousRunIndex = run;
                }

                if (TryGetAdvisorySpanIndexForPlacement(segments, in item, out int span))
                {
                    item.AdvisorySpanIndex = span;
                }

                raw[i] = item;
            }
        }

        public static bool TryGetConnectivityRunIndexAtGlobalChain(
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            float globalChainMeter,
            out int runIndex)
        {
            runIndex = 0;
            if (!TryGetMemberSegmentForChainMeter(segments, globalChainMeter, out int seg))
            {
                return false;
            }

            runIndex = segments[seg].ContiguousRunIndex;
            return true;
        }

        public static bool TryGetAdvisorySpanIndexAtGlobalChain(
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            float globalChainMeter,
            out int spanIndex)
            => TryGetAdvisorySpanIndexAtGlobalChain(segments, globalChainMeter, preferUpstreamMember: true, out spanIndex);

        public static bool TryGetAdvisorySpanIndexAtGlobalChain(
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            float globalChainMeter,
            bool preferUpstreamMember,
            out int spanIndex)
        {
            spanIndex = 0;
            if (!TryGetMemberSegmentForChainMeter(segments, globalChainMeter, preferUpstreamMember, out int seg))
            {
                return false;
            }

            spanIndex = segments[seg].AdvisorySpanIndex;
            return true;
        }

        public static bool TryGetAdvisorySpanIndexForPlacement(
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            in AdrTrafficSignRawCandidate raw,
            out int spanIndex)
        {
            spanIndex = 0;
            if (!TryGetMemberSegmentForPlacement(segments, in raw, out int seg))
            {
                return false;
            }

            spanIndex = segments[seg].AdvisorySpanIndex;
            return true;
        }

        /// <summary>At junction meters, prefer upstream member (condition before cap node, not after).</summary>
        public static bool TryGetMemberSegmentForChainMeter(
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            float globalChainMeter,
            out int segmentIndex)
            => TryGetMemberSegmentForChainMeter(segments, globalChainMeter, preferUpstreamMember: true, out segmentIndex);

        /// <summary>
        /// At junction meters, choose upstream or downstream member.
        /// Along placement uses upstream; Against approach uses downstream.
        /// </summary>
        public static bool TryGetMemberSegmentForChainMeter(
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            float globalChainMeter,
            bool preferUpstreamMember,
            out int segmentIndex)
        {
            segmentIndex = -1;
            for (int i = 0; i < segments.Count; i++)
            {
                var seg = segments[i];
                if (globalChainMeter < seg.ChainStartMeters - 0.01f
                    || globalChainMeter > seg.ChainEndMeters + 0.01f)
                {
                    continue;
                }

                bool atJointWithNext = i + 1 < segments.Count
                    && math.abs(globalChainMeter - seg.ChainEndMeters) <= 0.01f
                    && math.abs(globalChainMeter - segments[i + 1].ChainStartMeters) <= 0.01f;
                if (atJointWithNext)
                {
                    segmentIndex = preferUpstreamMember ? i : i + 1;
                    return true;
                }

                segmentIndex = i;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Member used for advisory placement: <see cref="AdrTrafficSignRawCandidate.ApproachMemberEdge"/>
        /// when set, otherwise junction side from travel (Along=upstream, Against=downstream).
        /// </summary>
        public static bool TryGetMemberSegmentForPlacement(
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            in AdrTrafficSignRawCandidate raw,
            out int segmentIndex)
        {
            segmentIndex = -1;
            if (raw.ApproachMemberEdge != Entity.Null)
            {
                float meter = raw.ConditionChainMeter;
                for (int i = 0; i < segments.Count; i++)
                {
                    if (segments[i].Edge != raw.ApproachMemberEdge)
                    {
                        continue;
                    }

                    if (meter < segments[i].ChainStartMeters - 0.01f
                        || meter > segments[i].ChainEndMeters + 0.01f)
                    {
                        continue;
                    }

                    segmentIndex = i;
                    return true;
                }

                for (int i = 0; i < segments.Count; i++)
                {
                    if (segments[i].Edge == raw.ApproachMemberEdge)
                    {
                        segmentIndex = i;
                        return true;
                    }
                }
            }

            bool preferUpstream = AdrTrafficSignPlacementFlowUtil.TrafficIncreasesWithChainForRaw(in raw);
            return TryGetMemberSegmentForChainMeter(
                segments,
                raw.ConditionChainMeter,
                preferUpstream,
                out segmentIndex);
        }

        public static bool TryGlobalChainToAdvisorySpanLocal(
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            float globalChainMeter,
            out float spanLocalMeter)
            => TryGlobalChainToAdvisorySpanLocal(segments, globalChainMeter, preferUpstreamMember: true, out spanLocalMeter);

        public static bool TryGlobalChainToAdvisorySpanLocal(
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            float globalChainMeter,
            bool preferUpstreamMember,
            out float spanLocalMeter)
        {
            spanLocalMeter = 0f;
            if (!TryGetMemberSegmentForChainMeter(segments, globalChainMeter, preferUpstreamMember, out int seg))
            {
                return false;
            }

            var segment = segments[seg];
            spanLocalMeter = segment.RunLocalChainStartMeters
                + (globalChainMeter - segment.ChainStartMeters);
            return true;
        }

        public static bool TryGlobalChainToAdvisorySpanLocalForPlacement(
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            in AdrTrafficSignRawCandidate raw,
            out float spanLocalMeter)
        {
            spanLocalMeter = 0f;
            if (!TryGetMemberSegmentForPlacement(segments, in raw, out int seg))
            {
                return false;
            }

            var segment = segments[seg];
            spanLocalMeter = segment.RunLocalChainStartMeters
                + (raw.ConditionChainMeter - segment.ChainStartMeters);
            // Against at span start: condition may sit slightly before ChainStart on the joint —
            // clamp into the approach member's local range.
            spanLocalMeter = math.clamp(
                spanLocalMeter,
                segment.RunLocalChainStartMeters,
                segment.RunLocalChainEndMeters);
            return true;
        }

        public static bool TryAdvisorySpanLocalToGlobalChain(
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            int spanIndex,
            float spanLocalMeter,
            out float globalChainMeter)
        {
            globalChainMeter = 0f;
            for (int i = 0; i < segments.Count; i++)
            {
                var seg = segments[i];
                if (seg.AdvisorySpanIndex != spanIndex)
                {
                    continue;
                }

                if (spanLocalMeter < seg.RunLocalChainStartMeters - 0.01f
                    || spanLocalMeter > seg.RunLocalChainEndMeters + 0.01f)
                {
                    continue;
                }

                float localOnSeg = spanLocalMeter - seg.RunLocalChainStartMeters;
                globalChainMeter = seg.ChainStartMeters + localOnSeg;
                return true;
            }

            return false;
        }

        public static bool TryGetAdvisorySpanStartGlobalChain(
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            int spanIndex,
            out float globalChainMeter)
        {
            globalChainMeter = 0f;
            for (int i = 0; i < segments.Count; i++)
            {
                if (segments[i].AdvisorySpanIndex == spanIndex)
                {
                    globalChainMeter = segments[i].ChainStartMeters;
                    return true;
                }
            }

            return false;
        }

        public static float GetAdvisorySpanLengthMeters(
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            int spanIndex)
        {
            float end = 0f;
            for (int i = 0; i < segments.Count; i++)
            {
                if (segments[i].AdvisorySpanIndex == spanIndex)
                {
                    end = math.max(end, segments[i].RunLocalChainEndMeters);
                }
            }

            return end;
        }

        public static bool TryGetAdvisorySpanGlobalBounds(
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            int spanIndex,
            out float globalChainMin,
            out float globalChainMax)
        {
            globalChainMin = float.MaxValue;
            globalChainMax = float.MinValue;
            bool found = false;
            for (int i = 0; i < segments.Count; i++)
            {
                var seg = segments[i];
                if (seg.AdvisorySpanIndex != spanIndex)
                {
                    continue;
                }

                globalChainMin = math.min(globalChainMin, seg.ChainStartMeters);
                globalChainMax = math.max(globalChainMax, seg.ChainEndMeters);
                found = true;
            }

            if (!found)
            {
                globalChainMin = 0f;
                globalChainMax = 0f;
            }

            return found;
        }

        public static bool ShareAdvisorySpan(
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            float globalChainMeterA,
            float globalChainMeterB)
        {
            if (!TryGetAdvisorySpanIndexAtGlobalChain(segments, globalChainMeterA, out int spanA)
                || !TryGetAdvisorySpanIndexAtGlobalChain(segments, globalChainMeterB, out int spanB))
            {
                return false;
            }

            return spanA == spanB;
        }

        /// <summary>
        /// True when a cap-reference node (3+ road legs or roundabout) lies on the chain walk strictly
        /// between two chain meters — used to break <c>CurveChain</c> groups at complex junctions.
        /// </summary>
        public static bool CapReferenceLiesBetweenChainMeters(
            EntityManager entityManager,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            float earlierChainMeter,
            float laterChainMeter)
        {
            if (segments == null || segments.Count == 0)
            {
                return false;
            }

            if (laterChainMeter < earlierChainMeter - 0.001f)
            {
                (earlierChainMeter, laterChainMeter) = (laterChainMeter, earlierChainMeter);
            }

            if (math.abs(laterChainMeter - earlierChainMeter) <= 0.05f)
            {
                return HasCapReferenceAtMemberJoint(
                    entityManager,
                    segments,
                    earlierChainMeter,
                    laterChainMeter);
            }

            for (int i = 0; i < segments.Count; i++)
            {
                var seg = segments[i];
                float joint = seg.ChainEndMeters;
                if (joint <= earlierChainMeter + 0.01f || joint >= laterChainMeter - 0.01f)
                {
                    continue;
                }

                if (AdrTrafficSignChainGeometryUtil.TryGetChainEndNode(entityManager, seg, out Entity endNode)
                    && IsCapReferenceNode(entityManager, endNode))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool HasCapReferenceAtMemberJoint(
            EntityManager entityManager,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            float chainMeterA,
            float chainMeterB)
        {
            float lo = math.min(chainMeterA, chainMeterB);
            float hi = math.max(chainMeterA, chainMeterB);
            for (int i = 0; i + 1 < segments.Count; i++)
            {
                var upstream = segments[i];
                var downstream = segments[i + 1];
                if (math.abs(upstream.ChainEndMeters - downstream.ChainStartMeters) > 0.02f)
                {
                    continue;
                }

                float joint = upstream.ChainEndMeters;
                if (math.abs(joint - lo) > 0.02f || math.abs(joint - hi) > 0.02f)
                {
                    continue;
                }

                if (AdrTrafficSignChainGeometryUtil.TryGetChainEndNode(entityManager, upstream, out Entity node)
                    && IsCapReferenceNode(entityManager, node))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Valid upstream placement interval inside the advisory span (walk-oriented span-local meters).
        /// AlongChain: below condition, bounded by walk-previous cap.
        /// AgainstChain: above condition, bounded by walk-next cap (traffic-previous crossing).
        /// Keeps the plate inside the inter-crossing stretch that contains the hazard.
        /// Exit clearance degrades toward 0 when the stretch is tight (never abandon the hard interval).
        /// </summary>
        public static bool TryGetAdvisoryPlacementBoundsSpanLocal(
            EntityManager entityManager,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            in AdrTrafficSignRawCandidate raw,
            bool trafficIncreasesWithChain,
            out float placementLowSpanLocal,
            out float placementHighSpanLocal)
        {
            placementLowSpanLocal = 0f;
            placementHighSpanLocal = 0f;
            const float beforeConditionMargin = 0.01f;
            // Against must resolve the approach (downstream) span at junctions — not the upstream
            // member that TryGetMemberSegmentForChainMeter prefers by default.
            if (!TryGlobalChainToAdvisorySpanLocalForPlacement(segments, in raw, out float condSpanLocal)
                || !TryGetAdvisorySpanIndexForPlacement(segments, in raw, out int spanIndex))
            {
                return false;
            }

            float spanEnd = GetAdvisorySpanLengthMeters(segments, spanIndex);
            float exitClearance = AdrTrafficSignPlacementTunables.MinMetersAfterCapReferenceExit;

            float capSpanLocal;
            float conditionEdge;
            if (trafficIncreasesWithChain)
            {
                if (!TryGetPreviousCapReferenceSpanLocal(
                        entityManager,
                        segments,
                        spanIndex,
                        condSpanLocal,
                        searchBelowCondition: true,
                        out capSpanLocal)
                    && condSpanLocal <= 0.01f)
                {
                    return false;
                }

                conditionEdge = condSpanLocal - beforeConditionMargin;
                // Far bound = previous cap; near bound = just before condition.
                float available = conditionEdge - capSpanLocal;
                if (available <= 0.01f)
                {
                    return false;
                }

                float clearance = math.min(exitClearance, math.max(0f, available - 0.02f));
                placementLowSpanLocal = capSpanLocal + clearance;
                placementHighSpanLocal = conditionEdge;
            }
            else
            {
                if (!TryGetPreviousCapReferenceSpanLocal(
                        entityManager,
                        segments,
                        spanIndex,
                        condSpanLocal,
                        searchBelowCondition: false,
                        out capSpanLocal)
                    && condSpanLocal >= spanEnd - 0.01f)
                {
                    return false;
                }

                conditionEdge = condSpanLocal + beforeConditionMargin;
                // Near bound = just after condition; far bound = next cap.
                float available = capSpanLocal - conditionEdge;
                if (available <= 0.01f)
                {
                    return false;
                }

                float clearance = math.min(exitClearance, math.max(0f, available - 0.02f));
                placementLowSpanLocal = conditionEdge;
                placementHighSpanLocal = capSpanLocal - clearance;
            }

            placementLowSpanLocal = math.clamp(placementLowSpanLocal, 0f, spanEnd);
            placementHighSpanLocal = math.clamp(placementHighSpanLocal, 0f, spanEnd);
            return placementLowSpanLocal < placementHighSpanLocal - 0.01f;
        }

        public static bool TryGetAdvisoryPlacementBoundsGlobalChain(
            EntityManager entityManager,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            in AdrTrafficSignRawCandidate raw,
            bool trafficIncreasesWithChain,
            out float placementLowGlobalChain,
            out float placementHighGlobalChain)
        {
            placementLowGlobalChain = 0f;
            placementHighGlobalChain = 0f;
            if (!TryGetAdvisoryPlacementBoundsSpanLocal(
                    entityManager,
                    segments,
                    raw,
                    trafficIncreasesWithChain,
                    out float lowLocal,
                    out float highLocal))
            {
                return false;
            }

            if (!TryGetAdvisorySpanIndexForPlacement(segments, in raw, out int spanIndex))
            {
                return false;
            }

            if (!TryAdvisorySpanLocalToGlobalChain(segments, spanIndex, lowLocal, out placementLowGlobalChain)
                || !TryAdvisorySpanLocalToGlobalChain(segments, spanIndex, highLocal, out placementHighGlobalChain))
            {
                return false;
            }

            float minGlobal = math.min(placementLowGlobalChain, placementHighGlobalChain);
            float maxGlobal = math.max(placementLowGlobalChain, placementHighGlobalChain);
            placementLowGlobalChain = minGlobal;
            placementHighGlobalChain = maxGlobal;
            return minGlobal <= maxGlobal - 0.001f
                && math.isfinite(minGlobal)
                && math.isfinite(maxGlobal);
        }

        public static bool IsCapReferenceNode(EntityManager entityManager, Entity node)
        {
            if (node == Entity.Null || !entityManager.Exists(node))
            {
                return false;
            }

            if (entityManager.HasComponent<Roundabout>(node))
            {
                return true;
            }

            return entityManager.TryGetBuffer(node, true, out DynamicBuffer<ConnectedEdge> connections)
                && connections.Length >= AdrTrafficSignDetectorTunables.ComplexJunctionMinLegs;
        }

        public static void CollectInteriorCapReferenceSpanMeters(
            EntityManager entityManager,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            int spanIndex,
            List<float> capMetersSortedAscending)
        {
            capMetersSortedAscending.Clear();
            var seenNodes = new HashSet<Entity>();
            float spanEnd = GetAdvisorySpanLengthMeters(segments, spanIndex);
            for (int i = 0; i < segments.Count; i++)
            {
                var seg = segments[i];
                if (seg.AdvisorySpanIndex != spanIndex)
                {
                    continue;
                }

                if (AdrTrafficSignChainGeometryUtil.TryGetChainEndNode(entityManager, seg, out Entity endNode)
                    && seenNodes.Add(endNode)
                    && IsCapReferenceNode(entityManager, endNode))
                {
                    float atEnd = seg.RunLocalChainEndMeters;
                    if (atEnd < spanEnd - 0.01f)
                    {
                        capMetersSortedAscending.Add(atEnd);
                    }
                }
            }

            capMetersSortedAscending.Sort();
        }

        public static bool TryGetPreviousCapReferenceSpanLocal(
            EntityManager entityManager,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            int spanIndex,
            float conditionSpanLocal,
            bool searchBelowCondition,
            out float capSpanLocal)
        {
            capSpanLocal = 0f;
            var caps = new List<float>(8);
            CollectInteriorCapReferenceSpanMeters(entityManager, segments, spanIndex, caps);

            if (searchBelowCondition)
            {
                float best = -1f;
                for (int i = 0; i < caps.Count; i++)
                {
                    if (caps[i] < conditionSpanLocal - 0.01f)
                    {
                        best = math.max(best, caps[i]);
                    }
                }

                if (best >= 0f)
                {
                    capSpanLocal = best;
                    return true;
                }

                if (conditionSpanLocal > 0.01f)
                {
                    capSpanLocal = 0f;
                    return true;
                }

                return false;
            }

            float spanEnd = GetAdvisorySpanLengthMeters(segments, spanIndex);
            float bestAbove = float.MaxValue;
            for (int i = 0; i < caps.Count; i++)
            {
                if (caps[i] > conditionSpanLocal + 0.01f)
                {
                    bestAbove = math.min(bestAbove, caps[i]);
                }
            }

            if (bestAbove < float.MaxValue - 1f)
            {
                capSpanLocal = bestAbove;
                return true;
            }

            if (conditionSpanLocal < spanEnd - 0.01f)
            {
                capSpanLocal = spanEnd;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Upstream/downstream members are consecutive oriented segments at <paramref name="node"/> on the walk.
        /// </summary>
        public static bool TryGetOrientedAdjacentSegmentIndicesAtNode(
            EntityManager entityManager,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            Entity upstreamEdge,
            Entity downstreamEdge,
            Entity node,
            out int upstreamIndex,
            out int downstreamIndex)
        {
            upstreamIndex = -1;
            downstreamIndex = -1;
            if (node == Entity.Null || upstreamEdge == Entity.Null || downstreamEdge == Entity.Null)
            {
                return false;
            }

            for (int i = 0; i < segments.Count; i++)
            {
                if (segments[i].Edge == upstreamEdge
                    && AdrTrafficSignChainGeometryUtil.TryGetChainEndNode(entityManager, segments[i], out Entity end)
                    && end == node)
                {
                    upstreamIndex = i;
                }

                if (segments[i].Edge == downstreamEdge
                    && AdrTrafficSignChainGeometryUtil.TryGetChainStartNode(entityManager, segments[i], out Entity start)
                    && start == node)
                {
                    downstreamIndex = i;
                }
            }

            if (upstreamIndex < 0 || downstreamIndex < 0 || downstreamIndex != upstreamIndex + 1)
            {
                return false;
            }

            return AdrTrafficSignChainGeometryUtil.TryGetOrientedMemberJoint(
                entityManager,
                segments[upstreamIndex],
                segments[downstreamIndex],
                out _);
        }

        public static bool RawAndApproachShareRun(
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            in AdrTrafficSignRawCandidate raw)
        {
            if (!TryGetConnectivityRunIndexAtGlobalChain(segments, raw.ConditionChainMeter, out int condRun))
            {
                return false;
            }

            if (raw.ApproachMemberEdge == Entity.Null)
            {
                return true;
            }

            for (int i = 0; i < segments.Count; i++)
            {
                if (segments[i].Edge == raw.ApproachMemberEdge)
                {
                    return segments[i].ContiguousRunIndex == condRun;
                }
            }

            return false;
        }
    }
}