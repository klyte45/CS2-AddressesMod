using Colossal.Entities;
using Game.Net;
using NetCarLane = Game.Net.CarLane;
using NetSubLane = Game.Net.SubLane;
using System;
using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;

namespace BelzontAdr
{
    /// <summary>Precedence, advisory, and 100 m spacing after WS-02 raw merge (doc 15–16).</summary>
    public static class AdrTrafficSignPostProcessUtil
    {
        private readonly struct SignKey : IEquatable<SignKey>
        {
            public readonly CtbWarningSignCode Code;
            public readonly TrafficSignAnchorKind AnchorKind;
            public readonly Entity ConditionAnchor;
            public readonly AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection Travel;

            public SignKey(in AdrTrafficSignRawCandidate raw)
            {
                Code = raw.SignCode;
                AnchorKind = raw.AnchorKind;
                ConditionAnchor = raw.ConditionAnchor;
                Travel = raw.TravelDirection;
            }

            public bool Equals(SignKey other)
                => Code == other.Code
                    && AnchorKind == other.AnchorKind
                    && ConditionAnchor == other.ConditionAnchor
                    && Travel == other.Travel;

            public override bool Equals(object obj) => obj is SignKey other && Equals(other);

            public override int GetHashCode()
            {
                unchecked
                {
                    int h = (int)Code;
                    h = (h * 397) ^ (int)AnchorKind;
                    h = (h * 397) ^ ConditionAnchor.GetHashCode();
                    h = (h * 397) ^ (int)Travel;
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
            for (int i = 0; i < raw.Count; i++)
            {
                var item = raw[i];
                if (item.SignCode == CtbWarningSignCode.None)
                {
                    continue;
                }

                float advisory = ComputeAdvisoryMeters(entityManager, in item);
                float ideal = item.ConditionChainMeter - advisory;
                output.Add(new AdrTrafficSignPlacementCandidate
                {
                    Raw = item,
                    IdealChainMeter = ideal,
                    PlacedChainMeter = ideal,
                });
            }

            if (output.Count == 0)
            {
                return;
            }

            output.Sort(ComparePlacementOrder);
            ApplySpacingRedistribution(chainLengthMeters, output);
            TryBackwardPushTerminalOverflow(chainLengthMeters, output);

            for (int i = 0; i < output.Count; i++)
            {
                var placement = output[i];
                float condStart = placement.Raw.ConditionChainMeter;
                float condEnd = placement.Raw.ConditionEndChainMeter;
                if (condEnd < condStart + 0.001f)
                {
                    condEnd = condStart;
                }

                float placed = placement.PlacedChainMeter;
                float distStart = math.max(0f, condStart - placed);
                float distEnd = math.max(distStart, condEnd - placed);
                placement.DistanceToConditionMeters = distStart;
                placement.DistanceToConditionEndMeters = distEnd;
                output[i] = placement;
            }
        }

        public static void ApplyPrecedence(List<AdrTrafficSignRawCandidate> raw)
        {
            if (raw.Count <= 1)
            {
                return;
            }

            DedupeExact(raw);

            var byAnchor = new Dictionary<AnchorKey, List<CtbWarningSignCode>>(raw.Count);
            for (int i = 0; i < raw.Count; i++)
            {
                var key = new AnchorKey(raw[i]);
                if (!byAnchor.TryGetValue(key, out var codes))
                {
                    codes = new List<CtbWarningSignCode>(4);
                    byAnchor[key] = codes;
                }

                codes.Add(raw[i].SignCode);
            }

            var remove = new HashSet<int>();
            for (int i = 0; i < raw.Count; i++)
            {
                var candidate = raw[i];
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
            CtbWarningSignCode code,
            List<CtbWarningSignCode> atAnchor,
            in AdrTrafficSignRawCandidate candidate)
        {
            if (code == CtbWarningSignCode.A6_CruzamentoVias
                && (Contains(atAnchor, CtbWarningSignCode.A12_Rotatoria)
                    || Contains(atAnchor, CtbWarningSignCode.A14_Semaforo)
                    || Contains(atAnchor, CtbWarningSignCode.A40_FerroviaComBarreira)
                    || Contains(atAnchor, CtbWarningSignCode.A39_FerroviaSemBarreira)
                    || Contains(atAnchor, CtbWarningSignCode.A16_BondeVLT)))
            {
                return true;
            }

            if (IsRoadIntersectionFamily(code)
                && (Contains(atAnchor, CtbWarningSignCode.A40_FerroviaComBarreira)
                    || Contains(atAnchor, CtbWarningSignCode.A39_FerroviaSemBarreira)
                    || Contains(atAnchor, CtbWarningSignCode.A16_BondeVLT)))
            {
                return true;
            }

            if (IsA7(code) && ContainsMatchingA13(atAnchor, code))
            {
                return true;
            }

            if (IsA2(code) && ContainsMatchingA1(atAnchor, code))
            {
                return true;
            }

            if (IsA2(code) && ContainsMatchingA3(atAnchor, code))
            {
                return true;
            }

            return false;
        }

        private static bool Contains(List<CtbWarningSignCode> list, CtbWarningSignCode code)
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

        private static bool IsRoadIntersectionFamily(CtbWarningSignCode code)
            => code is CtbWarningSignCode.A6_CruzamentoVias
                or CtbWarningSignCode.A7a_ViaLateralEsquerda
                or CtbWarningSignCode.A7b_ViaLateralDireita
                or CtbWarningSignCode.A8_IntersecaoT
                or CtbWarningSignCode.A9_BifurcacaoY
                or CtbWarningSignCode.A12_Rotatoria
                or CtbWarningSignCode.A13a_ConfluenciaEsquerda
                or CtbWarningSignCode.A13b_ConfluenciaDireita;

        private static bool IsA7(CtbWarningSignCode code)
            => code is CtbWarningSignCode.A7a_ViaLateralEsquerda
                or CtbWarningSignCode.A7b_ViaLateralDireita;

        private static bool IsA2(CtbWarningSignCode code)
            => code is CtbWarningSignCode.A2a_CurvaEsquerda
                or CtbWarningSignCode.A2b_CurvaDireita;

        private static bool ContainsMatchingA13(List<CtbWarningSignCode> atAnchor, CtbWarningSignCode a7)
        {
            if (a7 == CtbWarningSignCode.A7a_ViaLateralEsquerda)
            {
                return Contains(atAnchor, CtbWarningSignCode.A13a_ConfluenciaEsquerda);
            }

            if (a7 == CtbWarningSignCode.A7b_ViaLateralDireita)
            {
                return Contains(atAnchor, CtbWarningSignCode.A13b_ConfluenciaDireita);
            }

            return false;
        }

        private static bool ContainsMatchingA1(List<CtbWarningSignCode> atAnchor, CtbWarningSignCode a2)
        {
            CtbWarningSignCode a1 = a2 == CtbWarningSignCode.A2a_CurvaEsquerda
                ? CtbWarningSignCode.A1a_CurvaAcentuadaEsquerda
                : CtbWarningSignCode.A1b_CurvaAcentuadaDireita;
            return Contains(atAnchor, a1);
        }

        private static bool ContainsMatchingA3(List<CtbWarningSignCode> atAnchor, CtbWarningSignCode a2)
        {
            CtbWarningSignCode a3 = a2 == CtbWarningSignCode.A2a_CurvaEsquerda
                ? CtbWarningSignCode.A3a_PistaSinuosaEsquerda
                : CtbWarningSignCode.A3b_PistaSinuosaDireita;
            return Contains(atAnchor, a3);
        }

        private static int ComparePlacementOrder(AdrTrafficSignPlacementCandidate a, AdrTrafficSignPlacementCandidate b)
        {
            int cmp = a.IdealChainMeter.CompareTo(b.IdealChainMeter);
            if (cmp != 0)
            {
                return cmp;
            }

            int rankA = GetPrecedenceRank(a.Raw.SignCode);
            int rankB = GetPrecedenceRank(b.Raw.SignCode);
            cmp = rankB.CompareTo(rankA);
            if (cmp != 0)
            {
                return cmp;
            }

            return ((int)a.Raw.SignCode).CompareTo((int)b.Raw.SignCode);
        }

        private static int GetPrecedenceRank(CtbWarningSignCode code)
        {
            return code switch
            {
                CtbWarningSignCode.A12_Rotatoria => 7,
                CtbWarningSignCode.A14_Semaforo => 6,
                CtbWarningSignCode.A40_FerroviaComBarreira => 5,
                CtbWarningSignCode.A39_FerroviaSemBarreira => 5,
                CtbWarningSignCode.A16_BondeVLT => 5,
                CtbWarningSignCode.A13a_ConfluenciaEsquerda => 4,
                CtbWarningSignCode.A13b_ConfluenciaDireita => 4,
                CtbWarningSignCode.A1a_CurvaAcentuadaEsquerda => 3,
                CtbWarningSignCode.A1b_CurvaAcentuadaDireita => 3,
                CtbWarningSignCode.A3a_PistaSinuosaEsquerda => 2,
                CtbWarningSignCode.A3b_PistaSinuosaDireita => 2,
                _ => 1,
            };
        }

        private static void ApplySpacingRedistribution(float chainLength, List<AdrTrafficSignPlacementCandidate> list)
        {
            if (list.Count == 0)
            {
                return;
            }

            float spacing = AdrTrafficSignPlacementTunables.MinSignSpacingMeters;
            var first = list[0];
            first.PlacedChainMeter = math.clamp(first.IdealChainMeter, 0f, chainLength);
            list[0] = first;

            for (int i = 1; i < list.Count; i++)
            {
                var item = list[i];
                float prev = list[i - 1].PlacedChainMeter;
                float placed = math.max(item.IdealChainMeter, prev + spacing);
                item.PlacedChainMeter = math.clamp(placed, 0f, chainLength);
                list[i] = item;
            }
        }

        private static void TryBackwardPushTerminalOverflow(
            float chainLength,
            List<AdrTrafficSignPlacementCandidate> list)
        {
            if (list.Count == 0)
            {
                return;
            }

            float spacing = AdrTrafficSignPlacementTunables.MinSignSpacingMeters;
            int last = list.Count - 1;
            if (list[last].IdealChainMeter <= chainLength + 0.001f
                && list[last].PlacedChainMeter < chainLength - 0.001f)
            {
                return;
            }

            for (int iter = 0; iter < AdrTrafficSignPlacementTunables.BackwardPushMaxIterations; iter++)
            {
                bool moved = false;
                for (int i = last; i >= 0; i--)
                {
                    var item = list[i];
                    float cap = i == last ? chainLength : list[i + 1].PlacedChainMeter - spacing;
                    if (item.PlacedChainMeter > cap + 0.001f)
                    {
                        item.PlacedChainMeter = math.max(0f, cap);
                        list[i] = item;
                        moved = true;
                    }
                }

                if (!moved)
                {
                    break;
                }
            }

            if (list.Count * spacing > chainLength + 0.001f)
            {
                // Chain too short: keep as many leading signs as fit; last resort trim from the end.
                int keep = Math.Max(1, (int)math.floor(chainLength / spacing) + 1);
                if (keep < list.Count)
                {
                    list.RemoveRange(keep, list.Count - keep);
                }
            }
        }

        private static float ComputeAdvisoryMeters(EntityManager entityManager, in AdrTrafficSignRawCandidate raw)
        {
            float perCode = GetPerCodeAdvisoryOverride(raw.SignCode);
            if (perCode > 0f)
            {
                return perCode;
            }

            float scale = ComputeSpeedScale(entityManager, in raw);
            return AdrTrafficSignPlacementTunables.GlobalDefaultAdvisoryMeters * scale;
        }

        private static float GetPerCodeAdvisoryOverride(CtbWarningSignCode code)
        {
            return code switch
            {
                CtbWarningSignCode.A14_Semaforo => 250f,
                CtbWarningSignCode.A39_FerroviaSemBarreira => 300f,
                CtbWarningSignCode.A40_FerroviaComBarreira => 300f,
                CtbWarningSignCode.A16_BondeVLT => 300f,
                CtbWarningSignCode.A33a_AreaEscolar => 200f,
                CtbWarningSignCode.A33b_PassagemEscolares => 200f,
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