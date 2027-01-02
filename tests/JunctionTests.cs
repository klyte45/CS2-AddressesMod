using System;
using System.Collections.Generic;
using System.Linq;
using BelzontAdr;

// Compiles alongside the production graph and numbering code, without Unity.
public static class JunctionTests
{
    private static int passed;
    private static void Check(bool ok, string description)
    {
        if (!ok) throw new Exception(description);
        passed++;
    }

    private static HashSet<int> Solve(Dictionary<int, int> groups, params (int a, int b)[] edges)
    {
        var graph = new JunctionGraph();
        for (int i = 0; i < edges.Length; i++) graph.Add(i, edges[i].a, edges[i].b, groups);
        return graph.FindRamps();
    }

    // Slow independent oracle. Never walk through a selected boundary and
    // never revisit a vertex, even on a loop connected at a single point.
    private static HashSet<int> Enumerate(Dictionary<int, int[]> groups, (int a, int b)[] edges)
    {
        var answer = new HashSet<int>();
        var seen = new HashSet<int>();
        var path = new List<int>();
        void Walk(int node, int[] startGroups)
        {
            if (path.Count > 0 && groups.TryGetValue(node, out var endGroups))
            {
                if (startGroups.Any(a => endGroups.Any(b => a != b))) answer.UnionWith(path);
                return;
            }
            seen.Add(node);
            for (int i = 0; i < edges.Length; i++)
            {
                var (a, b) = edges[i];
                if (a != node && b != node) continue;
                int next = node == a ? b : a;
                if (seen.Contains(next)) continue;
                path.Add(i);
                Walk(next, startGroups);
                path.RemoveAt(path.Count - 1);
            }
            seen.Remove(node);
        }
        foreach (var pair in groups) Walk(pair.Key, pair.Value);
        return answer;
    }

    private static void TestTopology()
    {
        var groups = new Dictionary<int, int> { [1] = 10, [2] = 20, [3] = 10, [4] = 30 };
        var valley = Solve(groups,
            (1, 5), (5, 2), (5, 6), (6, 7), (7, 2), // alternate flyover
            (3, 8), (8, 4), (1, 2), (1, 2),         // separate & parallel links
            (5, 9), (6, 11), (11, 12), (12, 6),     // spur and hanging loop
            (1, 3), (1, 13), (13, 3), (20, 21));    // same group and disconnected
        Check(valley.SetEquals(Enumerable.Range(0, 9)), "Valley connectors");
        Check(Solve(groups, (1, 5), (5, 3), (3, 2)).SetEquals(new[] { 2 }), "Stop at selected groups");
        Check(Solve(groups, (1, 5), (6, 2)).Count == 0, "No implicit grade crossing");
        Check(Solve(groups, (1, 5), (5, 2), (5, 4)).Count == 3, "Three approaches");
        var withoutLocal = new Dictionary<int, int>(groups);
        withoutLocal.Remove(4);
        var fork = new (int, int)[] { (1, 5), (5, 2), (5, 4), (4, 6) };
        Check(Solve(withoutLocal, fork).SetEquals(new[] { 0, 1 }), "No dangling arm after dropping local range");
        withoutLocal.Remove(2);
        Check(Solve(withoutLocal, fork).Count == 0, "No ramps with one remaining group");
        Check(Solve(groups, fork).SetEquals(new[] { 0, 1, 2 }), "Restoring ranges recovers both branches");
        var candidates = new List<(int, int)>();
        for (int a = 0; a < 6; a++)
            for (int b = 0; b < a; b++) candidates.Add((a, b));

        var boundary = new Dictionary<int, int> { [0] = 10, [1] = 20, [2] = 10 };
        var singleOwners = boundary.ToDictionary(p => p.Key, p => new[] { p.Value });
        var sharedOwners = new Dictionary<int, int[]> {
            [0] = new[] { 10, 20 }, [1] = new[] { 20 }, [2] = new[] { 10 }, [3] = new[] { 10, 20 }
        };
        var shared = new Dictionary<int, int>();
        foreach (var pair in sharedOwners)
            foreach (var owner in pair.Value) JunctionSearch.AddBoundary(shared, pair.Key, owner);
        for (int mask = 0; mask < 1 << candidates.Count; mask++)
        {
            var edges = candidates.Where((_, i) => (mask & (1 << i)) != 0).ToArray();
            Check(Solve(boundary, edges).SetEquals(Enumerate(singleOwners, edges)), "Graph " + mask);
            Check(Solve(shared, edges).SetEquals(Enumerate(sharedOwners, edges)), "Shared graph " + mask);
        }
    }

