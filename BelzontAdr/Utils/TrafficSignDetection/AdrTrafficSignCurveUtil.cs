using BelzontAdr.Utils.AggregateMarker;
using Colossal.Entities;
using Colossal.Mathematics;
using Game.Net;
using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;

namespace BelzontAdr
{
    /// <summary>Curve / winding / S-curve detectors (RefsLibrary doc 17, MBST A-1 … A-5).</summary>
    public static class AdrTrafficSignCurveUtil
    {
        private enum CurveSeverity
        {
            None = 0,
            StandardA2 = 1,
            SharpA1 = 2,
        }

        private struct CurveEpisode
        {
            public Entity Edge;
            public float StartAlongEdge;
            /// <summary>Last in-curve arc length on the member edge (chain gap uses <see cref="EndChain"/>).</summary>
            public float EndAlongEdge;
            public float StartChain;
            /// <summary>Chain meter at last in-curve sample; straight tangent to the next curve begins after this.</summary>
            public float EndChain;
            public float StartCurvePos;
            public bool TurnLeft;
            public float RadiusMeters;
            public float AlphaDeg;
            public CurveSeverity Severity;
        }

        private struct CollapsedLeg
        {
            public CurveEpisode Episode;
            public int SourceStart;
            public int SourceEnd;
        }

        public static void CollectRawCandidates(
            EntityManager entityManager,
            in AdrTrafficSignWalkContext walk,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            List<AdrTrafficSignRawCandidate> output)
        {
            if (segments.Count == 0)
            {
                return;
            }

            var episodes = new List<CurveEpisode>(16);
            for (int s = 0; s < segments.Count; s++)
            {
                var segment = segments[s];
                ExtractEpisodesOnEdge(entityManager, in segment, episodes);
            }

            if (episodes.Count == 0)
            {
                return;
            }

            episodes.Sort((a, b) => a.StartChain.CompareTo(b.StartChain));
            CoalesceSameSideEpisodes(entityManager, segments, episodes);
            ResolveChainsAndEmit(entityManager, segments, episodes, output);
        }

        /// <summary>
        /// Straight tangent between curve episodes; excludes connector member spans at lane-count splits when
        /// curved legs touch segment ends (composition re-segmentation along one bend).
        /// </summary>
        private static bool ComputeChainTangentGap(
            EntityManager entityManager,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            in CurveEpisode prev,
            in CurveEpisode next,
            out float gap)
        {
            gap = next.StartChain - prev.EndChain;
            if (gap <= 0f)
            {
                return true;
            }

            int iSeg = AdrTrafficSignChainGeometryUtil.FindMemberSegmentIndexAtChain(segments, prev.EndChain);
            int jSeg = AdrTrafficSignChainGeometryUtil.FindMemberSegmentIndexAtChain(segments, next.StartChain);
            if (iSeg < 0 || jSeg < 0 || jSeg <= iSeg)
            {
                return true;
            }


            float boundarySlack = AdrTrafficSignDetectorTunables.SampleStepMeters + 1f;
            bool prevAtEnd = prev.EndChain >= segments[iSeg].ChainEndMeters - boundarySlack;
            bool nextAtStart = next.StartChain <= segments[jSeg].ChainStartMeters + boundarySlack;
            if (!prevAtEnd || !nextAtStart)
            {
                return true;
            }

            bool laneSplitAlongRoute = false;
            for (int s = iSeg; s < jSeg; s++)
            {
                if (segments[s].EndingIsCrossing) return false;
                if (AdrTrafficSignChainGeometryUtil.HasLaneCountChangeBetweenSegments(
                    entityManager, segments[s], segments[s + 1]))
                {
                    laneSplitAlongRoute = true;
                    break;
                }
            }

            if (!laneSplitAlongRoute)
            {
                return true;
            }

            float connector = 0f;
            for (int s = iSeg + 1; s < jSeg; s++)
            {
                connector += segments[s].LengthMeters;
            }

            float tail = math.max(0f, segments[iSeg].ChainEndMeters - prev.EndChain);
            float head = math.max(0f, next.StartChain - segments[jSeg].ChainStartMeters);
            gap = math.max(0f, gap - tail - head - connector);
            return true;
        }

