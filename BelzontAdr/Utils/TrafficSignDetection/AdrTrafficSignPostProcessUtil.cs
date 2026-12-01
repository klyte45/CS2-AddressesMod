using Belzont.Utils;
using BelzontAdr.Utils.AggregateMarker;
using Colossal.Entities;
using Game.Net;
using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Entities;
using Unity.Mathematics;
using NetCarLane = Game.Net.CarLane;
using NetSubLane = Game.Net.SubLane;

namespace BelzontAdr
{
    /// <summary>Precedence, advisory, and min-spacing redistribution after WS-02 raw merge (doc 15–16).</summary>
    public static class AdrTrafficSignPostProcessUtil
    {
        private const float ConditionStartTieEpsilonMeters = 0.5f;
        private const float IdealPlacementTieEpsilonMeters = 0.001f;

        private readonly struct SignKey : IEquatable<SignKey>
        {
            public readonly MbstWarningSignCode Code;
            public readonly TrafficSignAnchorKind AnchorKind;
            public readonly Entity ConditionAnchor;
            public readonly AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection Travel;
            /// <summary>
            /// Condition-start chain dm for <see cref="TrafficSignAnchorKind.EdgeCurve"/>; otherwise sentinel.
            /// </summary>
            public readonly int EdgeCurveConditionChainDm;

            public SignKey(in AdrTrafficSignRawCandidate raw)
            {
                Code = raw.SignCode;
                AnchorKind = raw.AnchorKind;
                ConditionAnchor = raw.ConditionAnchor;
                Travel = raw.TravelDirection;
                EdgeCurveConditionChainDm = raw.AnchorKind == TrafficSignAnchorKind.EdgeCurve
                    ? (int)math.round(raw.ConditionChainMeter)
                    : int.MinValue;
            }

            public bool Equals(SignKey other)
                => Code == other.Code
                    && AnchorKind == other.AnchorKind
                    && ConditionAnchor == other.ConditionAnchor
                    && Travel == other.Travel
                    && EdgeCurveConditionChainDm == other.EdgeCurveConditionChainDm;

            public override bool Equals(object obj) => obj is SignKey other && Equals(other);

            public override int GetHashCode()
            {
                unchecked
                {
                    int h = (int)Code;
                    h = (h * 397) ^ (int)AnchorKind;
                    h = (h * 397) ^ ConditionAnchor.GetHashCode();
                    h = (h * 397) ^ (int)Travel;
                    h = (h * 397) ^ EdgeCurveConditionChainDm;
                    return h;
                }
            }
        }

        private readonly struct AnchorKey : IEquatable<AnchorKey>
        {
            public readonly TrafficSignAnchorKind AnchorKind;
            public readonly Entity ConditionAnchor;
            public readonly AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection Travel;

            public AnchorKey(in AdrTrafficSignRawCandidate raw)
            {
                AnchorKind = raw.AnchorKind;
                ConditionAnchor = raw.ConditionAnchor;
                Travel = raw.TravelDirection;
            }

            public bool Equals(AnchorKey other)
                => AnchorKind == other.AnchorKind
                    && ConditionAnchor == other.ConditionAnchor
                    && Travel == other.Travel;

            public override bool Equals(object obj) => obj is AnchorKey other && Equals(other);

            public override int GetHashCode()
            {
                unchecked
                {
                    int h = (int)AnchorKind;
                    h = (h * 397) ^ ConditionAnchor.GetHashCode();
                    h = (h * 397) ^ (int)Travel;
                    return h;
                }
            }
        }

