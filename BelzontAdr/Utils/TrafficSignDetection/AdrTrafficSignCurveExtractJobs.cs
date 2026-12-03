using Colossal.Entities;
using Colossal.Mathematics;
using Game.Net;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;
#if BURST
using Unity.Burst;
#endif

namespace BelzontAdr
{
    /// <summary>
    /// Burst episode extraction for <see cref="AdrTrafficSignCurveUtil"/> (per-member curve sampling).
    /// Main thread snapshots <see cref="Curve"/> beziers + traffic-against flags; coalesce/emit stay managed.
    /// </summary>
    public static class AdrTrafficSignCurveExtractJobs
    {
        public const int MaxSamplesPerSegment = 512;

        public struct SegmentCurveInput
        {
            public Entity Edge;
            public Bezier4x3 Bezier;
            public float LengthMeters;
            public float ChainStartMeters;
            public bool HasCurve;
            public bool IsReversedOnChain;
            public bool StartIsCrossing;
            public bool EndingIsCrossing;
            /// <summary>Precomputed signable-traffic-against-chain for this member.</summary>
            public bool SignableTrafficAgainstChain;
        }

        /// <summary>Blittable episode; severity matches CurveUtil private enum (0/1/2).</summary>
        public struct CurveEpisodeResult
        {
            public Entity Edge;
            public float StartAlongEdge;
            public float EndAlongEdge;
            public float StartChain;
            public float EndChain;
            public float StartCurvePos;
            public bool TurnLeft;
            public float RadiusMeters;
            public float AlphaDeg;
            public byte Severity;
        }

        public const byte SeverityNone = 0;
        public const byte SeverityStandardA2 = 1;
        public const byte SeveritySharpA1 = 2;

#if BURST
        [BurstCompile]
#endif
        public struct ExtractEpisodesJob : IJob
        {
            [ReadOnly] public NativeArray<SegmentCurveInput> Segments;
            public NativeList<CurveEpisodeResult> Episodes;

            public void Execute()
            {
                for (int index = 0; index < Segments.Length; index++)
                {
                    ExtractEpisodesOnSegment(Segments[index], ref Episodes);
                }
            }
        }

        /// <summary>
        /// Snapshot member curves + traffic flags, Burst-extract episodes into <paramref name="episodes"/>.
        /// </summary>
        public static void ExtractEpisodes(
            EntityManager entityManager,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            NativeList<CurveEpisodeResult> episodes)
        {
            episodes.Clear();
            if (segments == null || segments.Count == 0)
            {
                return;
            }

            var inputs = new NativeArray<SegmentCurveInput>(segments.Count, Allocator.TempJob);
            try
            {
                for (int s = 0; s < segments.Count; s++)
                {
                    AdrTrafficSignMemberSegment segment = segments[s];
                    var input = new SegmentCurveInput
                    {
                        Edge = segment.Edge,
                        LengthMeters = segment.LengthMeters,
                        ChainStartMeters = segment.ChainStartMeters,
                        IsReversedOnChain = segment.IsReversedOnChain,
                        StartIsCrossing = segment.StartIsCrossing,
                        EndingIsCrossing = segment.EndingIsCrossing,
                        HasCurve = false,
                        SignableTrafficAgainstChain = false,
                    };

                    if (segment.Edge != Entity.Null
                        && entityManager.HasComponent<Curve>(segment.Edge))
                    {
                        Curve curve = entityManager.GetComponentData<Curve>(segment.Edge);
                        input.HasCurve = true;
                        input.Bezier = curve.m_Bezier;
                        input.SignableTrafficAgainstChain =
                            AdrTrafficSignCurveUtil.ComputeSignableTrafficAgainstChainNumbering(
                                entityManager, in segment);
                    }

                    inputs[s] = input;
                }

                new ExtractEpisodesJob
                {
                    Segments = inputs,
                    Episodes = episodes,
                }.Schedule().Complete();
            }
            finally
            {
                inputs.Dispose();
            }
        }