        private static void ExtractEpisodesOnEdge(
            EntityManager entityManager,
            in AdrTrafficSignMemberSegment segment,
            List<CurveEpisode> output)
        {
            if (segment.LengthMeters < AdrTrafficSignDetectorTunables.MinCurveLengthMeters
                || !entityManager.TryGetComponent(segment.Edge, out Curve curve))
            {
                return;
            }

            float step = math.clamp(
                AdrTrafficSignDetectorTunables.SampleStepMeters,
                5f,
                segment.LengthMeters * 0.25f);
            int sampleCount = math.max(2, (int)math.ceil(segment.LengthMeters / step) + 1);
            var headings = new float[sampleCount];
            var distances = new float[sampleCount];
            for (int i = 0; i < sampleCount; i++)
            {
                float s = i == sampleCount - 1 ? segment.LengthMeters : i * step;
                distances[i] = s;
                float t = segment.LengthMeters > 0.001f ? s / segment.LengthMeters : 0f;
                if (segment.IsReversedOnChain)
                {
                    t = 1f - t;
                }

                float2 tan = MathUtils.Tangent(curve.m_Bezier, t).xz;
                headings[i] = math.atan2(tan.y, tan.x);
            }

            UnwrapHeadings(headings);
            TryExtractEpisodesFromSamples(entityManager, segment, headings, distances, step, output);
        }

        private static void TryExtractEpisodesFromSamples(
            EntityManager entityManager,
            in AdrTrafficSignMemberSegment segment,
            float[] headings,
            float[] distances,
            float step,
            List<CurveEpisode> output)
        {
            if (headings.Length < 3)
            {
                return;
            }

            bool inCurve = false;
            int curveStartIndex = 0;
            int lastHighKappaIndex = 0;
            int lowKappaRun = 0;
            const int exitLowKappaSamples = 2;

            for (int i = 0; i < headings.Length - 1; i++)
            {
                float kappa = (headings[i + 1] - headings[i]) / math.max(step, 0.001f);
                float absK = math.abs(kappa);
                bool high = absK >= AdrTrafficSignDetectorTunables.KappaCurveEnterRadPerMeter;

                if (!inCurve)
                {
                    if (high)
                    {
                        inCurve = true;
                        curveStartIndex = i;
                        lastHighKappaIndex = i;
                        lowKappaRun = 0;
                    }

                    continue;
                }

                if (high)
                {
                    lastHighKappaIndex = i;
                    lowKappaRun = 0;
                    continue;
                }

                if (absK < AdrTrafficSignDetectorTunables.KappaCurveExitRadPerMeter)
                {
                    lowKappaRun++;
                    if (lowKappaRun >= exitLowKappaSamples)
                    {
                        // EndChain = last in-curve sample (tangent for chaining starts after this point).
                        TryFinalizeEpisode(
                            entityManager,
                            segment,
                            headings,
                            distances,
                            curveStartIndex,
                            lastHighKappaIndex,
                            output);
                        inCurve = false;
                        lowKappaRun = 0;
                    }
                }
                else
                {
                    lowKappaRun = 0;
                }
            }

            if (inCurve)
            {
                int curveEndIndex = lastHighKappaIndex > curveStartIndex
                    ? lastHighKappaIndex
                    : headings.Length - 1;
                TryFinalizeEpisode(
                    entityManager,
                    segment,
                    headings,
                    distances,
                    curveStartIndex,
                    curveEndIndex,
                    output);
            }
        }