    private static void TestStreetGrid()
    {
        // Two selected highways. A single offshoot opens onto many city roads.
        // Some valid paths are discovered only after the ordinary search fills.
        var groups = Enumerable.Range(1, 19).ToDictionary(n => n, n => n <= 12 ? 3 : 5);
        var links = new Dictionary<int, List<(int edge, int other)>>();
        var highways = new HashSet<int>();
        int count = 0;
        void Add(int a, int b, bool highway)
        {
            if (!links.ContainsKey(a)) links[a] = new();
            if (!links.ContainsKey(b)) links[b] = new();
            links[a].Add((count, b));
            links[b].Add((count, a));
            if (highway) highways.Add(count);
            count++;
        }
        IEnumerable<(int, int)> Adjacent(int n) =>
            links.TryGetValue(n, out var list) ? list : Enumerable.Empty<(int, int)>();
        HashSet<int> Search(bool reverse, out bool restricted) =>
            JunctionSearch.Find(reverse ? groups.Keys.Reverse().ToArray() : groups.Keys.ToArray(),
                groups, x => x, Adjacent, highways.Contains, out restricted);

        Add(1, 20, true); Add(20, 13, false); // mixed connector
        Add(1, 21, false); Add(21, 22, true); Add(22, 13, true);
        for (int n = 100; count < 1024; n++) Add(1, n, false);
        Check(Search(false, out bool restricted).SetEquals(Enumerable.Range(0, 5)) && !restricted,
            "Exactly 1024 candidates preserve mixed roads");
        Add(1, 5000, false);
        Check(Search(false, out restricted).Count == 0 && restricted,
            "A street cannot bridge highway-only sections");
        Add(2, 23, true); Add(23, 14, true);
        Add(23, 24, true); Add(24, 25, true); Add(25, 14, true); // longer flyover
        Add(3, 15, true); // direct
        var expected = Enumerable.Range(1025, 6);
        Check(Search(false, out restricted).SetEquals(expected) && restricted,
            "Retry from every node finds whole connections beyond the first 1024 edges");
        Check(Search(true, out restricted).SetEquals(expected) && restricted,
            "Fallback is independent of selection order");
        highways.UnionWith(Enumerable.Range(0, count));
        Check(Search(false, out restricted) == null && restricted,
            "Highway overflow cannot return a partial graph");
    }

    private static void TestFork()
    {
        int Adjacent(int first, int last, bool start, bool end, int branch = -1) =>
            JunctionSearch.AdjacentFork(first, last, 6, i => i == 0 ? start : end, i => i == branch);
        Check(Adjacent(3, 4, false, true) == 5, "S-2: 36.5 m grouped approach ends in a fork");
        Check(Adjacent(1, 2, true, false) == 0, "Reversed terminal approach");
        Check(Adjacent(1, 4, true, true) == -1, "Do not infer two possible forks");
        Check(Adjacent(1, 3, false, true) == -1, "Do not jump intervening nodes");
        Check(Adjacent(1, 4, false, true, 2) == -1, "Prefer an explicit branch in the selected span");
        Check(Adjacent(3, 5, false, true) == -1, "Already selected terminal");

        // Two branches of a T meet just outside the right-hand range.
        // The third arm runs into the city, with a road under the flyover.
        var groups = new Dictionary<int, int> { [1] = 5, [2] = 5, [3] = 5, [4] = 5, [5] = 2, [6] = 2 };
        var geometry = new (int a, int b)[] {
            (3, 10), (10, 11), (11, 12), (4, 13), (13, 14), (14, 12), (12, 5),
            (4, 20), (20, 21), (21, 22), (22, 20), (10, 23), (24, 12)
        };
        var pairs = geometry.Select((ends, id) => (ends.a, ends.b, id)).ToList();
        IEnumerable<(int, int)> Links(int n) => pairs.Where(p => p.a == n || p.b == n)
            .Select(p => (p.id, n == p.a ? p.b : p.a));
        var expected = Enumerable.Range(0, 7);
        Check(Solve(groups, geometry).SetEquals(expected), "T branches share a stem, side loops stay clear");
        for (int i = 0; i < 1024; i++) pairs.Add((20, 100 + i, pairs.Count));
        var result = JunctionSearch.Find(groups.Keys, groups, n => n, Links, e => e < geometry.Length, out var retry);
        Check(retry && result.SetEquals(expected), "Both highway branches survive street grid overflow");
        pairs.Reverse();
        result = JunctionSearch.Find(groups.Keys.Reverse().ToArray(), groups, n => n, Links,
            e => e < geometry.Length, out retry);
        Check(retry && result.SetEquals(expected), "Reversing T root and adjacency order preserves membership");
        pairs.RemoveAll(p => p.id == 6);
        result = JunctionSearch.Find(groups.Keys, groups, n => n, Links, e => e < geometry.Length, out retry);
        Check(retry && result.Count == 0, "A disconnected fork or grade crossing alone cannot connect the ranges");
    }