        public static void BuildPlacements(
            EntityManager entityManager,
            AdrMainSystem adrMain,
            AdrHighwayRoutesSystem highwayRoutes,
            Entity aggregate,
            DynamicBuffer<ADRNameAggregateElement> elements,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            float chainLengthMeters,
            List<AdrTrafficSignRawCandidate> raw,
            List<AdrTrafficSignPlacementCandidate> output)
        {
            output.Clear();
            if (raw.Count == 0)
            {
                return;
            }

            ApplyPrecedence(raw);

#if DEBUG && ADR_DEBUG_SIGNDIST
            LogUtils.DoInfoLog($"---------------------- BuildPlacements Init for @ [{string.Join(", ", segments.Select(x => x.Edge))}]");
#endif
            for (int i = 0; i < raw.Count; i++)
            {
                var item = raw[i];
                if (item.SignCode == MbstWarningSignCode.None)
                {
                    continue;
                }

                // Case 0b (A-45): PlacementMinChainMeter is the exact target (may be 0 at oriented
                // chain start). Do not treat 0 as "unset" — that incorrectly falls through to the
                // default 150 m advisory. No fixed advisory; spacing post-process only.
                bool deadEndExactPlacement = item.SignCode == MbstWarningSignCode.A45_SemSaida;
                float advisory = deadEndExactPlacement
                    ? 0f
                    : ComputeAdvisoryMeters(entityManager, in item);
                bool trafficInc = AdrTrafficSignPlacementFlowUtil.TrafficIncreasesWithChainForRaw(item);
#if DEBUG && ADR_DEBUG_SIGNDIST
                LogUtils.DoInfoLog($"[{i} - {item.SignCode} @ {item.ConditionChainMeter}~{item.ConditionEndChainMeter} p{item.PlacementMinChainMeter}] advisory v0 = {advisory}");
#endif
                if (!deadEndExactPlacement)
                {
                    advisory = ApplyAdvisoryCapToPreviousComplexNode(
                        entityManager,
                        segments,
                        in item,
                        advisory,
                        trafficInc);
#if DEBUG && ADR_DEBUG_SIGNDIST
                    LogUtils.DoInfoLog($"[{i} - {item.SignCode} @ {item.ConditionChainMeter}~{item.ConditionEndChainMeter} p{item.PlacementMinChainMeter}] advisory v1 = {advisory}");
#endif
                }

                float ideal = deadEndExactPlacement
                    ? item.PlacementMinChainMeter
                    : AdrTrafficSignPlacementFlowUtil.ComputeUpstreamIdealChainMeter(
                        item.ConditionChainMeter,
                        advisory,
                        trafficInc);

#if DEBUG && ADR_DEBUG_SIGNDIST
                LogUtils.DoInfoLog($"[{i} - {item.SignCode} @ {item.ConditionChainMeter}~{item.ConditionEndChainMeter} p{item.PlacementMinChainMeter}] ideal v0 = {ideal}");
#endif
                if (!deadEndExactPlacement
                    && AdrTrafficSignChainRunUtil.TryGetAdvisoryPlacementBoundsGlobalChain(
                        entityManager,
                        segments,
                        in item,
                        trafficInc,
                        out float boundLowGlobal,
                        out float boundHighGlobal))
                {
                    if (math.isfinite(ideal))
                    {
                        ideal = math.clamp(ideal, boundLowGlobal, boundHighGlobal);
#if DEBUG && ADR_DEBUG_SIGNDIST
                        LogUtils.DoInfoLog($"[{i} - {item.SignCode} @ {item.ConditionChainMeter}~{item.ConditionEndChainMeter} p{item.PlacementMinChainMeter}] ideal v1 = {ideal}");
#endif
                    }
                }

                if (!math.isfinite(ideal))
                {
                    continue;
                }

                if (item.PlacementMinChainMeter > 0.001f && !deadEndExactPlacement)
                {
                    if (trafficInc)
                    {
                        float cap = item.ConditionChainMeter - 0.01f;
                        ideal = math.max(ideal, math.min(item.PlacementMinChainMeter, cap));
                        ideal = math.min(ideal, cap);
#if DEBUG && ADR_DEBUG_SIGNDIST
                        LogUtils.DoInfoLog($"[{i} - {item.SignCode} @ {item.ConditionChainMeter}~{item.ConditionEndChainMeter} p{item.PlacementMinChainMeter}] ideal v2 = {ideal}");
#endif
                    }
                    else
                    {
                        float floor = item.ConditionChainMeter + 0.01f;
                        ideal = math.min(ideal, math.max(item.PlacementMinChainMeter, floor));
                        ideal = math.max(ideal, floor);
#if DEBUG && ADR_DEBUG_SIGNDIST
                        LogUtils.DoInfoLog($"[{i} - {item.SignCode} @ {item.ConditionChainMeter}~{item.ConditionEndChainMeter} p{item.PlacementMinChainMeter}] ideal v3 = {ideal}");
#endif
                    }
                }

                output.Add(new AdrTrafficSignPlacementCandidate
                {
                    Raw = item,
                    IdealChainMeter = ideal,
                    PlacedChainMeter = ideal,
                });
            }

#if DEBUG && ADR_DEBUG_SIGNDIST
            LogUtils.DoInfoLog($"---------------------- BuildPlacements End for");
#endif
            if (output.Count == 0)
            {
                return;
            }

            // Terminal placement pass (last step that may move signs; metadata refresh follows).
            ApplySpacingRedistributionByTravel(
                entityManager,
                segments,
                chainLengthMeters,
                output);

            RefreshAllPlacementDistanceMetadata(output);
        }

        public static void ApplyPrecedence(List<AdrTrafficSignRawCandidate> raw)
        {
            if (raw.Count <= 1)
            {
                return;
            }

            DedupeExact(raw);

            var byAnchor = new Dictionary<AnchorKey, List<MbstWarningSignCode>>(raw.Count);
            for (int i = 0; i < raw.Count; i++)
            {
                var key = new AnchorKey(raw[i]);
                if (!byAnchor.TryGetValue(key, out var codes))
                {
                    codes = new List<MbstWarningSignCode>(4);
                    byAnchor[key] = codes;
                }

                codes.Add(raw[i].SignCode);
            }

            var remove = new HashSet<int>();
            for (int i = 0; i < raw.Count; i++)
            {
                var candidate = raw[i];
                if (IsCurveGeometryCode(candidate.SignCode))
                {
                    continue;
                }

                var anchorKey = new AnchorKey(candidate);
                if (!byAnchor.TryGetValue(anchorKey, out var atAnchor))
                {
                    continue;
                }

                if (IsSemanticallySuperseded(candidate.SignCode, atAnchor, candidate))
                {
                    remove.Add(i);
                }
            }

            if (remove.Count == 0)
            {
                return;
            }

            var next = new List<AdrTrafficSignRawCandidate>(raw.Count - remove.Count);
            for (int i = 0; i < raw.Count; i++)
            {
                if (!remove.Contains(i))
                {
                    next.Add(raw[i]);
                }
            }

            raw.Clear();
            raw.AddRange(next);
        }

