using Colossal.Entities;
using Colossal.Mathematics;
using Game.Net;
using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;

namespace BelzontAdr
{
    /// <summary>Curve / winding / S-curve detectors (RefsLibrary doc 17).</summary>
    public static class AdrTrafficSignCurveUtil
    {
        private struct SpanDraft
        {
            public CtbWarningSignCode Code;
            public Entity StartEdge;
            public float StartChain;
            public float EndChain;
            public float StartCurvePos;
            public bool TurnLeftFirst;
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

            var drafts = new List<SpanDraft>(8);
            for (int s = 0; s < segments.Count; s++)
            {
                TryClassifyMemberEdge(entityManager, walk, segments[s], drafts);
            }

            MergeAdjacentSpans(drafts);
            for (int i = 0; i < drafts.Count; i++)
            {
                var d = drafts[i];
                output.Add(AdrTrafficSignRawCandidate.AtChainSpan(
                    d.Code,
                    TrafficSignAnchorKind.EdgeCurve,
                    d.StartEdge,
                    d.StartCurvePos,
                    d.StartChain,
                    d.EndChain,
                    AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain));
            }
        }

        private static void TryClassifyMemberEdge(
            EntityManager entityManager,
            in AdrTrafficSignWalkContext walk,
            in AdrTrafficSignMemberSegment segment,
            List<SpanDraft> drafts)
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
                float s = i == sampleCount - 1
                    ? segment.LengthMeters
                    : i * step;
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
            AnalyzeCurvature(
                segment,
                headings,
                distances,
                out CtbWarningSignCode code,
                out bool turnLeft,
                out float hazardStart,
                out float hazardEnd);
            if (code == CtbWarningSignCode.None)
            {
                return;
            }

            float startChain = segment.ChainStartMeters + hazardStart;
            float endChain = segment.ChainStartMeters + hazardEnd;
            float startT = segment.LengthMeters > 0.001f ? hazardStart / segment.LengthMeters : 0f;
            if (segment.IsReversedOnChain)
            {
                startT = 1f - startT;
            }

            drafts.Add(new SpanDraft
            {
                Code = code,
                StartEdge = segment.Edge,
                StartChain = startChain,
                EndChain = endChain,
                StartCurvePos = startT,
                TurnLeftFirst = turnLeft,
            });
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

        private static void AnalyzeCurvature(
            in AdrTrafficSignMemberSegment segment,
            float[] headings,
            float[] distances,
            out CtbWarningSignCode code,
            out bool turnLeft,
            out float hazardStart,
            out float hazardEnd)
        {
            code = CtbWarningSignCode.None;
            turnLeft = false;
            hazardStart = 0f;
            hazardEnd = segment.LengthMeters;

            if (headings.Length < 2)
            {
                return;
            }

            float step = distances.Length > 1 ? distances[1] - distances[0] : AdrTrafficSignDetectorTunables.SampleStepMeters;
            if (step < 0.001f)
            {
                step = AdrTrafficSignDetectorTunables.SampleStepMeters;
            }

            float maxAbsTheta = 0f;
            float maxKappa = 0f;
            int signFlips = 0;
            int windingPeaks = 0;
            float lastPeakDistance = -999f;
            bool firstTurnLeft = false;
            bool sawPeak = false;

            for (int i = 0; i < headings.Length - 1; i++)
            {
                float kappa = (headings[i + 1] - headings[i]) / step;
                float absK = math.abs(kappa);
                if (absK > maxKappa)
                {
                    maxKappa = absK;
                }

                float windowTheta = 0f;
                for (int j = i; j < headings.Length - 1; j++)
                {
                    if (distances[j] - distances[i] > AdrTrafficSignDetectorTunables.MinCurveLengthMeters)
                    {
                        break;
                    }

                    windowTheta = math.abs(headings[j + 1] - headings[i]);
                    if (windowTheta > maxAbsTheta)
                    {
                        maxAbsTheta = windowTheta;
                        turnLeft = (headings[j + 1] - headings[i]) < 0f;
                    }
                }

                if (absK > AdrTrafficSignDetectorTunables.KappaWind)
                {
                    if (!sawPeak)
                    {
                        firstTurnLeft = kappa < 0f;
                        sawPeak = true;
                    }

                    if (distances[i] - lastPeakDistance > 5f)
                    {
                        windingPeaks++;
                        lastPeakDistance = distances[i];
                    }
                }

                if (i > 0)
                {
                    float prevK = (headings[i] - headings[i - 1]) / step;
                    if (math.sign(kappa) != math.sign(prevK)
                        && math.abs(kappa) > AdrTrafficSignDetectorTunables.KappaWind
                        && math.abs(prevK) > AdrTrafficSignDetectorTunables.KappaWind
                        && distances[i] < AdrTrafficSignDetectorTunables.SCurvePeakSeparationMaxMeters)
                    {
                        signFlips++;
                    }
                }
            }

            float maxThetaDeg = math.degrees(maxAbsTheta);
            float radius = maxKappa > 0.0001f ? 1f / maxKappa : float.PositiveInfinity;

            if (windingPeaks >= AdrTrafficSignDetectorTunables.WindingPeaksMin)
            {
                turnLeft = firstTurnLeft ^ segment.IsReversedOnChain;
                code = turnLeft
                    ? CtbWarningSignCode.A3a_PistaSinuosaEsquerda
                    : CtbWarningSignCode.A3b_PistaSinuosaDireita;
                return;
            }

            if (signFlips >= 1 && windingPeaks >= 2)
            {
                turnLeft = firstTurnLeft ^ segment.IsReversedOnChain;
                code = turnLeft
                    ? CtbWarningSignCode.A5a_SCurvaEsquerda
                    : CtbWarningSignCode.A5b_SCurvaDireita;
                return;
            }

            bool sharp = maxThetaDeg >= AdrTrafficSignDetectorTunables.ThetaSharpDeg
                || radius <= AdrTrafficSignDetectorTunables.RadiusSharpMeters;
            if (sharp)
            {
                code = turnLeft
                    ? CtbWarningSignCode.A1a_CurvaAcentuadaEsquerda
                    : CtbWarningSignCode.A1b_CurvaAcentuadaDireita;
                return;
            }

            if (maxThetaDeg >= AdrTrafficSignDetectorTunables.ThetaGentleDeg)
            {
                code = turnLeft
                    ? CtbWarningSignCode.A2a_CurvaEsquerda
                    : CtbWarningSignCode.A2b_CurvaDireita;
            }
        }

        private static void MergeAdjacentSpans(List<SpanDraft> drafts)
        {
            if (drafts.Count < 2)
            {
                return;
            }

            drafts.Sort((a, b) => a.StartChain.CompareTo(b.StartChain));
            int write = 0;
            for (int read = 1; read < drafts.Count; read++)
            {
                var prev = drafts[write];
                var cur = drafts[read];
                if (cur.Code == prev.Code
                    && math.abs(cur.StartChain - prev.EndChain) < 1f)
                {
                    prev.EndChain = math.max(prev.EndChain, cur.EndChain);
                    drafts[write] = prev;
                }
                else
                {
                    write++;
                    drafts[write] = cur;
                }
            }

            if (write + 1 < drafts.Count)
            {
                drafts.RemoveRange(write + 1, drafts.Count - write - 1);
            }
        }
    }
}