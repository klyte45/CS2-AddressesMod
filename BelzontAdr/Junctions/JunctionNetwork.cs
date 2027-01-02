using Belzont.Utils;
using Colossal.Entities;
using Game.Common;
using Game.Net;
using Game.Tools;
using Game.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Entities;
using Unity.Mathematics;
using static BelzontAdr.AdrAggregateOrientedChainUtil;
using static BelzontAdr.AdrRoadAddressNumbering;

namespace BelzontAdr
{
    internal readonly struct JunctionRange
    {
        public readonly Entity Group, Start, End;
        public JunctionRange(Entity group, Entity start, Entity end)
        {
            Group = group;
            Start = start;
            End = end;
        }
    }

    public sealed class JunctionApproach
    {
        public string route = "", road = "", number = "", distance = "", range = "";
        public float low, high, meters;
        public int nodes;
        public bool adjacentFork;
    }

    internal sealed class JunctionPreview
    {
        public readonly List<JunctionApproach> Approaches = new();
        public readonly HashSet<Entity> Through = new();
        public readonly HashSet<Entity> Nodes = new();
        public readonly HashSet<Entity> Forks = new();
        public readonly HashSet<Entity> MissingNodes = new();
        public HashSet<Entity> Automatic = new();
        public readonly HashSet<Entity> Ramps = new();
        public bool HighwayOnly;
        public float3 Anchor;
        public float Footprint;
        public string Error = "";
    }

    // Short-lived cache shared by all junctions in one refresh. Never keep
    // DynamicBuffers across ECS structural changes.
    internal sealed class JunctionNetwork
    {
        private readonly EntityManager em;
        private readonly AdrMainSystem main;
        private readonly AdrHighwayRoutesSystem routes;
        private readonly NameSystem names;
        private readonly Dictionary<Entity, List<OrientedChain>> chains = new();

        public JunctionNetwork(EntityManager em, AdrMainSystem main, AdrHighwayRoutesSystem routes, NameSystem names)
        {
            this.em = em;
            this.main = main;
            this.routes = routes;
            this.names = names;
        }

        private bool Live(Entity e) => e != Entity.Null && em.Exists(e)
            && !em.HasComponent<Deleted>(e) && !em.HasComponent<Temp>(e);

        private bool Road(Entity edge) => Live(edge) && em.HasComponent<Edge>(edge)
            && AdrNetKindUtil.TryGetNetKind(em, edge, out var kind) && kind == AdrNetKind.Road;

        // A node hit can belong to both carriageways. Keep every option until
        // we know the other endpoint. An edge hit breaks ties between them.
        public HashSet<Entity> IncidentGroups(Entity node, Entity edge, out Entity preferred)
        {
            var groups = new HashSet<Entity>();
            preferred = Entity.Null;
            if (!Live(node) || !em.HasComponent<Node>(node)
                || !em.TryGetBuffer(node, true, out DynamicBuffer<ConnectedEdge> edges)) return groups;
            for (int i = 0; i < edges.Length; i++)
            {
                Entity road = edges[i].m_Edge;
                if (!Road(road) || !TryGetAdrAggregate(em, road, out var group)) continue;
                groups.Add(group);
                if (road == edge) preferred = group;
            }
            if (groups.Count == 1) preferred = groups.First();
            return groups;
        }

        private sealed class Span
        {
            public JunctionApproach View;
            public bool EndsAtFork;
            public Entity AdjacentFork;
            public readonly Dictionary<Entity, float> Stations = new();
            public readonly List<Entity> Through = new();
        }