        private static void DedupeExact(List<AdrTrafficSignRawCandidate> raw)
        {
            var seen = new HashSet<SignKey>();
            var next = new List<AdrTrafficSignRawCandidate>(raw.Count);
            for (int i = 0; i < raw.Count; i++)
            {
                var key = new SignKey(raw[i]);
                if (seen.Add(key))
                {
                    next.Add(raw[i]);
                }
            }

            raw.Clear();
            raw.AddRange(next);
        }

        private static bool IsSemanticallySuperseded(
            MbstWarningSignCode code,
            List<MbstWarningSignCode> atAnchor,
            in AdrTrafficSignRawCandidate candidate)
        {
            if (IsLowPriorityIntersectionTopology(code)
                && (Contains(atAnchor, MbstWarningSignCode.A12_Rotatoria)
                    || Contains(atAnchor, MbstWarningSignCode.A14_Semaforo)
                    || Contains(atAnchor, MbstWarningSignCode.A15_ParadaObrigatoriaAdiante)
                    || Contains(atAnchor, MbstWarningSignCode.A40_FerroviaComBarreira)
                    || Contains(atAnchor, MbstWarningSignCode.A39_FerroviaSemBarreira)
                    || Contains(atAnchor, MbstWarningSignCode.A16_BondeVLT)))
            {
                return true;
            }

            if ((code == MbstWarningSignCode.A6a_CruzamentoVias || code == MbstWarningSignCode.A6b_CruzamentoComplexo)
                && Contains(atAnchor, MbstWarningSignCode.A15_ParadaObrigatoriaAdiante))
            {
                return true;
            }

            if (code == MbstWarningSignCode.A8_IntersecaoT
                && Contains(atAnchor, MbstWarningSignCode.A15_ParadaObrigatoriaAdiante))
            {
                return true;
            }

            if (IsA7(code) && ContainsMatchingA13(atAnchor, code))
            {
                return true;
            }

            // A-1 … A-5: resolved only in AdrTrafficSignCurveUtil (doc 17); never suppressed here vs other MBST families.

            return false;
        }

        private static bool IsCurveGeometryCode(MbstWarningSignCode code)
            => code is MbstWarningSignCode.A1a_CurvaAcentuadaEsquerda
                or MbstWarningSignCode.A1b_CurvaAcentuadaDireita
                or MbstWarningSignCode.A2a_CurvaEsquerda
                or MbstWarningSignCode.A2b_CurvaDireita
                or MbstWarningSignCode.A3a_PistaSinuosaEsquerda
                or MbstWarningSignCode.A3b_PistaSinuosaDireita
                or MbstWarningSignCode.A4a_CurvaAcentuadaSEsquerda
                or MbstWarningSignCode.A4b_CurvaAcentuadaSDireita
                or MbstWarningSignCode.A5a_SCurvaEsquerda
                or MbstWarningSignCode.A5b_SCurvaDireita;

        private static bool Contains(List<MbstWarningSignCode> list, MbstWarningSignCode code)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == code)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsLowPriorityIntersectionTopology(MbstWarningSignCode code)
            => code is MbstWarningSignCode.A6a_CruzamentoVias
                or MbstWarningSignCode.A6b_CruzamentoComplexo
                or MbstWarningSignCode.A7a_ViaLateralEsquerda
                or MbstWarningSignCode.A7b_ViaLateralDireita
                or MbstWarningSignCode.A8_IntersecaoT
                or MbstWarningSignCode.A9_BifurcacaoY
                or MbstWarningSignCode.A10a_EntroncamentoObliquoEsquerda
                or MbstWarningSignCode.A10b_EntroncamentoObliquoDireita
                or MbstWarningSignCode.A11a_JuncoesSucessivasEsquerdaPrimeiro
                or MbstWarningSignCode.A11b_JuncoesSucessivasDireitaPrimeiro
                or MbstWarningSignCode.A11c_JuncoesSucessivasEsquerda
                or MbstWarningSignCode.A11d_JuncoesSucessivasDireita;

        private static bool IsA7(MbstWarningSignCode code)
            => code is MbstWarningSignCode.A7a_ViaLateralEsquerda
                or MbstWarningSignCode.A7b_ViaLateralDireita
                or MbstWarningSignCode.A13a_ConfluenciaEsquerda
                or MbstWarningSignCode.A13b_ConfluenciaDireita;

        private static bool ContainsMatchingA13(List<MbstWarningSignCode> atAnchor, MbstWarningSignCode a7)
        {
            if (a7 == MbstWarningSignCode.A7a_ViaLateralEsquerda
                || a7 == MbstWarningSignCode.A13a_ConfluenciaEsquerda)
            {
                return Contains(atAnchor, MbstWarningSignCode.A10a_EntroncamentoObliquoEsquerda);
            }

            if (a7 == MbstWarningSignCode.A7b_ViaLateralDireita
                || a7 == MbstWarningSignCode.A13b_ConfluenciaDireita)
            {
                return Contains(atAnchor, MbstWarningSignCode.A10b_EntroncamentoObliquoDireita);
            }

            return false;
        }

        private static float ConditionExtentMeters(in AdrTrafficSignRawCandidate raw)
            => math.max(0f, math.abs(raw.ConditionEndChainMeter - raw.ConditionChainMeter));