        private static void TryFinalizeEpisode(
            EntityManager entityManager,
            in AdrTrafficSignMemberSegment segment,
            float[] headings,
            float[] distances,
            int startIndex,
            int endIndex,
            List<CurveEpisode> output)
        {
            if (endIndex <= startIndex || segment.EndingIsCrossing || segment.StartIsCrossing)
            {
                return;
            }

            float hazardStart = distances[startIndex];
            float hazardEnd = distances[endIndex];
            if (hazardEnd - hazardStart < 5f)
            {
                return;
            }

            float maxKappa = 0f;
            float netDelta = headings[endIndex] - headings[startIndex];
            for (int i = startIndex; i < endIndex; i++)
            {
                float step = distances[i + 1] - distances[i];
                if (step < 0.001f)
                {
                    continue;
                }

                float kappa = math.abs((headings[i + 1] - headings[i]) / step);
                if (kappa > maxKappa)
                {
                    maxKappa = kappa;
                }
            }

            float alphaDeg = math.degrees(math.abs(netDelta));
            float radius = maxKappa > 0.0001f ? 1f / maxKappa : float.PositiveInfinity;
            CurveSeverity severity = ClassifySingleCurve(radius, alphaDeg);
            if (severity == CurveSeverity.None)
            {
                return;
            }

            // atan2 on tangent.xz: increasing θ along +chain = counter-clockwise (Y-up) = left; flip when signable flow opposes +chain.
            bool turnLeft = netDelta > 0f;
            if (IsSignableTrafficAgainstChainNumbering(entityManager, in segment))
            {
                turnLeft = !turnLeft;
            }

            float startT = segment.LengthMeters > 0.001f ? hazardStart / segment.LengthMeters : 0f;
            if (segment.IsReversedOnChain)
            {
                startT = 1f - startT;
            }

            output.Add(new CurveEpisode
            {
                Edge = segment.Edge,
                StartAlongEdge = hazardStart,
                EndAlongEdge = hazardEnd,
                StartChain = segment.ChainStartMeters + hazardStart,
                EndChain = segment.ChainStartMeters + hazardEnd,
                StartCurvePos = startT,
                TurnLeft = turnLeft,
                RadiusMeters = radius,
                AlphaDeg = alphaDeg,
                Severity = severity,
            });
        }

        /// <summary>
        /// Early merge: same direction, short tangent, both legs signable (A-1 or A-2); combined R/α re-classified.
        /// </summary>
        private static void CoalesceSameSideEpisodes(
            EntityManager entityManager,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            List<CurveEpisode> episodes)
        {
            if (episodes.Count < 2)
            {
                return;
            }

            var merged = new List<CurveEpisode>(episodes.Count);
            CurveEpisode current = episodes[0];
            for (int i = 1; i < episodes.Count; i++)
            {
                CurveEpisode next = episodes[i];
                if (!ComputeChainTangentGap(entityManager, segments, current, next, out float gap))
                {
                    return;
                }
                if (ShouldCoalesceSameSide(entityManager, segments, current, next, gap))
                {
                    current = MergeEpisodes(current, next);
                }
                else
                {
                    merged.Add(current);
                    current = next;
                }
            }

            merged.Add(current);
            episodes.Clear();
            episodes.AddRange(merged);
        }

        private static bool ShouldCoalesceSameSide(
            EntityManager entityManager,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            in CurveEpisode prev,
            in CurveEpisode next,
            float gapMeters)
        {
            if (gapMeters >= AdrTrafficSignDetectorTunables.CurveChainTangentMaxMeters
                || prev.TurnLeft != next.TurnLeft
                || !AdrTrafficSignChainRunUtil.ShareAdvisorySpan(segments, prev.StartChain, next.StartChain)
                || AdrTrafficSignChainRunUtil.CapReferenceLiesBetweenChainMeters(
                    entityManager,
                    segments,
                    prev.EndChain,
                    next.StartChain))
            {
                return false;
            }

            return prev.Severity != CurveSeverity.None && next.Severity != CurveSeverity.None;
        }

        private static CurveEpisode MergeEpisodeRange(List<CurveEpisode> episodes, int start, int end)
        {
            CurveEpisode acc = episodes[start];
            for (int i = start + 1; i <= end; i++)
            {
                acc = MergeEpisodes(acc, episodes[i]);
            }

            return acc;
        }

        private static CurveEpisode MergeEpisodes(in CurveEpisode first, in CurveEpisode last)
        {
            float radius = math.min(first.RadiusMeters, last.RadiusMeters);
            float alpha = first.AlphaDeg + last.AlphaDeg;
            return new CurveEpisode
            {
                Edge = first.Edge,
                StartAlongEdge = first.StartAlongEdge,
                EndAlongEdge = last.EndAlongEdge,
                StartChain = first.StartChain,
                EndChain = last.EndChain,
                StartCurvePos = first.StartCurvePos,
                TurnLeft = first.TurnLeft,
                RadiusMeters = radius,
                AlphaDeg = alpha,
                Severity = ClassifySingleCurve(radius, alpha),
            };
        }

