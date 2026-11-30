using BelzontAdr.Utils.AggregateMarker;
using Colossal.Entities;
using Game.Net;
using System.Collections.Generic;
using Unity.Entities;

namespace BelzontAdr
{
    public static class AdrTrafficSignWalkUtil
    {
        public static bool TryBuildWalkContext(
          EntityManager entityManager,
          AdrMainSystem adrMain,
          AdrHighwayRoutesSystem highwayRoutes,
          Entity aggregate,
          DynamicBuffer<ADRNameAggregateElement> elements,
          out AdrTrafficSignWalkContext context)
        {
            context = default;
            if (elements.Length == 0
                || !AdrAggregateMarkerChainUtil.TryGetChainLengthMeters(
                  entityManager, adrMain, highwayRoutes, aggregate, elements, out float chainLength))
            {
                return false;
            }

            var hwCtx = AdrRoadAddressNumbering.HighwayNumberingContext.FromAdrAggregate(
              entityManager, adrMain, highwayRoutes, aggregate);
            if (!AdrRoadAddressNumbering.TryResolveInverseAggregate(
                  entityManager, elements, hwCtx.OrientationRef, out bool isInverse))
            {
                return false;
            }

            context = new AdrTrafficSignWalkContext(aggregate, elements, isInverse, chainLength);
            return true;
        }

        public static void BuildMemberSegments(
          EntityManager entityManager,
          in AdrTrafficSignWalkContext walk,
          List<AdrTrafficSignMemberSegment> segments)
        {
            segments.Clear();
            float globalCurrent = 0f;
            float advisoryLocalCurrent = 0f;
            int connectivityRunIndex = 0;
            int advisorySpanIndex = 0;
            for (int i = walk.IsInverseAggregate ? walk.Elements.Length - 1 : 0;
                 walk.IsInverseAggregate ? i >= 0 : i < walk.Elements.Length;
                 i += walk.IsInverseAggregate ? -1 : 1)
            {
                var element = walk.Elements[i];
                Entity edge = element.m_Edge;
                float length = 0f;
                if (edge != Entity.Null
                    && entityManager.TryGetComponent(edge, out Curve curve))
                {
                    length = curve.m_Length;
                }

                if (edge == Entity.Null || length < 0.001f)
                {
                    globalCurrent += length;
                    continue;
                }

                bool reversed = AdrRoadAddressNumbering.CheckSegmentReversion(
                  entityManager, walk.Elements, walk.IsInverseAggregate, i, element);
                bool splitConnectivity = false;
                bool splitAdvisory = false;

                entityManager.TryGetComponent<Edge>(edge, out var edgeData);
                var nodeStart = reversed ? edgeData.m_End : edgeData.m_Start;
                var nodeEnd = reversed ? edgeData.m_Start : edgeData.m_End;
                bool startIsCrossing = entityManager.TryGetBuffer<ConnectedEdge>(nodeStart, true, out var buff) && buff.Length > 2;
                bool endIsCrossing = entityManager.TryGetBuffer(nodeEnd, true, out buff) && buff.Length > 2;

                if (segments.Count > 0)
                {
                    var prev = segments[segments.Count - 1];
                    var probe = new AdrTrafficSignMemberSegment(
                      edge,
                      i,
                      globalCurrent,
                      advisoryLocalCurrent,
                      length,
                      reversed,
                      connectivityRunIndex,
                      advisorySpanIndex,
                      startIsCrossing,
                      endIsCrossing);
                    splitConnectivity = !AdrTrafficSignChainGeometryUtil.TryGetOrientedMemberJoint(
                      entityManager,
                      prev,
                      probe,
                      out _);
                    splitAdvisory = splitConnectivity
                      || (AdrTrafficSignChainGeometryUtil.TryGetChainEndNode(entityManager, prev, out Entity prevEnd)
                          && AdrTrafficSignChainRunUtil.IsCapReferenceNode(entityManager, prevEnd));
                }

                if (splitConnectivity)
                {
                    connectivityRunIndex++;
                }

                if (splitAdvisory)
                {
                    advisorySpanIndex++;
                    advisoryLocalCurrent = 0f;
                }

                segments.Add(new AdrTrafficSignMemberSegment(
                  edge,
                  i,
                  globalCurrent,
                  advisoryLocalCurrent,
                  length,
                  reversed,
                  connectivityRunIndex,
                  advisorySpanIndex,
                  startIsCrossing,
                  endIsCrossing));

                globalCurrent += length;
                advisoryLocalCurrent += length;
            }
        }

        public static void CollectJunctionNodesOnWalk(
          EntityManager entityManager,
          in AdrTrafficSignWalkContext walk,
          HashSet<Entity> nodes)
        {
            nodes.Clear();
            for (int i = 0; i < walk.Elements.Length; i++)
            {
                Entity edge = walk.Elements[i].m_Edge;
                if (edge == Entity.Null
                    || !entityManager.TryGetComponent(edge, out Edge netEdge))
                {
                    continue;
                }

                if (netEdge.m_Start != Entity.Null)
                {
                    nodes.Add(netEdge.m_Start);
                }

                if (netEdge.m_End != Entity.Null)
                {
                    nodes.Add(netEdge.m_End);
                }
            }
        }
    }
}