        private static bool TrafficIncreasesWithTravel(in AdrTrafficSignPlacementCandidate placement)
            => AdrTrafficSignPlacementFlowUtil.TrafficIncreasesWithChainForRaw(placement.Raw);

        /// <summary>After generator safety clamp, keep distances aligned with final chain meter.</summary>
        public static void SyncPlacementChainAndDistances(
            float placedChainMeter,
            ref AdrTrafficSignPlacementCandidate placement)
        {
            placement.PlacedChainMeter = placedChainMeter;
            RefreshPlacementDistanceMetadata(ref placement);
        }

        private static void RefreshPlacementDistanceMetadata(ref AdrTrafficSignPlacementCandidate placement)
        {
            bool trafficInc = TrafficIncreasesWithTravel(in placement);
            AdrTrafficSignPlacementFlowUtil.ComputeDistanceMetadata(
                placement.PlacedChainMeter,
                placement.Raw.ConditionChainMeter,
                placement.Raw.ConditionEndChainMeter,
                trafficInc,
                out float distStart,
                out float distEnd);
            placement.DistanceToConditionMeters = distStart;
            placement.DistanceToConditionEndMeters = distEnd;
        }

        private static void RefreshAllPlacementDistanceMetadata(List<AdrTrafficSignPlacementCandidate> list)
        {
            for (int i = 0; i < list.Count; i++)
            {
                var item = list[i];
                RefreshPlacementDistanceMetadata(ref item);
                list[i] = item;
            }
        }

        private static int ComparePlacementPrecedenceTie(AdrTrafficSignPlacementCandidate a, AdrTrafficSignPlacementCandidate b)
        {
            int rankA = GetPrecedenceRank(a.Raw.SignCode);
            int rankB = GetPrecedenceRank(b.Raw.SignCode);
            int cmp = rankB.CompareTo(rankA);
            return cmp != 0 ? cmp : ((int)a.Raw.SignCode).CompareTo((int)b.Raw.SignCode);
        }

        private static int ComparePlacementOrder(AdrTrafficSignPlacementCandidate a, AdrTrafficSignPlacementCandidate b)
        {
            int cmp = a.IdealChainMeter.CompareTo(b.IdealChainMeter);
            if (cmp != 0)
            {
                return cmp;
            }

            return ComparePlacementPrecedenceTie(a, b);
        }

        /// <summary>
        /// Flow order (upstream-first); near the condition keeps later condition starts in flow space.
        /// </summary>
        private static int CompareSpacingInFlowOrder(
            AdrTrafficSignPlacementCandidate a,
            AdrTrafficSignPlacementCandidate b,
            bool trafficIncreasesWithChain)
        {
            float idealA = AdrTrafficSignPlacementFlowUtil.ToFlowChainMeter(a.IdealChainMeter, trafficIncreasesWithChain);
            float idealB = AdrTrafficSignPlacementFlowUtil.ToFlowChainMeter(b.IdealChainMeter, trafficIncreasesWithChain);
            int cmp = idealA.CompareTo(idealB);
            if (math.abs(idealA - idealB) > IdealPlacementTieEpsilonMeters)
            {
                return cmp;
            }

            float condA = AdrTrafficSignPlacementFlowUtil.ToFlowChainMeter(a.Raw.ConditionChainMeter, trafficIncreasesWithChain);
            float condB = AdrTrafficSignPlacementFlowUtil.ToFlowChainMeter(b.Raw.ConditionChainMeter, trafficIncreasesWithChain);
            cmp = condA.CompareTo(condB);
            if (math.abs(condA - condB) > ConditionStartTieEpsilonMeters)
            {
                return cmp;
            }

            cmp = ConditionExtentMeters(in a.Raw).CompareTo(ConditionExtentMeters(in b.Raw));
            return cmp != 0 ? cmp : ComparePlacementPrecedenceTie(a, b);
        }

        private static int GetPrecedenceRank(MbstWarningSignCode code)
        {
            return code switch
            {
                MbstWarningSignCode.A12_Rotatoria => 6,
                MbstWarningSignCode.A14_Semaforo => 6,
                MbstWarningSignCode.A15_ParadaObrigatoriaAdiante => 6,
                MbstWarningSignCode.A40_FerroviaComBarreira => 5,
                MbstWarningSignCode.A39_FerroviaSemBarreira => 5,
                MbstWarningSignCode.A16_BondeVLT => 5,
                MbstWarningSignCode.A13a_ConfluenciaEsquerda => 4,
                MbstWarningSignCode.A13b_ConfluenciaDireita => 4,
                MbstWarningSignCode.A1a_CurvaAcentuadaEsquerda => 3,
                MbstWarningSignCode.A1b_CurvaAcentuadaDireita => 3,
                MbstWarningSignCode.A3a_PistaSinuosaEsquerda => 2,
                MbstWarningSignCode.A3b_PistaSinuosaDireita => 2,
                MbstWarningSignCode.A4a_CurvaAcentuadaSEsquerda => 2,
                MbstWarningSignCode.A4b_CurvaAcentuadaSDireita => 2,
                MbstWarningSignCode.A5a_SCurvaEsquerda => 2,
                MbstWarningSignCode.A5b_SCurvaDireita => 2,
                _ => 1,
            };
        }