        /// <summary>MBST Vol. II — single-curve A-1 vs A-2 from R (m) and central deflection α (°).</summary>
        private static CurveSeverity ClassifySingleCurve(float radiusMeters, float alphaDeg)
        {
            if (radiusMeters >= AdrTrafficSignDetectorTunables.RadiusNoSignMinMeters
                || alphaDeg < AdrTrafficSignDetectorTunables.AlphaIgnoreDeg)
            {
                return CurveSeverity.None;
            }

            if ((radiusMeters > AdrTrafficSignDetectorTunables.RadiusA1MaxMeters
                    && radiusMeters < AdrTrafficSignDetectorTunables.RadiusGentleMaxMeters
                    && alphaDeg > AdrTrafficSignDetectorTunables.AlphaA1MinDeg)
                || (radiusMeters <= AdrTrafficSignDetectorTunables.RadiusA1MaxMeters
                    && alphaDeg > AdrTrafficSignDetectorTunables.AlphaA1MinAtShortRadiusDeg))
            {
                return CurveSeverity.SharpA1;
            }

            if ((radiusMeters >= AdrTrafficSignDetectorTunables.RadiusGentleMaxMeters
                    && radiusMeters < AdrTrafficSignDetectorTunables.RadiusNoSignMinMeters
                    && alphaDeg <= AdrTrafficSignDetectorTunables.AlphaA2LongRadiusMaxDeg)
                || (radiusMeters >= AdrTrafficSignDetectorTunables.RadiusA1MaxMeters
                    && radiusMeters < AdrTrafficSignDetectorTunables.RadiusGentleMaxMeters
                    && alphaDeg >= AdrTrafficSignDetectorTunables.AlphaA2MidBandMinDeg
                    && alphaDeg <= AdrTrafficSignDetectorTunables.AlphaA1MinDeg))
            {
                return CurveSeverity.StandardA2;
            }

            return CurveSeverity.None;
        }

        private static void ResolveChainsAndEmit(
            EntityManager entityManager,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            List<CurveEpisode> episodes,
            List<AdrTrafficSignRawCandidate> output)
        {
            int index = 0;
            while (index < episodes.Count)
            {
                int chainEnd = index;
                while (chainEnd + 1 < episodes.Count)
                {

                    if (!ComputeChainTangentGap(entityManager, segments, episodes[chainEnd], episodes[chainEnd + 1], out float gap)
                        || gap >= AdrTrafficSignDetectorTunables.CurveChainTangentMaxMeters
                        || !AdrTrafficSignChainRunUtil.ShareAdvisorySpan(
                            segments,
                            episodes[chainEnd].StartChain,
                            episodes[chainEnd + 1].StartChain)
                        || AdrTrafficSignChainRunUtil.CapReferenceLiesBetweenChainMeters(
                            entityManager,
                            segments,
                            episodes[chainEnd].EndChain,
                            episodes[chainEnd + 1].StartChain))
                    {
                        break;
                    }

                    chainEnd++;
                }

                EmitGapConnectedGroup(entityManager, segments, episodes, index, chainEnd, output);
                index = chainEnd + 1;
            }
        }

        private static void BuildSameSideCollapsed(
            List<CurveEpisode> episodes,
            int start,
            int end,
            List<CollapsedLeg> legs)
        {
            legs.Clear();
            int i = start;
            while (i <= end)
            {
                int j = i;
                while (j < end && episodes[j + 1].TurnLeft == episodes[i].TurnLeft)
                {
                    j++;
                }

                legs.Add(new CollapsedLeg
                {
                    Episode = MergeEpisodeRange(episodes, i, j),
                    SourceStart = i,
                    SourceEnd = j,
                });
                i = j + 1;
            }
        }

        private static bool LegsAlternate(List<CollapsedLeg> legs, int start, int end)
        {
            for (int i = start + 1; i <= end; i++)
            {
                if (legs[i].Episode.TurnLeft == legs[i - 1].Episode.TurnLeft)
                {
                    return false;
                }
            }

            return true;
        }