        private static void ExtractEpisodesOnSegment(
            SegmentCurveInput segment,
            ref NativeList<CurveEpisodeResult> episodes)
        {
            if (!segment.HasCurve
                || segment.LengthMeters < AdrTrafficSignDetectorTunables.MinCurveLengthMeters)
            {
                return;
            }

            float step = math.clamp(
                AdrTrafficSignDetectorTunables.SampleStepMeters,
                5f,
                segment.LengthMeters * 0.25f);
            int sampleCount = math.max(2, (int)math.ceil(segment.LengthMeters / step) + 1);
            sampleCount = math.min(sampleCount, MaxSamplesPerSegment);

            var headings = new NativeArray<float>(sampleCount, Allocator.Temp);
            var distances = new NativeArray<float>(sampleCount, Allocator.Temp);
            try
            {
                for (int i = 0; i < sampleCount; i++)
                {
                    float s = i == sampleCount - 1 ? segment.LengthMeters : i * step;
                    distances[i] = s;
                    float t = segment.LengthMeters > 0.001f ? s / segment.LengthMeters : 0f;
                    if (segment.IsReversedOnChain)
                    {
                        t = 1f - t;
                    }

                    float2 tan = MathUtils.Tangent(segment.Bezier, t).xz;
                    headings[i] = math.atan2(tan.y, tan.x);
                }

                UnwrapHeadings(headings);
                TryExtractEpisodesFromSamples(in segment, headings, distances, step, ref episodes);
            }
            finally
            {
                headings.Dispose();
                distances.Dispose();
            }
        }

        private static void UnwrapHeadings(NativeArray<float> headings)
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

        private static void TryExtractEpisodesFromSamples(
            in SegmentCurveInput segment,
            NativeArray<float> headings,
            NativeArray<float> distances,
            float step,
            ref NativeList<CurveEpisodeResult> episodes)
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
                        TryFinalizeEpisode(
                            in segment,
                            headings,
                            distances,
                            curveStartIndex,
                            lastHighKappaIndex,
                            ref episodes);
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
                    in segment,
                    headings,
                    distances,
                    curveStartIndex,
                    curveEndIndex,
                    ref episodes);
            }
        }

        private static void TryFinalizeEpisode(
            in SegmentCurveInput segment,
            NativeArray<float> headings,
            NativeArray<float> distances,
            int startIndex,
            int endIndex,
            ref NativeList<CurveEpisodeResult> episodes)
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
                float sampleStep = distances[i + 1] - distances[i];
                if (sampleStep < 0.001f)
                {
                    continue;
                }

                float kappa = math.abs((headings[i + 1] - headings[i]) / sampleStep);
                if (kappa > maxKappa)
                {
                    maxKappa = kappa;
                }
            }

            float alphaDeg = math.degrees(math.abs(netDelta));
            float radius = maxKappa > 0.0001f ? 1f / maxKappa : float.PositiveInfinity;
            byte severity = ClassifySingleCurve(radius, alphaDeg);
            if (severity == SeverityNone)
            {
                return;
            }

            bool turnLeft = netDelta > 0f;
            if (segment.SignableTrafficAgainstChain)
            {
                turnLeft = !turnLeft;
            }

            float startT = segment.LengthMeters > 0.001f ? hazardStart / segment.LengthMeters : 0f;
            if (segment.IsReversedOnChain)
            {
                startT = 1f - startT;
            }

            episodes.Add(new CurveEpisodeResult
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

        private static byte ClassifySingleCurve(float radiusMeters, float alphaDeg)
        {
            if (radiusMeters >= AdrTrafficSignDetectorTunables.RadiusNoSignMinMeters
                || alphaDeg < AdrTrafficSignDetectorTunables.AlphaIgnoreDeg)
            {
                return SeverityNone;
            }

            if ((radiusMeters > AdrTrafficSignDetectorTunables.RadiusA1MaxMeters
                    && radiusMeters < AdrTrafficSignDetectorTunables.RadiusGentleMaxMeters
                    && alphaDeg > AdrTrafficSignDetectorTunables.AlphaA1MinDeg)
                || (radiusMeters <= AdrTrafficSignDetectorTunables.RadiusA1MaxMeters
                    && alphaDeg > AdrTrafficSignDetectorTunables.AlphaA1MinAtShortRadiusDeg))
            {
                return SeveritySharpA1;
            }

            if ((radiusMeters >= AdrTrafficSignDetectorTunables.RadiusGentleMaxMeters
                    && radiusMeters < AdrTrafficSignDetectorTunables.RadiusNoSignMinMeters
                    && alphaDeg <= AdrTrafficSignDetectorTunables.AlphaA2LongRadiusMaxDeg)
                || (radiusMeters >= AdrTrafficSignDetectorTunables.RadiusA1MaxMeters
                    && radiusMeters < AdrTrafficSignDetectorTunables.RadiusGentleMaxMeters
                    && alphaDeg >= AdrTrafficSignDetectorTunables.AlphaA2MidBandMinDeg
                    && alphaDeg <= AdrTrafficSignDetectorTunables.AlphaA1MinDeg))
            {
                return SeverityStandardA2;
            }

            return SeverityNone;
        }
    }
}