    private static void TestSurfaceDetour()
    {
        // S-5/S-2. Both curved ramps have eight segments, including
        // the first two-lane section. The straight arms share a surface node.
        var selected = new Dictionary<int, int> {
            [1] = 5, [2] = 5, [3] = 5, [4] = 5, [5] = 2, [6] = 2, [7] = 2
        };
        var links = new Dictionary<int, List<(int edge, int other)>>();
        int next = 0;
        void Path(params int[] nodes)
        {
            for (int i = 1; i < nodes.Length; i++)
            {
                int a = nodes[i - 1], b = nodes[i];
                if (!links.ContainsKey(a)) links[a] = new();
                if (!links.ContainsKey(b)) links[b] = new();
                links[a].Add((next, b));
                links[b].Add((next++, a));
            }
        }
        Path(3, 10, 11, 12, 13, 14, 15, 16, 7);
        Path(3, 20, 21, 22, 23, 24, 25, 26, 7);
        Path(10, 30, 31, 32, 33, 34, 35, 36, 37, 20);
        for (int i = 100; i < 1124; i++) Path(33, i);
        HashSet<int> Search(bool terminal, bool reverse = false) =>
            JunctionSearch.Find(reverse ? selected.Keys.Reverse().ToArray() : selected.Keys.ToArray(),
                selected, n => n, n => links.TryGetValue(n, out var live) ? live : Array.Empty<(int, int)>(),
                e => e < 25, out _, terminal ? node => node == 33 : null);
        Check(Search(false).Count == 25, "Ordinary highway-only retry keeps alternative paths");
        var wanted = Enumerable.Range(0, 16);
        Check(Search(true).SetEquals(wanted), "Terminal fork excludes both arms of the surface detour");
        Check(Search(true, true).SetEquals(wanted), "T membership independent of approach order");
        selected.Remove(7);
        Check(Search(true).Count == 0, "Missing terminal reproduces the original zero result");
        selected[33] = 42;
        Check(Search(true).Count == 25, "Explicitly selected cross street remains an eligible destination");
    }

    private static void TestSharedNodes()
    {
        foreach (bool reverse in new[] { false, true })
        {
            var groups = new Dictionary<int, int>();
            var contacts = new[] { (1, 4), (2, 4), (2, 2), (3, 2), (4, 4), (4, 2), (5, 4) };
            foreach (var (node, group) in reverse ? contacts.Reverse() : contacts)
                JunctionSearch.AddBoundary(groups, node, group);
            Check(groups.Count == 5, "Two road groups share two distinct nodes");
            Check(Solve(groups, (1, 6), (6, 2), (2, 7), (7, 3), (2, 4), (1, 5))
                .SetEquals(Enumerable.Range(0, 5)), "Shared nodes can connect to either route or another shared node");
            Check(Solve(groups, (2, 6), (6, 7), (7, 2), (2, 2)).Count == 0,
                "A shared node must not create a ramp out of a loop back to itself");
            Check(Solve(groups, (2, 8), (2, 8)).Count == 0, "Parallel stubs at a shared node are excluded");
            JunctionSearch.AddBoundary(groups, 5, 4);
            Check(Solve(groups, (1, 5)).Count == 0, "Repeated owner does not create a second group");
        }
    }

    private static void TestRampOverrides()
    {
        var edits = new JunctionOverrides<int>();
        var automatic = new HashSet<int> { 1, 2, 3, 4 };
        int[] Visible(JunctionOverrides<int> state) => Enumerable.Range(1, 6)
            .Where(n => state.Contains(n, automatic.Contains(n))).ToArray();
        Check(edits.Set(2, true, false) && !edits.Set(2, true, false), "Ctrl-right is idempotent");
        Check(Visible(edits).SequenceEqual(new[] {1, 3, 4}), "Remove the interior segment alone");
        Check(edits.Set(5, false, true) && !edits.Set(5, false, true), "Ctrl-left is idempotent");
        Check(Visible(edits).SequenceEqual(new[] {1, 3, 4, 5}), "An addition affects one segment");
        var draft = new JunctionOverrides<int>();
        draft.CopyFrom(edits);
        Check(!draft.Undo() && Visible(draft).SequenceEqual(Visible(edits)), "Editing a saved draft starts fresh history");
        Check(draft.Set(2, true, true) && draft.Set(5, false, false)
            && draft.Removed.Count == 0 && draft.Added.Count == 0, "Opposite clicks restore automatic membership");
        Check(Visible(edits).SequenceEqual(new[] {1, 3, 4, 5}), "Discard leaves the saved membership intact");
        Check(draft.Undo() && Visible(draft).Length == 5 && draft.Undo() && !draft.Undo()
            && Visible(draft).SequenceEqual(Visible(edits)), "Undo restores one click at a time");
        automatic.Add(6);
        Check(Visible(edits).SequenceEqual(new[] {1, 3, 4, 5, 6}), "Recomputing ranges preserves overrides");
    }