        private Span Resolve(JunctionRange range, JunctionApproach view, HashSet<Entity> missing)
        {
            if (!Live(range.Group) || !em.HasComponent<ADRNameAggregate>(range.Group)
                || !em.TryGetBuffer(range.Group, true, out DynamicBuffer<ADRNameAggregateElement> buffer))
                return null;

            if (em.TryGetComponent(range.Group, out ADRNameAggregateHighwayData data)
                && data.HasHighwayRoute && routes.TryGetHighwayData(data.highwayDataId, out var hw))
            {
                view.route = data.highwayDataId.ToString();
                view.road = hw.prefix + "-" + hw.suffix;
            }
            else view.road = names.GetName(range.Group).Translate();

            // Keep the highway in the repair list if a picked node disappeared.
            if (!Live(range.Start) || !Live(range.End)
                || !em.HasComponent<Node>(range.Start) || !em.HasComponent<Node>(range.End)) return null;

            var context = HighwayNumberingContext.FromAdrAggregate(em, main, routes, range.Group);
            if (!chains.TryGetValue(range.Group, out var paths))
            {
                chains[range.Group] = paths = new();
                BuildOrientedChains(em, buffer, context.OrientationRef, paths);
            }

            Span match = null;
            foreach (var chain in paths)
            {
                var nodes = new List<Entity>();
                var stations = new List<float>();
                float distance = chain.NumberingOffsetMeters;
                foreach (var member in chain.Members)
                {
                    if (!em.TryGetComponent(member.Edge, out Edge edge)
                        || !em.TryGetComponent(member.Edge, out Curve curve)) return null;
                    Entity start = member.TraverseEndToStart ? edge.m_End : edge.m_Start;
                    if (nodes.Count == 0)
                    {
                        nodes.Add(start);
                        stations.Add(ComputeMileageChainMeters(distance, context));
                    }
                    if (nodes[nodes.Count - 1] != start) return null;
                    nodes.Add(member.TraverseEndToStart ? edge.m_Start : edge.m_End);
                    distance += curve.m_Length;
                    stations.Add(ComputeMileageChainMeters(distance, context));
                }

                int a = nodes.IndexOf(range.Start), b = nodes.IndexOf(range.End);
                if (a < 0 || b < 0) continue;
                if (match != null || a != nodes.LastIndexOf(range.Start) || b != nodes.LastIndexOf(range.End))
                    return null;
                if (a > b) (a, b) = (b, a);
                match = new Span { View = view };
                for (int i = a; i <= b; i++)
                {
                    if (!Live(nodes[i]) || !em.HasComponent<Node>(nodes[i]))
                    {
                        missing.Add(nodes[i]);
                        return null;
                    }
                    match.Stations[nodes[i]] = stations[i];
                    if (i == b) continue;
                    Entity edge = chain.Members[i].Edge;
                    if (!Road(edge) || !TryGetAdrAggregate(em, edge, out var group) || group != range.Group)
                        return null;
                    match.Through.Add(edge);
                }
                view.nodes = b - a + 1;
                view.low = Math.Min(stations[a], stations[b]);
                view.high = Math.Max(stations[a], stations[b]);
                view.meters = (view.low + view.high) * .5f;

                if (view.route == "") continue;
                bool IsFork(int i) => IsHighwayFork(nodes[i], range.Group);
                match.EndsAtFork = (a == 0 && IsFork(a)) || (b == nodes.Count - 1 && IsFork(b));
                int fork = JunctionSearch.AdjacentFork(a, b, nodes.Count, IsFork, i => HasBranch(nodes[i]));
                if (fork < 0) continue;
                Entity link = chain.Members[fork == 0 ? 0 : fork - 1].Edge;
                if (!Road(link) || !TryGetAdrAggregate(em, link, out var owner) || owner != range.Group)
                    continue;
                // This remains a protected through edge. Preserve the player's
                // exact range and count, but use the fork's station for mileage.
                match.AdjacentFork = nodes[fork];
                match.Through.Add(link);
                match.Stations.Add(nodes[fork], stations[fork]);
                match.EndsAtFork = view.adjacentFork = true;
            }
            return match;
        }

        public bool CanMark(Entity e) => Road(e) && !em.HasComponent<ADRNameAggregated>(e);

        private bool UsesHighwayRules(Entity edge) =>
            em.TryGetComponent(edge, out Game.Prefabs.PrefabRef prefab)
            && em.TryGetComponent(prefab.m_Prefab, out Game.Prefabs.RoadData road)
            && (road.m_Flags & Game.Prefabs.RoadFlags.UseHighwayRules) != 0;

        private bool HasBranch(Entity node)
        {
            if (!em.TryGetBuffer(node, true, out DynamicBuffer<ConnectedEdge> links)) return false;
            for (int i = 0; i < links.Length; i++)
                if (CanMark(links[i].m_Edge)) return true;
            return false;
        }

        private bool IsHighwayFork(Entity node, Entity group)
        {
            if (!Live(node) || !em.HasComponent<Node>(node)
                || !em.TryGetBuffer(node, true, out DynamicBuffer<ConnectedEdge> links)) return false;
            int grouped = 0, branches = 0;
            for (int i = 0; i < links.Length; i++)
            {
                Entity e = links[i].m_Edge;
                if (!Road(e)) continue;
                if (TryGetAdrAggregate(em, e, out var owner))
                {
                    if (owner != group) return false;
                    grouped++;
                }
                else if (UsesHighwayRules(e)) branches++;
            }
            return grouped == 1 && branches >= 2;
        }

        private bool SurfaceIntersection(Entity node)
        {
            if (!em.TryGetBuffer(node, true, out DynamicBuffer<ConnectedEdge> links)) return false;
            int streets = 0;
            for (int i = 0; i < links.Length; i++)
            {
                Entity e = links[i].m_Edge;
                if (Road(e) && !UsesHighwayRules(e) && ++streets >= 2) return true;
            }
            return false;
        }

