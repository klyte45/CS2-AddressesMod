using BelzontAdr.Psl;
using BridgeWE;
using Colossal.Entities;
using Game.Buildings;
using Game.Common;
using Game.Net;
using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace BelzontAdr
{
    /// <summary>
    /// Street-plate number-range formulae (moved from VTO StreetPlateFn.GetNumberRange).
    /// Uses WE overridable <see cref="AdrUpdateGroups.BuildingAddress"/> — no custom Addresses range group.
    /// </summary>
    [ModFormulaCategory("K45::ADR.formulaCategory[streetAddress]")]
    public static class AdrStreetAddressWEFn
    {
        public struct AdrStreetNumberRangeCache : IComponentData
        {
            public int thisMinNumber;
            public int thisMaxNumber;
            public int otherMinNumber;
            public int otherMaxNumber;
            public bool thisNodeIsMinNumber;
            public bool otherNodeIsMinNumber;
            public Entity thisEdge;
            public Entity otherEdge;
            public Colossal.Hash128 thisVersion;
            public Colossal.Hash128 otherVersion;

            public readonly bool IsUpToDate(Entity edge, Colossal.Hash128 version)
                => (edge == thisEdge && version == thisVersion) || (edge == otherEdge && version == otherVersion);
        }

        public struct StreetNumberRange
        {
            public bool thisNodeIsMinNumber;
            public int maxNumber;
            public int minNumber;

            public readonly string FormatWithSeparator(Dictionary<string, string> vars)
            {
                var separator = vars.TryGetValue("separator", out var sep) ? sep : " ~ ";
                return vars.ContainsKey("inverted") != thisNodeIsMinNumber ? $"{maxNumber}{separator}{minNumber}" : $"{minNumber}{separator}{maxNumber}";
            }
        }

        [ModFormula(typeof(StreetNumberRange), RequiredUpdateGroups = new uint[]
        {
            AdrUpdateGroups.BuildingAddress,
            AdrUpdateGroups.AdrNameAggregateMembership,
            AdrUpdateGroups.RoadAggregation,
            AdrUpdateGroups.RoadNodeExtraData,
        })]
        public static StreetNumberRange GetNumberRange(Entity reference, Dictionary<string, string> vars)
        {
            var data = WERoadFnBridge.GetFromPropByTargetVar(reference, vars);
            if (data.RefEdge == Entity.Null)
            {
                return default;
            }

            var em = World.DefaultGameObjectInjectionWorld.EntityManager;
            if (em.TryGetComponent<AdrStreetNumberRangeCache>(reference, out var cachedData))
            {
                // Edge address caches are dropped on ADR membership changes; do not trust prop cache then.
                bool edgeCachesLive = em.HasComponent<AdrEdgeNodeInformation>(cachedData.thisEdge)
                    && (cachedData.otherEdge == Entity.Null || em.HasComponent<AdrEdgeNodeInformation>(cachedData.otherEdge));
                if (cachedData.IsUpToDate(data.RefEdge, data.VersionIdentifier) && edgeCachesLive)
                {
                    return ToRange(data.RefEdge, cachedData);
                }

                AdrEdgeAddressRangeSystem.EnqueueToRun((ecb) =>
                {
                    ecb.RemoveComponent<AdrStreetNumberRangeCache>(reference);
                });
            }

            cachedData = UpdateCache(reference, em);
            if (cachedData.thisEdge == Entity.Null)
            {
                return default;
            }

            return ToRange(data.RefEdge, cachedData);
        }

        private static StreetNumberRange ToRange(Entity refEdge, AdrStreetNumberRangeCache cachedData)
        {
            bool isThisNode = refEdge == cachedData.thisEdge;
            return new StreetNumberRange
            {
                thisNodeIsMinNumber = isThisNode ? cachedData.thisNodeIsMinNumber : cachedData.otherNodeIsMinNumber,
                minNumber = isThisNode ? cachedData.thisMinNumber : cachedData.otherMinNumber,
                maxNumber = isThisNode ? cachedData.thisMaxNumber : cachedData.otherMaxNumber
            };
        }

        private static AdrStreetNumberRangeCache UpdateCache(Entity reference, EntityManager em)
        {
            var dataThis = WERoadFnBridge.GetRoadOwnSegmentForProp(reference);
            var dataOther = WERoadFnBridge.GetRoadSideSegmentForProp(reference);

            MapNumberRange(reference, dataThis, em, out bool thisNodeIsAtEnd, out int thisMinNumber, out int thisMaxNumber, out bool successThis);
            MapNumberRange(reference, dataOther, em, out bool otherNodeIsAtEnd, out int otherMinNumber, out int otherMaxNumber, out bool successOther);
            if (!successOther || !successThis)
            {
                return default;
            }

            AdrStreetNumberRangeCache cacheData = new()
            {
                thisMinNumber = thisMinNumber,
                thisMaxNumber = thisMaxNumber,
                thisEdge = dataThis.RefEdge,
                otherEdge = dataOther.RefEdge,
                thisVersion = dataThis.VersionIdentifier,
                otherVersion = dataOther.VersionIdentifier,
                otherMaxNumber = otherMaxNumber,
                otherMinNumber = otherMinNumber,
                thisNodeIsMinNumber = thisNodeIsAtEnd,
                otherNodeIsMinNumber = otherNodeIsAtEnd,
            };
            AdrEdgeAddressRangeSystem.EnqueueToRun((ecb) =>
            {
                ecb.AddComponent(reference, cacheData);
            });
            return cacheData;
        }

        private static void MapNumberRange(
            Entity reference,
            (Entity RefEdge, ushort AzimuthDirection16bits, float3 CenterPoint, float3 RefPoint, Colossal.Hash128 VersionIdentifier) data,
            EntityManager em,
            out bool nodeIsMinNumber,
            out int minNumber,
            out int maxNumber,
            out bool success)
        {
            var nextEdge = data.RefEdge;
            var refNode = em.GetComponentData<Owner>(reference).m_Owner;
            minNumber = int.MaxValue;
            maxNumber = int.MinValue;
            success = true;
            while (em.TryGetComponent<Edge>(nextEdge, out var edgeNodes))
            {
                if (!em.TryGetComponent<AdrEdgeNodeInformation>(nextEdge, out var edgeNodeInfo))
                {
                    AdrEdgeAddressRangeSystem.UpdateEdgeData(nextEdge);
                    success = false;
                }
                else
                {
                    if (edgeNodeInfo.minNumber < minNumber)
                    {
                        minNumber = edgeNodeInfo.minNumber;
                    }
                    if (edgeNodeInfo.maxNumber > maxNumber)
                    {
                        maxNumber = edgeNodeInfo.maxNumber;
                    }
                }
                var otherNode = edgeNodes.m_Start == refNode
                    ? edgeNodes.m_End
                    : edgeNodes.m_Start;

                if (em.TryGetBuffer<ConnectedEdge>(otherNode, true, out var edgesConnected)
                    && edgesConnected.Length == 2
                    && SameAddressAggregation(em, edgesConnected[0].m_Edge, edgesConnected[1].m_Edge))
                {
                    nextEdge = edgesConnected[0].m_Edge == nextEdge
                        ? edgesConnected[1].m_Edge
                        : edgesConnected[0].m_Edge;
                    refNode = otherNode;
                }
                else
                {
                    break;
                }
            }

            BuildingUtils.GetAddress(em, reference, data.RefEdge, 0f, out _, out var startSegmentNumber);
            var numberSide = startSegmentNumber & 1;
            maxNumber &= ~1;
            minNumber &= ~1;
            maxNumber |= numberSide;
            minNumber |= numberSide;

            BuildingUtils.GetAddress(em, reference, data.RefEdge, 1f, out _, out var endSegmentNumber);

            var edgeCurve = em.GetComponentData<Curve>(data.RefEdge);

            nodeIsMinNumber = (Vector3)edgeCurve.m_Bezier.a == (Vector3)data.CenterPoint == (startSegmentNumber < endSegmentNumber);
        }

        /// <summary>
        /// Continuity for plate number-range walks: prefer ADR membership when either edge is linked; else vanilla <see cref="Aggregated"/>.
        /// </summary>
        private static bool SameAddressAggregation(EntityManager em, Entity edgeA, Entity edgeB)
        {
            bool aAdr = AdrRoadAddressNumbering.TryGetAdrAggregate(em, edgeA, out var adrA);
            bool bAdr = AdrRoadAddressNumbering.TryGetAdrAggregate(em, edgeB, out var adrB);
            if (aAdr || bAdr)
                return aAdr && bAdr && adrA == adrB;

            return em.TryGetComponent(edgeA, out Aggregated aggA)
                && em.TryGetComponent(edgeB, out Aggregated aggB)
                && aggA.m_Aggregate == aggB.m_Aggregate
                && aggA.m_Aggregate != Entity.Null;
        }
    }
}