        /// <summary>Stable emission order for slot generation (does not move signs).</summary>
        public static void SortPlacementsForEmission(List<AdrTrafficSignPlacementCandidate> list)
        {
            list.Sort((a, b) =>
            {
                int cmp = ((int)a.Raw.TravelDirection).CompareTo((int)b.Raw.TravelDirection);
                if (cmp != 0)
                {
                    return cmp;
                }

                bool along = a.Raw.TravelDirection
                    == AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AlongChain;
                cmp = along
                    ? a.PlacedChainMeter.CompareTo(b.PlacedChainMeter)
                    : b.PlacedChainMeter.CompareTo(a.PlacedChainMeter);
                return cmp != 0 ? cmp : ComparePlacementOrder(a, b);
            });
        }

        /// <summary>
        /// Spacing per travel direction and advisory subchain (cap-reference span).
        /// </summary>
        private static void ApplySpacingRedistributionByTravel(
            EntityManager entityManager,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            float chainLength,
            List<AdrTrafficSignPlacementCandidate> list)
        {
            var travelBuckets = new Dictionary<
                AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection,
                List<AdrTrafficSignPlacementCandidate>>();
            for (int i = 0; i < list.Count; i++)
            {
                var item = list[i];
                if (!travelBuckets.TryGetValue(item.Raw.TravelDirection, out var bucket))
                {
                    bucket = new List<AdrTrafficSignPlacementCandidate>(8);
                    travelBuckets[item.Raw.TravelDirection] = bucket;
                }

                bucket.Add(item);
            }

            list.Clear();
            foreach (var pair in travelBuckets)
            {
                bool trafficIncreasesWithChain = pair.Key
                    != AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection.AgainstChain;
                ApplySpacingInSpan(
                    entityManager,
                    segments,
                    chainLength,
                    spanIndex: -1,
                    trafficIncreasesWithChain,
                    pair.Value);
                list.AddRange(pair.Value);
            }

            list.Sort(ComparePlacementOrder);
        }

        /// <summary>
        /// Flow corridor for spacing / overflow pushes. Span <c>[min,max]</c> ends at the warned end of the
        /// advisory window; upstream advisory sits outside that interval on one travel side only.
        /// Per-sign bounds still apply via <see cref="ClampPlacementToSignBounds"/>.
        /// </summary>
        private static bool TryGetSpacingCorridorFlow(
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            int spanIndex,
            bool trafficIncreasesWithChain,
            float chainLengthFallback,
            out float flowCorridorMin,
            out float flowCorridorMax)
        {
            flowCorridorMin = 0f;
            flowCorridorMax = chainLengthFallback;
            float orientedLow;
            float orientedHigh;
            if (spanIndex < 0
                || !AdrTrafficSignChainRunUtil.TryGetAdvisorySpanGlobalBounds(
                    segments,
                    spanIndex,
                    out float spanMin,
                    out float spanMax))
            {
                orientedLow = 0f;
                orientedHigh = chainLengthFallback;
            }
            else if (trafficIncreasesWithChain)
            {
                // Along: upstream is lower oriented chain than conditions inside the span.
                orientedLow = 0f;
                orientedHigh = spanMax;
            }
            else
            {
                // Against: upstream is higher oriented chain than spanMax (condition end).
                orientedLow = spanMin;
                orientedHigh = chainLengthFallback;
            }

            AdrTrafficSignPlacementFlowUtil.OrientedIntervalToFlow(
                orientedLow,
                orientedHigh,
                trafficIncreasesWithChain,
                out flowCorridorMin,
                out flowCorridorMax);
            return flowCorridorMax > flowCorridorMin + 0.001f;
        }

        private static bool TryGetSignFlowBounds(
            EntityManager entityManager,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            in AdrTrafficSignRawCandidate raw,
            bool trafficIncreasesWithChain,
            out float signFlowMin,
            out float signFlowMax)
        {
            if (!TryGetSignPlacementBoundsGlobal(
                    entityManager,
                    segments,
                    raw,
                    trafficIncreasesWithChain,
                    out float orientedLow,
                    out float orientedHigh))
            {
                signFlowMin = float.NegativeInfinity;
                signFlowMax = float.PositiveInfinity;
                return false;
            }

            AdrTrafficSignPlacementFlowUtil.OrientedIntervalToFlow(
                orientedLow,
                orientedHigh,
                trafficIncreasesWithChain,
                out signFlowMin,
                out signFlowMax);
            return true;
        }

        private static void SetPlacedFromFlow(
            EntityManager entityManager,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            ref AdrTrafficSignPlacementCandidate placement,
            float flowMeter,
            bool trafficIncreasesWithChain,
            float flowCorridorMin,
            float flowCorridorMax)
        {
            if (TryGetSignFlowBounds(
                    entityManager,
                    segments,
                    placement.Raw,
                    trafficIncreasesWithChain,
                    out float signFlowMin,
                    out float signFlowMax))
            {
                flowMeter = math.clamp(flowMeter, signFlowMin, signFlowMax);
            }

            flowMeter = math.clamp(flowMeter, flowCorridorMin, flowCorridorMax);
            placement.PlacedChainMeter = AdrTrafficSignPlacementFlowUtil.FromFlowChainMeter(
                flowMeter,
                trafficIncreasesWithChain);
            ClampPlacementToSignBounds(entityManager, segments, ref placement, trafficIncreasesWithChain);
        }

