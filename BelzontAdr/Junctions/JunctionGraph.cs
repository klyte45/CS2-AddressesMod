using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BelzontAdr
{
    // Membership overrides are per segment. Keep them separate from the
    // automatic paths so subtracting one edge cannot prune its neighbours.
    internal sealed class JunctionOverrides<T>
    {
        public readonly HashSet<T> Added = new();
        public readonly HashSet<T> Removed = new();
        private readonly Stack<(T edge, bool added, bool removed)> history = new();

        public void CopyFrom(JunctionOverrides<T> saved)
        {
            Added.UnionWith(saved.Added);
            Removed.UnionWith(saved.Removed);
        }

        public bool Contains(T edge, bool automatic) =>
            Added.Contains(edge) || (automatic && !Removed.Contains(edge));

        public bool Set(T edge, bool automatic, bool include)
        {
            if (Contains(edge, automatic) == include) return false;
            history.Push((edge, Added.Contains(edge), Removed.Contains(edge)));
            Added.Remove(edge);
            Removed.Remove(edge);
            if (include != automatic) (include ? Added : Removed).Add(edge);
            return true;
        }

        public bool Undo()
        {
            if (history.Count == 0) return false;
            var (edge, added, removed) = history.Pop();
            Added.Remove(edge);
            Removed.Remove(edge);
            if (added) Added.Add(edge);
            if (removed) Removed.Add(edge);
            return true;
        }

        public void ClearHistory() => history.Clear();
    }

    internal static class JunctionSearch
    {
        private const int MaxEdges = 1024;

        // Between different physical endpoints a path can serve distinct
        // groups if either endpoint has multiple owners. Use one negative key
        // per shared node (ECS group indices are nonnegative). Returning to the
        // very same node still cannot turn a hanging loop into a ramp.
        public static void AddBoundary(Dictionary<int, int> groups, int node, int group)
        {
            if (!groups.TryGetValue(node, out int current)) groups.Add(node, group);
            else if (current != group) groups[node] = ~node;
        }

        // A pick on the last complete two-way section may stop one grouped
        // segment before its split. Never jump a second node or guess a side.
        public static int AdjacentFork(int first, int last, int count,
            Func<int, bool> isFork, Func<int, bool> hasBranch)
        {
            bool before = first == 1 && isFork(0);
            bool after = last == count - 2 && isFork(count - 1);
            if (before == after) return -1;
            for (int i = first; i <= last; i++)
                if (hasBranch(i)) return -1;
            return before ? 0 : count - 1;
        }

        // A side street can lead into the entire city. Discard the first walk on
        // overflow and start from every selected node again. Filtering the first
        // 1,024 edges in place would lose ramps and depend on selection order.
        public static HashSet<T> Find<T>(ICollection<T> roots, IReadOnlyDictionary<int, int> groups,
            Func<T, int> index, Func<T, IEnumerable<(T edge, T other)>> connections,
            Func<T, bool> usesHighwayRules, out bool highwayOnly, Func<T, bool> surfaceIntersection = null)
        {
            var all = Walk(false);
            highwayOnly = all == null;
            return all ?? Walk(true);

            HashSet<T> Walk(bool restrict)
            {
                var graph = new JunctionGraph();
                var pending = new Queue<T>(roots);
                var seen = new HashSet<T>(roots);
                var candidates = new Dictionary<int, T>();
                while (pending.Count > 0)
                {
                    var node = pending.Dequeue();
                    foreach (var (edge, other) in connections(node))
                    {
                        int id = index(edge);
                        if (candidates.ContainsKey(id) || (restrict && !usesHighwayRules(edge))) continue;
                        // A pair of slip roads meeting the same surface junction
                        // must not create a route back through the street grid.
                        if (restrict && surfaceIntersection != null && !groups.ContainsKey(index(other))
                            && surfaceIntersection(other)) continue;
                        if (candidates.Count >= MaxEdges) return null;
                        candidates.Add(id, edge);
                        graph.Add(id, index(node), index(other), groups);
                        if (seen.Add(other)) pending.Enqueue(other);
                    }
                }
                return new HashSet<T>(graph.FindRamps().Select(id => candidates[id]));
            }
        }
    }

    /// <summary>One road snapshot. IDs are local to the snapshot, never saved.</summary>
    internal sealed class JunctionGraph
    {
        // Contract all boundary nodes into one virtual vertex. A path between two
        // boundaries becomes a cycle through that vertex. Only its biconnected
        // blocks can contribute ramps. A cul-de-sac or a loop hanging off one
        // articulation point is therefore excluded without testing every path.
        private const int Boundary = -1;
        private readonly Dictionary<int, List<(int edge, int next)>> incident = new();
        private readonly Dictionary<int, int> contact = new();
        private readonly Dictionary<int, int> order = new();
        private readonly Stack<int> stack = new();
        private readonly HashSet<int> ramps = new();

        public void Add(int edge, int a, int b, IReadOnlyDictionary<int, int> groupAtNode)
        {
            bool from = groupAtNode.TryGetValue(a, out int g1);
            bool to = groupAtNode.TryGetValue(b, out int g2);
            if (from && to)
            {
                if (g1 != g2) ramps.Add(edge);
                return;
            }
            if (from || to) contact[edge] = from ? g1 : g2;
            if (from) a = Boundary;
            if (to) b = Boundary;
            Link(a, edge, b);
            Link(b, edge, a);
        }

        private void Link(int node, int edge, int next)
        {
            if (!incident.TryGetValue(node, out var list)) incident[node] = list = new();
            list.Add((edge, next));
        }

        public HashSet<int> FindRamps()
        {
            if (incident.ContainsKey(Boundary)) Visit(Boundary, -1);
            return ramps;
        }

        private int Visit(int node, int parentEdge)
        {
            int first = order[node] = order.Count;
            int low = first;
            foreach (var (edge, next) in incident[node])
            {
                // Compare edge, not parent node, to retain parallel carriageways.
                if (edge == parentEdge) continue;
                if (order.TryGetValue(next, out int seen))
                {
                    if (seen < first)
                    {
                        stack.Push(edge);
                        low = Math.Min(low, seen);
                    }
                    continue;
                }

                stack.Push(edge);
                int child = Visit(next, edge);
                low = Math.Min(low, child);
                if (child < first) continue;

                var block = new List<int>();
                int id;
                do
                {
                    id = stack.Pop();
                    block.Add(id);
                } while (id != edge);

                if (node == Boundary && block.Where(contact.ContainsKey)
                        .Select(e => contact[e]).Distinct().Skip(1).Any())
                    ramps.UnionWith(block);
            }
            return low;
        }
    }

    internal static class JunctionNumbering
    {
        // A route gets one number per junction even when it has separate
        // directional groups. The saved ID is stable across reloads and renames.
        public static Dictionary<(int junction, string route), string> Assign(
            IEnumerable<(int junction, string route, float meters)> entries,
            ISet<string> distanceRoutes, double metersPerUnit)
        {
            var numbers = new Dictionary<(int, string), string>();
            foreach (var route in entries.GroupBy(x => x.route))
            {
                var sorted = route.GroupBy(x => x.junction)
                    .Select(g => (id: g.Key, meters: g.Min(x => x.meters)))
                    .OrderBy(x => x.meters).ThenBy(x => x.id);
                if (!distanceRoutes.Contains(route.Key))
                {
                    int next = 1;
                    foreach (var junction in sorted)
                        numbers[(junction.id, route.Key)] = (next++).ToString();
                    continue;
                }
                foreach (var bucket in sorted.GroupBy(x => Tenths(x.meters, metersPerUnit)))
                {
                    int index = 0;
                    foreach (var junction in bucket)
                        numbers[(junction.id, route.Key)] = bucket.Key.ToString("0.0", CultureInfo.InvariantCulture)
                            + (bucket.Count() == 1 ? "" : Suffix(++index));
                }
            }
            return numbers;
        }

        public static decimal Tenths(float meters, double metersPerUnit)
        {
            // The game stores metres as floats. Compare in that representation
            // so the nearest float to 1.25 mi (2011.68 m) remains an exact tie.
            double tenths = meters * 10d / metersPerUnit;
            double halfway = Math.Floor(tenths) + .5d;
            if ((float)(halfway * metersPerUnit / 10d) == meters) tenths = halfway;
            return (decimal)Math.Round(tenths, MidpointRounding.ToEven) / 10m;
        }

        private static string Suffix(int index)
        {
            string result = "";
            while (index > 0)
            {
                index--;
                result = (char)('A' + index % 26) + result;
                index /= 26;
            }
            return result;
        }
    }
}