        public JunctionPreview Analyze(IReadOnlyList<JunctionRange> ranges, HashSet<Entity> confirmed = null,
            JunctionOverrides<Entity> edits = null)
        {
            var result = new JunctionPreview();
            var spans = new List<Span>();
            var groups = new Dictionary<int, int>();
            foreach (var range in ranges)
            {
                var approach = new JunctionApproach();
                result.Approaches.Add(approach);
                var span = Resolve(range, approach, result.MissingNodes);
                if (span == null)
                {
                    result.Error = "broken";
                    continue;
                }
                spans.Add(span);
                foreach (var segment in span.Through)
                    if (!result.Through.Add(segment)) result.Error = "overlap";
                foreach (var node in span.Stations.Keys)
                {
                    if (node == span.AdjacentFork) result.Forks.Add(node);
                    else result.Nodes.Add(node);
                    JunctionSearch.AddBoundary(groups, node.Index, range.Group.Index);
                }
            }
            if (result.Error != "") return result;
            if (!ranges.Select(r => r.Group).Distinct().Skip(1).Any()) result.Error = "groups";
            else if (!result.Approaches.Any(a => a.route != "")) result.Error = "highway";
            if (result.Error != "") return result;

            result.Error = FindRamps(result, groups, confirmed, spans.Any(s => s.EndsAtFork));
            if (result.Error == "limit") return result;
            result.Ramps.UnionWith(result.Automatic);
            if (edits != null)
            {
                result.Ramps.ExceptWith(edits.Removed);
                foreach (var edge in edits.Added)
                    if (CanMark(edge)) result.Ramps.Add(edge);
            }
            if (result.Automatic.Count == 0 && result.Ramps.Count > 0)
            {
                // An explicit path can bridge a mixed-road connection that the
                // highway-only search could not follow. Require a real path.
                var manual = new JunctionPreview();
                manual.Nodes.UnionWith(result.Nodes);
                manual.Forks.UnionWith(result.Forks);
                if (FindRamps(manual, groups, result.Ramps) == "") result.Error = "";
            }
            // A manual exclusion affects the clicked segment only. Calculate
            // contacts, mileage and the label from the final visible set.
            if (result.Ramps.Count == 0 && result.Error == "") result.Error = "empty";
            if (result.Error != "") return result;

            var contacts = new HashSet<Entity>();
            foreach (var ramp in result.Ramps)
            {
                var edge = em.GetComponentData<Edge>(ramp);
                contacts.Add(edge.m_Start);
                contacts.Add(edge.m_End);
            }
            // Use the footprint of the confirmed ramps, independent of how far
            // the player extended the approach selections.
            float2 min = float.MaxValue, max = float.MinValue;
            foreach (var node in contacts)
            {
                if (!em.TryGetComponent(node, out Node data)) continue;
                float2 point = data.m_Position.xz;
                min = math.min(min, point);
                max = math.max(max, point);
            }
            float2 extent = math.max(max - min, 0f);
            result.Footprint = extent.x * extent.y;
            contacts.RemoveWhere(n => !groups.ContainsKey(n.Index));
            foreach (var span in spans)
            {
                var points = span.Stations.Where(s => contacts.Contains(s.Key)).Select(s => s.Value).ToArray();
                if (points.Length == 0)
                {
                    result.Error = "unused";
                    return result;
                }
                span.View.meters = points.Min();
            }

            float y = float.MinValue;
            foreach (var node in contacts)
            {
                float3 pos = em.GetComponentData<Node>(node).m_Position;
                result.Anchor += pos;
                y = math.max(y, pos.y);
            }
            result.Anchor /= contacts.Count;
            result.Anchor.y = y + 12f;
            return result;
        }

        private string FindRamps(JunctionPreview result, Dictionary<int, int> groups, HashSet<Entity> confirmed,
            bool terminalFork = false)
        {
            IEnumerable<(Entity edge, Entity other)> Connections(Entity node)
            {
                if (!em.TryGetBuffer(node, true, out DynamicBuffer<ConnectedEdge> edges)) yield break;
                for (int i = 0; i < edges.Length; i++)
                {
                    Entity e = edges[i].m_Edge;
                    if ((confirmed != null && !confirmed.Contains(e)) || !CanMark(e)) continue;
                    var edge = em.GetComponentData<Edge>(e);
                    if (edge.m_Start != node && edge.m_End != node) continue;
                    Entity other = edge.m_Start == node ? edge.m_End : edge.m_Start;
                    if (!Live(other) || !em.HasComponent<Node>(other)) continue;
                    // Exclude the incident edge itself. Two fronts reaching the
                    // same unselected grouped node must not join through it.
                    if (!groups.ContainsKey(other.Index)
                        && em.TryGetBuffer(other, true, out DynamicBuffer<ConnectedEdge> connected)
                        && TouchesGroupedRoad(connected)) continue;
                    yield return (e, other);
                }
            }
            var roots = result.Forks.Count == 0 ? result.Nodes : new HashSet<Entity>(result.Nodes.Concat(result.Forks));
            var ramps = JunctionSearch.Find(roots, groups, e => e.Index, Connections,
                UsesHighwayRules, out result.HighwayOnly, terminalFork ? SurfaceIntersection : null);
            if (ramps == null) return "limit";
            result.Automatic = ramps;
            // A removed branch is allowed if the remaining confirmed paths still
            // serve every selected range. Analyze verifies each contact above.
            if (confirmed != null && ramps.Count == 0) return "broken";
            return ramps.Count == 0 ? (result.HighwayOnly ? "noHighwayPath" : "empty") : "";
        }

        private bool TouchesGroupedRoad(DynamicBuffer<ConnectedEdge> edges)
        {
            for (int i = 0; i < edges.Length; i++)
            {
                Entity edge = edges[i].m_Edge;
                if (em.HasComponent<ADRNameAggregated>(edge) && Road(edge)) return true;
            }
            return false;
        }
    }
}