        private static bool TryGetSignPlacementBoundsGlobal(
            EntityManager entityManager,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            in AdrTrafficSignRawCandidate raw,
            bool trafficIncreasesWithChain,
            out float lowGlobal,
            out float highGlobal)
        {
            if (AdrTrafficSignChainRunUtil.TryGetAdvisoryPlacementBoundsGlobalChain(
                    entityManager,
                    segments,
                    raw,
                    trafficIncreasesWithChain,
                    out lowGlobal,
                    out highGlobal))
            {
                return true;
            }

            lowGlobal = 0f;
            highGlobal = float.MaxValue;
            return false;
        }

        private static void ClampPlacementToSignBounds(
            EntityManager entityManager,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            ref AdrTrafficSignPlacementCandidate placement,
            bool trafficIncreasesWithChain)
        {
            // Case 0b A-45 uses exact PlacementMin (crossing / walk start); advisory windows must not move it.
            if (placement.Raw.SignCode == MbstWarningSignCode.A45_SemSaida)
            {
                return;
            }

            if (!TryGetSignPlacementBoundsGlobal(
                    entityManager,
                    segments,
                    placement.Raw,
                    trafficIncreasesWithChain,
                    out float low,
                    out float high))
            {
                return;
            }

            placement.PlacedChainMeter = math.clamp(placement.PlacedChainMeter, low, high);
        }

        private static void ApplySpacingInSpan(
            EntityManager entityManager,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            float chainLength,
            int spanIndex,
            bool trafficIncreasesWithChain,
            List<AdrTrafficSignPlacementCandidate> list)
        {
            if (list.Count == 0)
            {
                return;
            }

            if (!TryGetSpacingCorridorFlow(
                    segments,
                    spanIndex,
                    trafficIncreasesWithChain,
                    chainLength,
                    out float flowCorridorMin,
                    out float flowCorridorMax))
            {
                AdrTrafficSignPlacementFlowUtil.OrientedIntervalToFlow(
                    0f,
                    chainLength,
                    trafficIncreasesWithChain,
                    out flowCorridorMin,
                    out flowCorridorMax);
            }

            list.Sort((a, b) => CompareSpacingInFlowOrder(a, b, trafficIncreasesWithChain));
            float spacing = AdrTrafficSignPlacementTunables.MinSignSpacingMeters;

            float flowWindow = flowCorridorMax - flowCorridorMin;
            if (flowWindow < 0.001f)
            {
                flowWindow = math.abs(chainLength);
            }

            // Reserve half spacing at upstream and downstream corridor ends when compressing placements.
            float halfSpacing = spacing * 0.5f;
            float distributableWindow = flowWindow - spacing;
            bool hasSpaceForAll = list.Count <= 1
                || (list.Count - 1) * spacing <= distributableWindow + 0.001f;
            if (!hasSpaceForAll && list.Count > 1)
            {
                spacing = distributableWindow / (list.Count - 1);
                spacing = math.max(spacing, 0.01f);
                halfSpacing = spacing * 0.5f;
#if DEBUG && ADR_DEBUG_SIGNDIST
                LogUtils.DoInfoLog($"ApplySpacingInSpan SPACING reduced to {spacing}");
#endif
            }

            float placementCorridorMin = flowCorridorMin + halfSpacing;
            float placementCorridorMax = flowCorridorMax - halfSpacing;
            if (placementCorridorMax <= placementCorridorMin + 0.001f)
            {
                placementCorridorMin = flowCorridorMin;
                placementCorridorMax = flowCorridorMax;
            }

            var first = list[0];
            float flow0 = AdrTrafficSignPlacementFlowUtil.ToFlowChainMeter(first.IdealChainMeter, trafficIncreasesWithChain);
            SetPlacedFromFlow(
                entityManager,
                segments,
                ref first,
                flow0,
                trafficIncreasesWithChain,
                placementCorridorMin,
                placementCorridorMax);
            RefreshPlacementDistanceMetadata(ref first);
            list[0] = first;

#if DEBUG && ADR_DEBUG_SIGNDIST
            LogUtils.DoInfoLog($"---------------------- ApplySpacingInSpan Start for");
#endif
            for (int i = 1; i < list.Count; i++)
            {

                var item = list[i];
                float prevFlow = AdrTrafficSignPlacementFlowUtil.ToFlowChainMeter(
                    list[i - 1].PlacedChainMeter,
                    trafficIncreasesWithChain);
                float idealFlow = AdrTrafficSignPlacementFlowUtil.ToFlowChainMeter(
                    item.IdealChainMeter,
                    trafficIncreasesWithChain);
#if DEBUG && ADR_DEBUG_SIGNDIST 
                LogUtils.DoInfoLog($"[{i}] prevFlow = {prevFlow}; {idealFlow}");
#endif
                float spacingFlow = prevFlow + spacing;
                float desiredFlow = math.max(idealFlow, spacingFlow);
                float flow = desiredFlow;
                if (TryGetSignFlowBounds(
                        entityManager,
                        segments,
                        item.Raw,
                        trafficIncreasesWithChain,
                        out float signFlowMin,
                        out float signFlowMax))
                {
                    flow = math.clamp(flow, signFlowMin, signFlowMax);
                }

                SetPlacedFromFlow(
                    entityManager,
                    segments,
                    ref item,
                    flow,
                    trafficIncreasesWithChain,
                    placementCorridorMin,
                    placementCorridorMax);
                RefreshPlacementDistanceMetadata(ref item);
                list[i] = item;
            }

#if DEBUG && ADR_DEBUG_SIGNDIST
            LogUtils.DoInfoLog($"---------------------- ApplySpacingInSpan End for");
#endif
            TryPushOverflowInFlow(
                entityManager,
                segments,
                placementCorridorMin,
                placementCorridorMax,
                list,
                spacing,
                trafficIncreasesWithChain);
            RefreshAllPlacementDistanceMetadata(list);
        }