        private static void EmitGapConnectedGroup(
            EntityManager entityManager,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            List<CurveEpisode> episodes,
            int start,
            int end,
            List<AdrTrafficSignRawCandidate> output)
        {
            var legs = new List<CollapsedLeg>(end - start + 1);
            BuildSameSideCollapsed(episodes, start, end, legs);
            if (legs.Count == 0)
            {
                return;
            }

            if (legs.Count == 1)
            {
                EmitSingleCurve(entityManager, segments, legs[0].Episode, output);
                return;
            }

            if (LegsAlternate(legs, 0, legs.Count - 1))
            {
                if (legs.Count >= 3)
                {
                    EmitWindingChainCollapsed(entityManager, segments, episodes, legs, 0, legs.Count - 1, output);
                }
                else
                {
                    EmitTwoCurvePair(entityManager, segments, legs[0].Episode, legs[1].Episode, output);
                }

                return;
            }

            int p = 0;
            while (p < legs.Count)
            {
                int q = p;
                while (q + 1 < legs.Count && legs[q].Episode.TurnLeft != legs[q + 1].Episode.TurnLeft)
                {
                    q++;
                }

                int runLen = q - p + 1;
                if (runLen >= 3 && LegsAlternate(legs, p, q))
                {
                    EmitWindingChainCollapsed(entityManager, segments, episodes, legs, p, q, output);
                    p = q + 1;
                }
                else if (runLen >= 2 && legs[p].Episode.TurnLeft != legs[q].Episode.TurnLeft)
                {
                    EmitTwoCurvePair(entityManager, segments, legs[p].Episode, legs[q].Episode, output);
                    p = q + 1;
                }
                else
                {
                    int s = p;
                    while (s + 1 < legs.Count && legs[s + 1].Episode.TurnLeft == legs[p].Episode.TurnLeft)
                    {
                        s++;
                    }

                    CurveEpisode merged = legs[p].Episode;
                    for (int k = p + 1; k <= s; k++)
                    {
                        merged = MergeEpisodes(merged, legs[k].Episode);
                    }

                    EmitSingleCurve(entityManager, segments, merged, output);
                    p = s + 1;
                }
            }
        }

        private static void EmitTwoCurvePair(
            EntityManager entityManager,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            in CurveEpisode first,
            in CurveEpisode second,
            List<AdrTrafficSignRawCandidate> output)
        {
            CurveEpisode firstEp = first;
            CurveEpisode secondEp = second;
            bool anySharp = firstEp.Severity == CurveSeverity.SharpA1
                || secondEp.Severity == CurveSeverity.SharpA1;
            bool bothStandard = firstEp.Severity == CurveSeverity.StandardA2
                && secondEp.Severity == CurveSeverity.StandardA2;

            if (anySharp || bothStandard)
            {
                Entity edge = firstEp.Edge;
                ForEachSignableTravelDirection(
                    entityManager,
                    segments,
                    edge,
                    (travel, againstNumbering) =>
                    {
                        var travelFirst = againstNumbering ? secondEp : firstEp;
                        var travelLast = againstNumbering ? firstEp : secondEp;
                        GetCompositeTrafficSpan(againstNumbering, in travelFirst, in travelLast, out float spanStart, out float spanEnd);
                        bool firstCurveLeft = DriverTurnLeft(in travelFirst, againstNumbering, entityManager, edge);
                        MbstWarningSignCode code = anySharp
                            ? firstCurveLeft
                                ? MbstWarningSignCode.A4a_CurvaAcentuadaSEsquerda
                                : MbstWarningSignCode.A4b_CurvaAcentuadaSDireita
                            : firstCurveLeft
                                ? MbstWarningSignCode.A5a_SCurvaEsquerda
                                : MbstWarningSignCode.A5b_SCurvaDireita;
                        AppendSpanCandidate(
                            entityManager,
                            segments,
                            code,
                            travelFirst,
                            spanStart,
                            spanEnd,
                            travel,
                            output);
                    });
                return;
            }

            EmitSingleCurve(entityManager, segments, firstEp, output);
            EmitSingleCurve(entityManager, segments, secondEp, output);
        }

