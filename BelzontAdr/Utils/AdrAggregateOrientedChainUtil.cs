using Colossal.Entities;
using Colossal.Mathematics;
using Game.Net;
using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;

namespace BelzontAdr
{
    /// <summary>
    /// Splits an ADR aggregate membership into contiguous edge chains and orients each chain
    /// independently so geometric distance 0 is the terminus nearer <c>OrientationRef</c>
    /// (highway <c>refStartPoint</c> / city zero).
    /// </summary>
    public static class AdrAggregateOrientedChainUtil
    {
        public struct OrientedChainMember
        {
            public int BufferIndex;
            public Entity Edge;
            /// <summary>When true, +chain walks the edge from <c>m_End</c> toward <c>m_Start</c>.</summary>
            public bool TraverseEndToStart;
        }

        public sealed class OrientedChain
        {
            public Entity AnchorEdge;
            public float LengthMeters;
            /// <summary>
            /// Continuous aggregate numbering offset: prior chains' lengths (does not restart at 0 per chain).
            /// Local walk meters + this offset = aggregate distance-along used for mileage/addresses.
            /// </summary>
            public float NumberingOffsetMeters;
            public readonly List<OrientedChainMember> Members = new(8);
        }

        /// <summary>
        /// Builds oriented chains from membership. Clears and fills <paramref name="output"/>.
        /// Each chain orients independently toward <paramref name="orientationRef"/>; numbering offsets
        /// accumulate in stable membership order so mileage does not restart per island.
        /// </summary>
        public static void BuildOrientedChains(
            EntityManager entityManager,
            DynamicBuffer<ADRNameAggregateElement> buffer,
            float2 orientationRef,
            List<OrientedChain> output)
        {
            output.Clear();
            if (buffer.Length == 0)
            {
                return;
            }

            var edges = new List<Entity>(buffer.Length);
            var bufferIndexByEdge = new Dictionary<Entity, int>(buffer.Length);
            for (int i = 0; i < buffer.Length; i++)
            {
                Entity edge = buffer[i].m_Edge;
                if (edge == Entity.Null || !entityManager.Exists(edge) || bufferIndexByEdge.ContainsKey(edge))
                {
                    continue;
                }

                bufferIndexByEdge[edge] = i;
                edges.Add(edge);
            }

            if (edges.Count == 0)
            {
                return;
            }

            var nodeToEdges = new Dictionary<Entity, List<Entity>>();
            for (int i = 0; i < edges.Count; i++)
            {
                if (!entityManager.TryGetComponent(edges[i], out Edge netEdge))
                {
                    continue;
                }

                AddIncident(nodeToEdges, netEdge.m_Start, edges[i]);
                AddIncident(nodeToEdges, netEdge.m_End, edges[i]);
            }

            var neighbors = new Dictionary<Entity, List<Entity>>(edges.Count);
            for (int i = 0; i < edges.Count; i++)
            {
                neighbors[edges[i]] = new List<Entity>(2);
            }

            foreach (var pair in nodeToEdges)
            {
                var atNode = pair.Value;
                for (int i = 0; i < atNode.Count; i++)
                {
                    for (int j = i + 1; j < atNode.Count; j++)
                    {
                        AddUnique(neighbors[atNode[i]], atNode[j]);
                        AddUnique(neighbors[atNode[j]], atNode[i]);
                    }
                }
            }

            var remaining = new HashSet<Entity>(edges);
            var islandScratch = new List<Entity>(edges.Count);
            var pathScratch = new List<Entity>(edges.Count);
            while (remaining.Count > 0)
            {
                Entity seed = Entity.Null;
                foreach (var e in remaining)
                {
                    seed = e;
                    break;
                }

                islandScratch.Clear();
                var queue = new Queue<Entity>();
                queue.Enqueue(seed);
                remaining.Remove(seed);
                while (queue.Count > 0)
                {
                    var cur = queue.Dequeue();
                    islandScratch.Add(cur);
                    if (!neighbors.TryGetValue(cur, out var nexts))
                    {
                        continue;
                    }

                    for (int i = 0; i < nexts.Count; i++)
                    {
                        if (remaining.Remove(nexts[i]))
                        {
                            queue.Enqueue(nexts[i]);
                        }
                    }
                }

                AppendIslandAsOrientedChains(
                    entityManager,
                    islandScratch,
                    neighbors,
                    nodeToEdges,
                    bufferIndexByEdge,
                    orientationRef,
                    pathScratch,
                    output);
            }

            AssignContinuousNumberingOffsets(output);
        }