        private static void TryPushOverflowInFlow(
            EntityManager entityManager,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            float flowCorridorMin,
            float flowCorridorMax,
            List<AdrTrafficSignPlacementCandidate> list,
            float spacing,
            bool trafficIncreasesWithChain)
        {
            int last = list.Count - 1;
            float window = flowCorridorMax - flowCorridorMin;


            for (int iter = 0; iter < AdrTrafficSignPlacementTunables.BackwardPushMaxIterations; iter++)
            {

                bool moved = false;
                for (int i = last; i >= 0; i--)
                {
                    var item = list[i];
                    float flow = AdrTrafficSignPlacementFlowUtil.ToFlowChainMeter(
                        item.PlacedChainMeter,
                        trafficIncreasesWithChain);
                    TryGetSignFlowBounds(
                        entityManager,
                        segments,
                        item.Raw,
                        trafficIncreasesWithChain,
                        out float signFlowMin,
                        out float signFlowMax);
#if DEBUG && ADR_DEBUG_SIGNDIST
                    LogUtils.DoInfoLog($"TryPushOverflowInFlow {item.Raw.SignCode} @ ({item.Raw.ApproachMemberEdge},{item.IdealChainMeter}): [{signFlowMin},{signFlowMax}]; fl={flow}");
#endif
                    float flowCap;
                    if (i == last)
                    {
                        flowCap = math.min(signFlowMax, flowCorridorMax);
                    }
                    else
                    {
                        float nextFlow = AdrTrafficSignPlacementFlowUtil.ToFlowChainMeter(
                            list[i + 1].PlacedChainMeter,
                            trafficIncreasesWithChain);
                        flowCap = math.min(signFlowMax, nextFlow - spacing);
                    }

                    if (flow > flowCap + 0.001f)
                    {
                        float targetFlow = math.max(signFlowMin, math.max(flowCorridorMin, flowCap));
                        SetPlacedFromFlow(
                            entityManager,
                            segments,
                            ref item,
                            targetFlow,
                            trafficIncreasesWithChain,
                            flowCorridorMin,
                            flowCorridorMax);
                        RefreshPlacementDistanceMetadata(ref item);
                        list[i] = item;
                        moved = true;
                    }

                }
                if (!moved)
                {
                    break;
                }
            }

            TrimIfWindowTooShort(window, list, spacing);

        }

        private static void TrimIfWindowTooShort(
            float windowLength,
            List<AdrTrafficSignPlacementCandidate> list,
            float spacing)
        {
            if (list.Count * spacing <= windowLength + 0.001f)
            {
                return;
            }

            int keep = Math.Max(1, (int)math.floor(windowLength / spacing) + 1);
            if (keep >= list.Count)
            {
                return;
            }


            //Pair all candidates that places in less than recommended spacing 
            var pairs = list.Select((x, i) => ((i, x), list.Where((y, j) => j < i && math.abs(x.PlacedChainMeter - y.PlacedChainMeter) < spacing).Select((y, j) => (j, y)).ToList())).ToList();
            if (pairs.Count == 0) return;

            //Group common members
            for (int i = 0; i < pairs.Count - 1; i++)
            {
                var sublistCheck = pairs[i].Item2;
                for (int j = 0; j < sublistCheck.Count; j++)
                {
                    var jPairs = pairs.FirstOrDefault(k => k.Item1.i == sublistCheck[j].j);
                    if (jPairs != default)
                    {
                        sublistCheck.AddRange(jPairs.Item2);
                        pairs.Remove(jPairs);
                    }
                }
                var data = pairs[i];
                data.Item2 = [.. sublistCheck.GroupBy((x) => x.j).Select(x => x.First())];
                pairs[i] = data;
            }
            var groups = pairs.Select((x) =>
            {
                x.Item2.Add(x.Item1);
                return x.Item2.OrderBy(x => x.j).ToArray();
            });

            foreach (var group in groups)
            {
                var range = group.Aggregate((min: float.PositiveInfinity, max: float.NegativeInfinity), (prev, next) =>
                {
                    return (math.min(prev.min, next.y.PlacedChainMeter), math.max(prev.max, next.y.PlacedChainMeter));
                });
            }

        }