        private static void EmitWindingChainCollapsed(
            EntityManager entityManager,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            List<CurveEpisode> sourceEpisodes,
            List<CollapsedLeg> legs,
            int legStart,
            int legEnd,
            List<AdrTrafficSignRawCandidate> output)
        {
            var first = legs[legStart].Episode;
            var last = legs[legEnd].Episode;

            ForEachSignableTravelDirection(
                entityManager,
                segments,
                first.Edge,
                (travel, againstNumbering) =>
                {
                    var travelFirst = againstNumbering ? last : first;
                    var travelLast = againstNumbering ? first : last;
                    bool firstCurveLeft = DriverTurnLeft(in travelFirst, againstNumbering, entityManager, first.Edge);
                    MbstWarningSignCode winding = firstCurveLeft
                        ? MbstWarningSignCode.A3a_PistaSinuosaEsquerda
                        : MbstWarningSignCode.A3b_PistaSinuosaDireita;
                    GetCompositeTrafficSpan(againstNumbering, in travelFirst, in travelLast, out float spanStart, out float spanEnd);
                    AppendSpanCandidate(
                        entityManager,
                        segments,
                        winding,
                        travelFirst,
                        spanStart,
                        spanEnd,
                        travel,
                        output);

                    float travelWindingStart = againstNumbering ? spanStart : first.StartChain;
                    int trafficFirstLeg = againstNumbering ? legEnd : legStart;
                    var firstLegEpisode = legs[trafficFirstLeg].Episode;
                    var passedFirstLag = false;
                    for (int leg = legStart; leg <= legEnd; leg++)
                    {
                        if (leg == trafficFirstLeg || (!passedFirstLag && sourceEpisodes[legs[leg].SourceStart].TurnLeft == sourceEpisodes[legs[trafficFirstLeg].SourceStart].TurnLeft))
                        {
                            continue;
                        }

                        passedFirstLag = true;

                        for (int i = legs[leg].SourceStart; i <= legs[leg].SourceEnd; i++)
                        {
                            if (sourceEpisodes[i].Severity != CurveSeverity.SharpA1)
                            {
                                continue;
                            }

                            float floor = ComputeWindingSharpPlacementMinChain(
                                sourceEpisodes, legs, legStart, legEnd, i, travelWindingStart);
                            EmitSingleCurveOneTravel(
                                entityManager,
                                segments,
                                sourceEpisodes[i],
                                floor,
                                travel,
                                againstNumbering,
                                output);
                        }
                    }

                    SuppressSinglesOnWindingFirstLeg(output, travel, in firstLegEpisode);
                });
        }

        /// <summary>
        /// A-3 covers the first leg along travel — strip any A-1 / A-2 singles on that leg (including from an earlier gap group).
        /// </summary>
        private static void SuppressSinglesOnWindingFirstLeg(
            List<AdrTrafficSignRawCandidate> output,
            AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection travel,
            in CurveEpisode firstLegEpisode)
        {
            float lo = math.min(firstLegEpisode.StartChain, firstLegEpisode.EndChain);
            float hi = math.max(firstLegEpisode.StartChain, firstLegEpisode.EndChain);
            for (int i = output.Count - 1; i >= 0; i--)
            {
                var raw = output[i];
                if (raw.TravelDirection != travel
                    || raw.AnchorKind != TrafficSignAnchorKind.EdgeCurve
                    || !IsSingleCurvePlate(raw.SignCode))
                {
                    continue;
                }

                if (raw.ConditionChainMeter < lo - 0.01f || raw.ConditionChainMeter > hi + 0.01f)
                {
                    continue;
                }

                output.RemoveAt(i);
            }
        }

        private static bool IsSingleCurvePlate(MbstWarningSignCode code)
            => code is MbstWarningSignCode.A1a_CurvaAcentuadaEsquerda
                or MbstWarningSignCode.A1b_CurvaAcentuadaDireita
                or MbstWarningSignCode.A2a_CurvaEsquerda
                or MbstWarningSignCode.A2b_CurvaDireita;

        private static float ComputeWindingSharpPlacementMinChain(
            List<CurveEpisode> sourceEpisodes,
            List<CollapsedLeg> legs,
            int legStart,
            int legEnd,
            int sharpEpisodeIndex,
            float windingStartChain)
        {
            var sharp = sourceEpisodes[sharpEpisodeIndex];
            int rangeStart = legs[legStart].SourceStart;
            int rangeEnd = legs[legEnd].SourceEnd;
            float prevCurveEnd = -1f;
            for (int j = rangeStart; j < sharpEpisodeIndex && j <= rangeEnd; j++)
            {
                var ep = sourceEpisodes[j];
                if (ep.EndChain < sharp.StartChain - 0.01f)
                {
                    prevCurveEnd = math.max(prevCurveEnd, ep.EndChain);
                }
            }

            return prevCurveEnd > 0.001f ? prevCurveEnd : windingStartChain;
        }

        private static void EmitSingleCurve(
            EntityManager entityManager,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            in CurveEpisode ep,
            List<AdrTrafficSignRawCandidate> output)
            => EmitSingleCurve(entityManager, segments, ep, 0f, output);