    private static void TestNumbers()
    {
        var entries = new (int, string, float)[] {
            (45, "A", 14100), (45, "A", 12250), (45, "B", 1800),
            (12, "A", 12260), (13, "A", 12350), (14, "A", 12350), (88, "B", -700)
        };
        var preference = new HashSet<string>();
        var numbers = JunctionNumbering.Assign(entries, preference, 1000);
        Check(numbers.Count == 6 && numbers[(45, "A")] == "1", "First actual connection, no double counting");
        Check(numbers[(45, "B")] == "2" && numbers[(88, "B")] == "1", "Separate route order, signed baseline");
        Check(numbers[(13, "A")] == "3" && numbers[(14, "A")] == "4", "Stable tie");
        preference.Add("A");
        numbers = JunctionNumbering.Assign(entries.Reverse(), preference, 1000);
        Check(numbers[(45, "A")] == "12.2" && numbers[(12, "A")] == "12.3", "Half to even down");
        Check(numbers[(13, "A")] == "12.4A" && numbers[(14, "A")] == "12.4B", "Half to even up and ties");
        Check(numbers[(45, "B")] == "2", "Per-route preference");
        Check(JunctionNumbering.Tenths(1609.344f, 1609.344) == 1.0m, "Miles");
        Check(JunctionNumbering.Tenths(2011.68f, 1609.344) == 1.2m, "Imperial half to even");
        Check(JunctionNumbering.Tenths(-1250f, 1000) == -1.2m, "Negative half to even");
        numbers = JunctionNumbering.Assign(Enumerable.Range(1, 28).Select(i => (i, "A", 1000f)), preference, 1000);
        Check(numbers[(27, "A")] == "1.0AA", "Many collisions");
        preference.Remove("A");
        numbers = JunctionNumbering.Assign(entries.Reverse(), preference, 1609.344);
        Check(numbers[(45, "A")] == "1" && numbers[(12, "A")] == "2" && numbers[(45, "B")] == "2",
            "Clearing a distance override restores ordinal numbering even in miles");
        numbers = JunctionNumbering.Assign(entries.Where(e => e.Item1 != 45 || e.Item2 != "A"), preference, 1000);
        Check(!numbers.ContainsKey((45, "A")) && numbers[(12, "A")] == "1" && numbers[(45, "B")] == "2",
            "Removing one route reorders the affected highway only");
        numbers = JunctionNumbering.Assign(entries.Where(e => e.Item2 != "A"), preference, 1000);
        Check(numbers.Count == 2 && numbers[(45, "B")] == "2", "Unregistering a highway drops its numbers");
        preference.Add("A");
        numbers = JunctionNumbering.Assign(entries.Where(e => e.Item1 != 13), preference, 1000);
        Check(numbers[(14, "A")] == "12.4", "Removed peer clears a distance suffix");
        numbers = JunctionNumbering.Assign(entries.Where(e => e.Item3 != 12250), preference, 1000);
        Check(numbers[(45, "A")] == "14.1" && numbers[(45, "B")] == "2",
            "Losing first attachment uses the next live contact on that route");
        Check(JunctionNumbering.Assign(Array.Empty<(int, string, float)>(), preference, 1000).Count == 0,
            "No stale numbers after last removal");
    }

    private static void TestLabelZoom()
    {
        Check(JunctionLabelStyle.Size < 1f && JunctionLabelStyle.ScaleLimit < 2100f, "Smaller than districts");
        Check(JunctionLabelStyle.Opacity(0f) == 0f && JunctionLabelStyle.Opacity(70f) == 0f, "Street view");
        Check(JunctionLabelStyle.Opacity(105f) == .5f, "Near fade midpoint");
        Check(JunctionLabelStyle.Opacity(140f) == 1f && JunctionLabelStyle.Opacity(4200f) == 1f, "Readable range");
        Check(JunctionLabelStyle.Opacity(4375f) == .5f, "Far fade midpoint");
        Check(JunctionLabelStyle.Opacity(4550f) == 0f && JunctionLabelStyle.Opacity(6000f) == 0f, "Overview");
    }

    public static int Run()
    {
        passed = 0;
        TestTopology();
        TestStreetGrid();
        TestFork();
        TestSurfaceDetour();
        TestSharedNodes();
        TestRampOverrides();
        TestNumbers();
        TestLabelZoom();
        return passed;
    }
}