        /// <summary>
        /// Stable order by earliest membership buffer index, then cumulative length offsets.
        /// </summary>
        private static void AssignContinuousNumberingOffsets(List<OrientedChain> chains)
        {
            if (chains.Count == 0)
            {
                return;
            }

            chains.Sort(CompareChainsByMembershipOrder);
            float offset = 0f;
            for (int i = 0; i < chains.Count; i++)
            {
                var chain = chains[i];
                chain.NumberingOffsetMeters = offset;
                offset += math.max(0f, chain.LengthMeters);
            }
        }

        private static int CompareChainsByMembershipOrder(OrientedChain a, OrientedChain b)
        {
            int aMin = MinMemberBufferIndex(a);
            int bMin = MinMemberBufferIndex(b);
            int cmp = aMin.CompareTo(bMin);
            if (cmp != 0)
            {
                return cmp;
            }

            return a.AnchorEdge.Index.CompareTo(b.AnchorEdge.Index);
        }

        private static int MinMemberBufferIndex(OrientedChain chain)
        {
            if (chain == null || chain.Members.Count == 0)
            {
                return int.MaxValue;
            }

            int min = chain.Members[0].BufferIndex;
            for (int i = 1; i < chain.Members.Count; i++)
            {
                min = math.min(min, chain.Members[i].BufferIndex);
            }

            return min;
        }