        private static void EmitSingleCurve(
            EntityManager entityManager,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            in CurveEpisode ep,
            float placementMinChainMeter,
            List<AdrTrafficSignRawCandidate> output)
        {
            CurveEpisode episode = ep;
            ForEachSignableTravelDirection(
                entityManager,
                segments,
                episode.Edge,
                (travel, againstNumbering) => EmitSingleCurveOneTravel(
                    entityManager,
                    segments,
                    episode,
                    placementMinChainMeter,
                    travel,
                    againstNumbering,
                    output));
        }

        private static void EmitSingleCurveOneTravel(
            EntityManager entityManager,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            in CurveEpisode ep,
            float placementMinChainMeter,
            AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection travel,
            bool againstNumbering,
            List<AdrTrafficSignRawCandidate> output)
        {
            bool turnLeft = DriverTurnLeft(in ep, againstNumbering, entityManager, ep.Edge);
            MbstWarningSignCode code = ep.Severity switch
            {
                CurveSeverity.SharpA1 => turnLeft
                    ? MbstWarningSignCode.A1a_CurvaAcentuadaEsquerda
                    : MbstWarningSignCode.A1b_CurvaAcentuadaDireita,
                CurveSeverity.StandardA2 => turnLeft
                    ? MbstWarningSignCode.A2a_CurvaEsquerda
                    : MbstWarningSignCode.A2b_CurvaDireita,
                _ => MbstWarningSignCode.None,
            };

            if (code == MbstWarningSignCode.None)
            {
                return;
            }

            BuildConditionForTravel(in ep, segments, againstNumbering, out float curvePos, out float conditionStart, out float conditionEnd);

            var raw = AdrTrafficSignRawCandidate.AtChainSpan(
                code,
                TrafficSignAnchorKind.EdgeCurve,
                ep.Edge,
                curvePos,
                conditionStart,
                conditionEnd,
                travel);
            if (placementMinChainMeter > 0.001f)
            {
                raw.PlacementMinChainMeter = placementMinChainMeter;
            }

            output.Add(raw);
        }

        private static void AppendSpanCandidate(
            EntityManager entityManager,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            MbstWarningSignCode code,
            in CurveEpisode anchorEpisode,
            float chainSpanStart,
            float chainSpanEnd,
            AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection travel,
            List<AdrTrafficSignRawCandidate> output)
        {
            bool againstNumbering = travel == AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AgainstChain;
            float conditionStart = chainSpanStart;
            float conditionEnd = chainSpanEnd;

            if (TryFindSegment(segments, anchorEpisode.Edge, out var segment))
            {
                float along = againstNumbering ? anchorEpisode.EndAlongEdge : anchorEpisode.StartAlongEdge;
                CurvePosAtAlongEdge(segment, along, out float curvePos);
                output.Add(AdrTrafficSignRawCandidate.AtChainSpan(
                    code,
                    TrafficSignAnchorKind.EdgeCurve,
                    anchorEpisode.Edge,
                    curvePos,
                    conditionStart,
                    conditionEnd,
                    travel));
                return;
            }

            output.Add(AdrTrafficSignRawCandidate.AtChainSpan(
                code,
                TrafficSignAnchorKind.EdgeCurve,
                anchorEpisode.Edge,
                anchorEpisode.StartCurvePos,
                conditionStart,
                conditionEnd,
                travel));
        }

        private static void ForEachSignableTravelDirection(
            EntityManager entityManager,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            Entity edge,
            System.Action<AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection, bool> emit)
        {
            if (!TryFindSegment(segments, edge, out var segment))
            {
                emit(AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain, false);
                return;
            }

            var section = AdrAggregateMarkerPoseUtil.AnalyzeCrossSection(entityManager, edge);
            if (!section.IsOneWay)
            {
                emit(AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain, false);
                emit(AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AgainstChain, true);
                return;
            }

            bool trafficIncreases = AdrTrafficSignChainGeometryUtil.TrafficFlowsWithIncreasingChain(entityManager, segment);
            if (trafficIncreases)
            {
                emit(AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain, false);
            }
            else
            {
                emit(AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AgainstChain, true);
            }
        }

        private static bool IsTwoWayEdge(EntityManager entityManager, Entity edge)
        {
            return !AdrAggregateMarkerPoseUtil.AnalyzeCrossSection(entityManager, edge).IsOneWay;
        }