        private static float ApplyAdvisoryCapToPreviousComplexNode(
            EntityManager entityManager,
            IReadOnlyList<AdrTrafficSignMemberSegment> segments,
            in AdrTrafficSignRawCandidate raw,
            float advisoryMeters,
            bool trafficIncreasesWithChain)
        {
            if (segments == null
                || segments.Count == 0
                || !AdrTrafficSignChainRunUtil.TryGlobalChainToAdvisorySpanLocal(
                    segments,
                    raw.ConditionChainMeter,
                    out float condSpanLocal)
                || !AdrTrafficSignChainRunUtil.TryGetAdvisorySpanIndexAtGlobalChain(
                    segments,
                    raw.ConditionChainMeter,
                    out int spanIndex))
            {
                return advisoryMeters;
            }

            bool searchBelow = trafficIncreasesWithChain;
            if (!AdrTrafficSignChainRunUtil.TryGetAdvisoryPlacementBoundsSpanLocal(
                    entityManager,
                    segments,
                    raw,
                    trafficIncreasesWithChain,
                    out float boundLowSpanLocal,
                    out float boundHighSpanLocal))
            {
                return advisoryMeters;
            }

            float windowLength = math.abs(boundHighSpanLocal - boundLowSpanLocal);
            if (windowLength < 0.01f)
            {
                return advisoryMeters;
            }

            return math.min(advisoryMeters, windowLength);
        }

        private static float ComputeAdvisoryMeters(EntityManager entityManager, in AdrTrafficSignRawCandidate raw)
        {
            float perCode = GetPerCodeAdvisoryOverride(raw.SignCode);
            if (perCode > 0f)
            {
                return perCode;
            }

            float doc26 = TryGetDoc26FixedAdvisory(entityManager, in raw);
            if (doc26 > 0f)
            {
                return doc26;
            }

            float scale = ComputeSpeedScale(entityManager, in raw);
            return AdrTrafficSignPlacementTunables.GlobalDefaultAdvisoryMeters * scale;
        }

        private static float TryGetDoc26FixedAdvisory(EntityManager entityManager, in AdrTrafficSignRawCandidate raw)
        {
            if (!IsDoc26FixedAdvisoryCode(raw.SignCode))
            {
                return 0f;
            }

            return AdrTrafficSignPlacementTunables.GlobalDefaultAdvisoryMeters;
        }

        /// <summary>Doc 26 § global placement — flat 150 m for every non-curve detector plate.</summary>
        private static bool IsDoc26FixedAdvisoryCode(MbstWarningSignCode code)
            => code is not (MbstWarningSignCode.None or MbstWarningSignCode.Unknown or MbstWarningSignCode.A45_SemSaida)
                && !IsCurveGeometryCode(code);

        private static float GetPerCodeAdvisoryOverride(MbstWarningSignCode code)
        {
            return code switch
            {
                MbstWarningSignCode.A15_ParadaObrigatoriaAdiante => AdrTrafficSignDetectorTunables.StopAheadAdvisoryMeters,
                MbstWarningSignCode.A32b_PassagemPedestres => AdrTrafficSignDetectorTunables.CrosswalkAdvisoryMeters,
                MbstWarningSignCode.A22_Ponte => AdrTrafficSignDetectorTunables.BridgeAdvisoryMeters,
                MbstWarningSignCode.A20a_DecliveAcentuado or MbstWarningSignCode.A20b_AcliveAcentuado => AdrTrafficSignDetectorTunables.SlopeAdvisoryMeters,
                MbstWarningSignCode.A16_BondeVLT
                    or MbstWarningSignCode.A39_FerroviaSemBarreira
                    or MbstWarningSignCode.A40_FerroviaComBarreira
                    => AdrTrafficSignDetectorTunables.MixedCrossingAdvisoryMeters,
                _ => 0f,
            };
        }

        private static float ComputeSpeedScale(EntityManager entityManager, in AdrTrafficSignRawCandidate raw)
        {
            float speedRef = raw.AnchorKind switch
            {
                TrafficSignAnchorKind.EdgeCurve => GetMaxCarSpeedOnEdge(entityManager, raw.ConditionAnchor),
                _ => GetMaxCarSpeedAtNode(entityManager, raw.ConditionAnchor),
            };

            if (speedRef <= 0.001f)
            {
                return AdrTrafficSignPlacementTunables.SpeedScaleMax;
            }

            float rawScale = speedRef / AdrTrafficSignPlacementTunables.SpeedDesignMaxMs;
            return math.clamp(rawScale, AdrTrafficSignPlacementTunables.SpeedScaleMin, AdrTrafficSignPlacementTunables.SpeedScaleMax);
        }

        private static float GetMaxCarSpeedAtNode(EntityManager entityManager, Entity node)
        {
            if (node == Entity.Null
                || !entityManager.TryGetBuffer(node, true, out DynamicBuffer<ConnectedEdge> connections))
            {
                return 0f;
            }

            float max = 0f;
            for (int i = 0; i < connections.Length; i++)
            {
                max = math.max(max, GetMaxCarSpeedOnEdge(entityManager, connections[i].m_Edge));
            }

            return max;
        }

        private static float GetMaxCarSpeedOnEdge(EntityManager entityManager, Entity edge)
        {
            if (edge == Entity.Null)
            {
                return 0f;
            }

            float max = 0f;
            if (entityManager.TryGetBuffer(edge, true, out DynamicBuffer<NetSubLane> subLanes))
            {
                for (int i = 0; i < subLanes.Length; i++)
                {
                    Entity laneEntity = subLanes[i].m_SubLane;
                    if (entityManager.TryGetComponent(laneEntity, out NetCarLane carLane))
                    {
                        max = math.max(max, carLane.m_SpeedLimit);
                    }
                }
            }

            return max;
        }
    }
}