        /// <summary>
        /// Finds the oriented chain containing <paramref name="edge"/> and the member index within that chain.
        /// </summary>
        public static bool TryGetChainContainingEdge(
            EntityManager entityManager,
            DynamicBuffer<ADRNameAggregateElement> buffer,
            float2 orientationRef,
            Entity edge,
            List<OrientedChain> scratchChains,
            out OrientedChain chain,
            out int memberIndex)
        {
            chain = null;
            memberIndex = -1;
            BuildOrientedChains(entityManager, buffer, orientationRef, scratchChains);
            for (int c = 0; c < scratchChains.Count; c++)
            {
                var candidate = scratchChains[c];
                for (int m = 0; m < candidate.Members.Count; m++)
                {
                    if (candidate.Members[m].Edge == edge)
                    {
                        chain = candidate;
                        memberIndex = m;
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Aggregate distance-along: continuous numbering offset + local meters from the oriented chain start
        /// to <paramref name="curvePos"/> on the member edge.
        /// </summary>
        public static bool TryGetDistanceAlongChain(
            EntityManager entityManager,
            OrientedChain chain,
            int memberIndex,
            float curvePos,
            out float distanceAlongMeters)
        {
            distanceAlongMeters = 0f;
            if (chain == null || memberIndex < 0 || memberIndex >= chain.Members.Count)
            {
                return false;
            }

            float current = 0f;
            for (int i = 0; i < memberIndex; i++)
            {
                if (entityManager.TryGetComponent(chain.Members[i].Edge, out Curve prior))
                {
                    current += prior.m_Length;
                }
            }

            var member = chain.Members[memberIndex];
            if (!entityManager.TryGetComponent(member.Edge, out Curve curve))
            {
                return false;
            }

            var t = new Bounds1(
                member.TraverseEndToStart ? curvePos : 0f,
                member.TraverseEndToStart ? 1f : curvePos);
            float s = math.saturate(MathUtils.Length(curve.m_Bezier, t) / math.max(1f, curve.m_Length));
            distanceAlongMeters = chain.NumberingOffsetMeters + current + (s * curve.m_Length);
            return true;
        }

        /// <summary>
        /// Maps local chain meters (from oriented start) to edge + curve t within one chain.
        /// </summary>
        public static bool TryMapLocalDistanceToEdge(
            EntityManager entityManager,
            OrientedChain chain,
            float targetChainMeters,
            out Entity edge,
            out float curvePos,
            out bool traverseEndToStart)
        {
            edge = Entity.Null;
            curvePos = 0f;
            traverseEndToStart = false;
            if (chain == null || chain.Members.Count == 0 || targetChainMeters < 0f)
            {
                return false;
            }

            float current = 0f;
            for (int i = 0; i < chain.Members.Count; i++)
            {
                var member = chain.Members[i];
                float segmentStart = current;
                float segmentLength = 0f;
                bool hasCurve = entityManager.TryGetComponent(member.Edge, out Curve curve);
                if (hasCurve)
                {
                    segmentLength = curve.m_Length;
                }

                float segmentEnd = segmentStart + segmentLength;
                if (targetChainMeters <= segmentEnd + 0.001f || i == chain.Members.Count - 1)
                {
                    edge = member.Edge;
                    traverseEndToStart = member.TraverseEndToStart;
                    if (!hasCurve || segmentLength < 0.001f)
                    {
                        curvePos = 0f;
                        return edge != Entity.Null;
                    }

                    float localMeters = math.clamp(targetChainMeters - segmentStart, 0f, segmentLength);
                    float s = localMeters / segmentLength;
                    curvePos = member.TraverseEndToStart ? 1f - s : s;
                    return true;
                }

                current = segmentEnd;
            }

            return false;
        }

        private static void AppendIslandAsOrientedChains(
            EntityManager entityManager,
            List<Entity> island,
            Dictionary<Entity, List<Entity>> neighbors,
            Dictionary<Entity, List<Entity>> nodeToEdges,
            Dictionary<Entity, int> bufferIndexByEdge,
            float2 orientationRef,
            List<Entity> pathScratch,
            List<OrientedChain> output)
        {
            if (island.Count == 0)
            {
                return;
            }

            if (island.Count == 1)
            {
                Entity only = island[0];
                if (TryBuildSingleEdgeChain(entityManager, only, bufferIndexByEdge, orientationRef, out var single))
                {
                    output.Add(single);
                }

                return;
            }

            var used = new HashSet<Entity>();
            while (used.Count < island.Count)
            {
                pathScratch.Clear();
                if (!TryExtractNextPath(entityManager, island, neighbors, nodeToEdges, used, pathScratch)
                    || pathScratch.Count == 0)
                {
                    break;
                }

                if (TryOrientPathToChain(entityManager, pathScratch, bufferIndexByEdge, orientationRef, out var chain))
                {
                    output.Add(chain);
                }
            }
        }

        private static bool TryBuildSingleEdgeChain(
            EntityManager entityManager,
            Entity edge,
            Dictionary<Entity, int> bufferIndexByEdge,
            float2 orientationRef,
            out OrientedChain chain)
        {
            chain = null;
            if (!bufferIndexByEdge.TryGetValue(edge, out int bufferIndex)
                || !entityManager.TryGetComponent(edge, out Curve curve))
            {
                return false;
            }

            float2 startPos = curve.m_Bezier.a.xz;
            float2 endPos = curve.m_Bezier.d.xz;
            bool traverseEndToStart = math.distancesq(startPos, orientationRef) > math.distancesq(endPos, orientationRef);
            chain = new OrientedChain
            {
                AnchorEdge = edge,
                LengthMeters = curve.m_Length
            };
            chain.Members.Add(new OrientedChainMember
            {
                BufferIndex = bufferIndex,
                Edge = edge,
                TraverseEndToStart = traverseEndToStart
            });
            return true;
        }

        private static bool TryExtractNextPath(
            EntityManager entityManager,
            List<Entity> island,
            Dictionary<Entity, List<Entity>> neighbors,
            Dictionary<Entity, List<Entity>> nodeToEdges,
            HashSet<Entity> used,
            List<Entity> pathOut)
        {
            Entity startEdge = PickPathStartEdge(entityManager, island, nodeToEdges, used);
            if (startEdge == Entity.Null)
            {
                return false;
            }

            Entity cursorNode = PickWalkEntryNode(entityManager, startEdge, nodeToEdges, used);
            Entity current = startEdge;
            while (current != Entity.Null)
            {
                pathOut.Add(current);
                used.Add(current);
                if (!entityManager.TryGetComponent(current, out Edge netEdge))
                {
                    break;
                }

                Entity nextNode = netEdge.m_Start == cursorNode ? netEdge.m_End : netEdge.m_Start;
                Entity nextEdge = PickUnusedNeighborAtNode(current, nextNode, nodeToEdges, used);
                if (nextEdge == Entity.Null)
                {
                    break;
                }

                cursorNode = nextNode;
                current = nextEdge;
            }

            return pathOut.Count > 0;
        }

        private static Entity PickPathStartEdge(
            EntityManager entityManager,
            List<Entity> island,
            Dictionary<Entity, List<Entity>> nodeToEdges,
            HashSet<Entity> used)
        {
            Entity bestEndpoint = Entity.Null;
            int bestEndpointIndex = int.MaxValue;
            Entity bestAny = Entity.Null;
            int bestAnyIndex = int.MaxValue;
            for (int i = 0; i < island.Count; i++)
            {
                Entity edge = island[i];
                if (used.Contains(edge))
                {
                    continue;
                }

                int index = edge.Index;
                if (index < bestAnyIndex)
                {
                    bestAnyIndex = index;
                    bestAny = edge;
                }

                if (!entityManager.TryGetComponent(edge, out Edge netEdge))
                {
                    continue;
                }

                if (CountUnusedAtNode(netEdge.m_Start, nodeToEdges, used) == 1
                    || CountUnusedAtNode(netEdge.m_End, nodeToEdges, used) == 1)
                {
                    if (index < bestEndpointIndex)
                    {
                        bestEndpointIndex = index;
                        bestEndpoint = edge;
                    }
                }
            }

            return bestEndpoint != Entity.Null ? bestEndpoint : bestAny;
        }

        private static Entity PickWalkEntryNode(
            EntityManager entityManager,
            Entity startEdge,
            Dictionary<Entity, List<Entity>> nodeToEdges,
            HashSet<Entity> used)
        {
            if (!entityManager.TryGetComponent(startEdge, out Edge netEdge))
            {
                return Entity.Null;
            }

            int startDeg = CountUnusedAtNode(netEdge.m_Start, nodeToEdges, used);
            int endDeg = CountUnusedAtNode(netEdge.m_End, nodeToEdges, used);
            if (startDeg == 1 && endDeg != 1)
            {
                return netEdge.m_Start;
            }

            if (endDeg == 1 && startDeg != 1)
            {
                return netEdge.m_End;
            }

            return netEdge.m_Start.Index <= netEdge.m_End.Index ? netEdge.m_Start : netEdge.m_End;
        }

        private static Entity PickUnusedNeighborAtNode(
            Entity current,
            Entity node,
            Dictionary<Entity, List<Entity>> nodeToEdges,
            HashSet<Entity> used)
        {
            if (node == Entity.Null || !nodeToEdges.TryGetValue(node, out var atNode))
            {
                return Entity.Null;
            }

            Entity best = Entity.Null;
            int bestIndex = int.MaxValue;
            for (int i = 0; i < atNode.Count; i++)
            {
                Entity edge = atNode[i];
                if (edge == current || used.Contains(edge))
                {
                    continue;
                }

                if (edge.Index < bestIndex)
                {
                    bestIndex = edge.Index;
                    best = edge;
                }
            }

            return best;
        }

        private static int CountUnusedAtNode(
            Entity node,
            Dictionary<Entity, List<Entity>> nodeToEdges,
            HashSet<Entity> used)
        {
            if (node == Entity.Null || !nodeToEdges.TryGetValue(node, out var atNode))
            {
                return 0;
            }

            int live = 0;
            for (int i = 0; i < atNode.Count; i++)
            {
                if (!used.Contains(atNode[i]))
                {
                    live++;
                }
            }

            return live;
        }

        private static bool TryOrientPathToChain(
            EntityManager entityManager,
            List<Entity> path,
            Dictionary<Entity, int> bufferIndexByEdge,
            float2 orientationRef,
            out OrientedChain chain)
        {
            chain = null;
            if (path.Count == 0)
            {
                return false;
            }

            if (!TryGetPathTerminusWorld(entityManager, path, forward: true, out float2 startPos, out _)
                || !TryGetPathTerminusWorld(entityManager, path, forward: false, out float2 endPos, out _))
            {
                return false;
            }

            bool reversePath = math.distancesq(startPos, orientationRef) > math.distancesq(endPos, orientationRef);
            if (!TryGetPathTerminusWorld(entityManager, path, forward: !reversePath, out _, out Entity orientedStartNode)
                || orientedStartNode == Entity.Null)
            {
                return false;
            }

            chain = new OrientedChain();
            float length = 0f;
            Entity arriveFrom = orientedStartNode;

            int begin = reversePath ? path.Count - 1 : 0;
            int end = reversePath ? -1 : path.Count;
            int step = reversePath ? -1 : 1;
            for (int i = begin; i != end; i += step)
            {
                Entity edge = path[i];
                if (!bufferIndexByEdge.TryGetValue(edge, out int bufferIndex)
                    || !entityManager.TryGetComponent(edge, out Edge netEdge)
                    || !entityManager.TryGetComponent(edge, out Curve curve))
                {
                    continue;
                }

                // Leave arriveFrom along this edge toward the opposite node.
                bool traverseEndToStart = arriveFrom == netEdge.m_End;
                if (arriveFrom != netEdge.m_Start && arriveFrom != netEdge.m_End)
                {
                    // Path discontinuity — fall back to nearer-end orientation for this edge.
                    traverseEndToStart = math.distancesq(curve.m_Bezier.a.xz, orientationRef)
                        > math.distancesq(curve.m_Bezier.d.xz, orientationRef);
                    arriveFrom = traverseEndToStart ? netEdge.m_End : netEdge.m_Start;
                }

                chain.Members.Add(new OrientedChainMember
                {
                    BufferIndex = bufferIndex,
                    Edge = edge,
                    TraverseEndToStart = traverseEndToStart
                });
                length += curve.m_Length;
                arriveFrom = traverseEndToStart ? netEdge.m_Start : netEdge.m_End;
            }

            if (chain.Members.Count == 0)
            {
                chain = null;
                return false;
            }

            chain.AnchorEdge = chain.Members[0].Edge;
            chain.LengthMeters = length;
            return true;
        }

        private static bool TryGetPathTerminusWorld(
            EntityManager entityManager,
            List<Entity> path,
            bool forward,
            out float2 terminus,
            out Entity terminusNode)
        {
            terminus = default;
            terminusNode = Entity.Null;
            if (path.Count == 0)
            {
                return false;
            }

            Entity edge = forward ? path[0] : path[^1];
            Entity neighbor = path.Count > 1
                ? (forward ? path[1] : path[^2])
                : Entity.Null;

            if (!entityManager.TryGetComponent(edge, out Edge netEdge)
                || !entityManager.TryGetComponent(edge, out Curve curve))
            {
                return false;
            }

            if (neighbor == Entity.Null)
            {
                terminus = forward ? curve.m_Bezier.a.xz : curve.m_Bezier.d.xz;
                terminusNode = forward ? netEdge.m_Start : netEdge.m_End;
                return true;
            }

            if (!entityManager.TryGetComponent(neighbor, out Edge neighborEdge))
            {
                return false;
            }

            // Terminus is the node of `edge` that is not shared with the neighbor toward the path interior.
            Entity shared = SharedNode(netEdge, neighborEdge);
            if (shared == Entity.Null)
            {
                terminus = forward ? curve.m_Bezier.a.xz : curve.m_Bezier.d.xz;
                terminusNode = forward ? netEdge.m_Start : netEdge.m_End;
                return true;
            }

            terminusNode = netEdge.m_Start == shared ? netEdge.m_End : netEdge.m_Start;
            terminus = terminusNode == netEdge.m_Start ? curve.m_Bezier.a.xz : curve.m_Bezier.d.xz;
            return true;
        }

        private static Entity SharedNode(Edge a, Edge b)
        {
            if (a.m_Start == b.m_Start || a.m_Start == b.m_End)
            {
                return a.m_Start;
            }

            if (a.m_End == b.m_Start || a.m_End == b.m_End)
            {
                return a.m_End;
            }

            return Entity.Null;
        }

        private static void AddIncident(Dictionary<Entity, List<Entity>> nodeToEdges, Entity node, Entity edge)
        {
            if (node == Entity.Null)
            {
                return;
            }

            if (!nodeToEdges.TryGetValue(node, out var list))
            {
                list = new List<Entity>(2);
                nodeToEdges[node] = list;
            }

            AddUnique(list, edge);
        }

        private static void AddUnique(List<Entity> list, Entity edge)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == edge)
                {
                    return;
                }
            }

            list.Add(edge);
        }
    }
}