        private static bool DriverTurnLeft(
            in CurveEpisode ep,
            bool againstNumbering,
            EntityManager entityManager,
            Entity edge)
            => againstNumbering && IsTwoWayEdge(entityManager, edge) ? !ep.TurnLeft : ep.TurnLeft;

        private static void BuildConditionForTravel(
            in CurveEpisode ep,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            bool againstNumbering,
            out float curvePos,
            out float conditionStart,
            out float conditionEnd)
        {
            float orientedLow = math.min(ep.StartChain, ep.EndChain);
            float orientedHigh = math.max(ep.StartChain, ep.EndChain);
            var travel = againstNumbering
                ? AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AgainstChain
                : AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain;
            AdrTrafficSignChainGeometryUtil.BuildOrientedChainSpanConditionForTravel(
                orientedLow,
                orientedHigh,
                travel,
                out conditionStart,
                out conditionEnd);

            if (AdrTrafficSignChainGeometryUtil.TryGetCurvePosAtGlobalChainOnWalk(
                    segments,
                    conditionStart,
                    out _,
                    out curvePos))
            {
                return;
            }

            if (!againstNumbering)
            {
                curvePos = ep.StartCurvePos;
                return;
            }

            if (TryFindSegment(segments, ep.Edge, out var segment))
            {
                CurvePosAtAlongEdge(segment, ep.EndAlongEdge, out curvePos);
            }
            else
            {
                curvePos = ep.StartCurvePos;
            }
        }

        /// <summary>
        /// One-way where allowed travel opposes aggregate +chain: hazard entry/exit and a/b follow drivers, not chain walk.
        /// </summary>
        private static bool IsSignableTrafficAgainstChainNumbering(
            EntityManager entityManager,
            in AdrTrafficSignMemberSegment segment)
        {
            var section = AdrAggregateMarkerPoseUtil.AnalyzeCrossSection(entityManager, segment.Edge);
            if (!section.IsOneWay)
            {
                return false;
            }

            return !AdrTrafficSignChainGeometryUtil.TrafficFlowsWithIncreasingChain(entityManager, segment);
        }

        private static bool IsSignableTrafficAgainstChainNumbering(
            EntityManager entityManager,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            Entity edge)
        {
            if (!TryFindSegment(segments, edge, out var segment))
            {
                return false;
            }

            var section = AdrAggregateMarkerPoseUtil.AnalyzeCrossSection(entityManager, edge);
            if (!section.IsOneWay)
            {
                return false;
            }

            return !AdrTrafficSignChainGeometryUtil.TrafficFlowsWithIncreasingChain(entityManager, segment);
        }

        private static bool TryFindSegment(
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            Entity edge,
            out AdrTrafficSignMemberSegment segment)
        {
            for (int i = 0; i < segments.Count; i++)
            {
                if (segments[i].Edge == edge)
                {
                    segment = segments[i];
                    return true;
                }
            }

            segment = default;
            return false;
        }

        private static void GetCompositeTrafficSpan(
            bool againstNumbering,
            in CurveEpisode travelFirst,
            in CurveEpisode travelLast,
            out float conditionStart,
            out float conditionEnd)
        {
            float orientedLow = math.min(travelFirst.StartChain, travelLast.EndChain);
            float orientedHigh = math.max(travelFirst.StartChain, travelLast.EndChain);
            var travel = againstNumbering
                ? AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AgainstChain
                : AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain;
            AdrTrafficSignChainGeometryUtil.BuildOrientedChainSpanConditionForTravel(
                orientedLow,
                orientedHigh,
                travel,
                out conditionStart,
                out conditionEnd);
        }

        private static void CurvePosAtAlongEdge(
            in AdrTrafficSignMemberSegment segment,
            float alongEdgeMeters,
            out float curvePos)
        {
            float t = segment.LengthMeters > 0.001f ? alongEdgeMeters / segment.LengthMeters : 0f;
            if (segment.IsReversedOnChain)
            {
                t = 1f - t;
            }

            curvePos = t;
        }

        private static void UnwrapHeadings(float[] headings)
        {
            for (int i = 1; i < headings.Length; i++)
            {
                float delta = headings[i] - headings[i - 1];
                if (delta > math.PI)
                {
                    headings[i] -= math.PI * 2f;
                }
                else if (delta < -math.PI)
                {
                    headings[i] += math.PI * 2f;
                }
            }
        }
    }
}