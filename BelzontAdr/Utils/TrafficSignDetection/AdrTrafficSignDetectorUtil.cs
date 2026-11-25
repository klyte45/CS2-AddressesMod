using System.Collections.Generic;
using Unity.Entities;

namespace BelzontAdr
{
    /// <summary>Facade that runs WS-02 util libraries and merges raw candidates (no post-process).</summary>
    public static class AdrTrafficSignDetectorUtil
    {
        private static readonly List<AdrTrafficSignMemberSegment> s_segments = new(64);
        private static readonly HashSet<Entity> s_junctionNodes = new(32);

        public static void CollectRawCandidates(
            EntityManager entityManager,
            AdrMainSystem adrMain,
            AdrHighwayRoutesSystem highwayRoutes,
            Entity aggregate,
            DynamicBuffer<ADRNameAggregateElement> elements,
            List<AdrTrafficSignRawCandidate> output)
        {
            output.Clear();
            if (!AdrTrafficSignWalkUtil.TryBuildWalkContext(
                    entityManager, adrMain, highwayRoutes, aggregate, elements, out var walk))
            {
                return;
            }

            AdrTrafficSignWalkUtil.BuildMemberSegments(entityManager, walk, s_segments);
            AdrTrafficSignWalkUtil.CollectJunctionNodesOnWalk(entityManager, walk, s_junctionNodes);

            AdrTrafficSignCurveUtil.CollectRawCandidates(entityManager, walk, s_segments, output);
            AdrTrafficSignNodeUtil.CollectRawCandidates(
                entityManager, adrMain, highwayRoutes, walk, s_junctionNodes, output);
            AdrTrafficSignProfileUtil.CollectRawCandidates(entityManager, walk, s_segments, output);
            AdrTrafficSignProximityUtil.CollectRawCandidates(
                entityManager, adrMain, highwayRoutes, walk, s_junctionNodes, output);
        }
    }
}