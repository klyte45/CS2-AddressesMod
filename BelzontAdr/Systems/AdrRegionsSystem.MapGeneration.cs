using Belzont.Utils;
using Colossal.Entities;
using Game.Net;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using static BelzontAdr.ADRMapUtils;
using Color = UnityEngine.Color;
using Transform = Game.Objects.Transform;

namespace BelzontAdr
{
    public partial class AdrRegionsSystem
    {
        public const string MAP_KIND_TERRAIN = "terrain";
        public const string MAP_KIND_WATER = "water";
        public const string MAP_KIND_WATER_POLLUTION = "waterPollution";

        public const string PATH_LAYER_HIGHWAY = "highway";
        public const string PATH_LAYER_TRAIN = "train";
        public const string PATH_LAYER_URBAN = "urban";

        private enum MapGenPhase
        {
            Idle,
            Read,
            Remap,
            Encode,
        }

        private struct MapPathDto
        {
            public Entity entity;
            public string highwayId;
            public string layer;
            public string d;
        }

        private struct PendingMapJob
        {
            public string kind;
            public RenderTexture source;
            public Func<Color, float> mappingFn;
            public MapType mapType;
        }

        private struct EdgePathSnap
        {
            public Entity edge;
            /// <summary><see cref="Edge.m_Start"/> — may not match Bezier a→d order.</summary>
            public Entity start;
            /// <summary><see cref="Edge.m_End"/> — may not match Bezier a→d order.</summary>
            public Entity end;
            public float3 startPos;
            public float3 endPos;
            public Entity groupEntity;
            public string highwayId;
            public string layer;
            public float3 a;
            public float3 b;
            public float3 c;
            public float3 d;
        }

        /// <summary>One cubic oriented tip→other along shared Edge nodes.</summary>
        private struct OrientedCubic
        {
            public float3 a;
            public float3 b;
            public float3 c;
            public float3 d;
            public Entity fromNode;
            public Entity toNode;
        }

        private readonly Queue<PendingMapJob> m_mapJobQueue = new();
        private MapGenPhase m_mapPhase = MapGenPhase.Idle;
        private PendingMapJob m_activeMapJob;
        private Color[] m_mapSourcePixels;
        private Color[] m_mapDestPixels;
        private int m_mapWidth;
        private int m_mapHeight;
        private int m_mapRemapIndex;

        private string m_cachedTerrainMap;
        private string m_cachedWaterMap;
        private string m_cachedWaterPollutionMap;

        private MapPathDto[] m_cachedNetworkPaths;
        private bool m_networkPathsLoading;
        private bool m_networkPathsBuildQueued;
        private List<EdgePathSnap> m_networkPathSnaps;
        private MapPathDto[] m_networkPathsPendingResult;
        private readonly object m_networkPathsResultLock = new();

        private string RequestCityMap(string mapKind, bool force)
        {
            if (string.IsNullOrEmpty(mapKind)) return null;
            if (!force)
            {
                var cached = GetCachedCityMap(mapKind);
                if (cached != null) return cached;
            }
            else
            {
                ClearCachedCityMap(mapKind);
            }

            if (IsMapKindQueuedOrActive(mapKind))
            {
                return GetCachedCityMap(mapKind);
            }

            if (!TryResolveMapSource(mapKind, out var rt, out var mappingFn, out var mapType) || !rt)
            {
                return null;
            }

            m_mapJobQueue.Enqueue(new PendingMapJob
            {
                kind = mapKind,
                source = rt,
                mappingFn = mappingFn,
                mapType = mapType,
            });
            return null;
        }

        private bool IsCityMapLoading() => m_mapPhase != MapGenPhase.Idle || m_mapJobQueue.Count > 0;

        private string GetCachedCityMap(string mapKind) => mapKind switch
        {
            MAP_KIND_TERRAIN => m_cachedTerrainMap,
            MAP_KIND_WATER => m_cachedWaterMap,
            MAP_KIND_WATER_POLLUTION => m_cachedWaterPollutionMap,
            _ => null,
        };

        private void ClearCachedCityMap(string mapKind)
        {
            switch (mapKind)
            {
                case MAP_KIND_TERRAIN: m_cachedTerrainMap = null; break;
                case MAP_KIND_WATER: m_cachedWaterMap = null; break;
                case MAP_KIND_WATER_POLLUTION: m_cachedWaterPollutionMap = null; break;
            }
        }

        private void SetCachedCityMap(string mapKind, string dataUrl)
        {
            switch (mapKind)
            {
                case MAP_KIND_TERRAIN: m_cachedTerrainMap = dataUrl; break;
                case MAP_KIND_WATER: m_cachedWaterMap = dataUrl; break;
                case MAP_KIND_WATER_POLLUTION: m_cachedWaterPollutionMap = dataUrl; break;
            }
        }

        private bool IsMapKindQueuedOrActive(string mapKind)
        {
            if (m_mapPhase != MapGenPhase.Idle && m_activeMapJob.kind == mapKind) return true;
            foreach (var job in m_mapJobQueue)
            {
                if (job.kind == mapKind) return true;
            }
            return false;
        }

        private bool TryResolveMapSource(string mapKind, out RenderTexture rt, out Func<Color, float> mappingFn, out MapType mapType)
        {
            rt = null;
            mappingFn = null;
            mapType = MapType.Topographic;
            switch (mapKind)
            {
                case MAP_KIND_TERRAIN:
                    rt = m_terrainSystem.heightmap as RenderTexture;
                    mappingFn = static c => c.r;
                    mapType = MapType.Topographic;
                    return true;
                case MAP_KIND_WATER:
                    rt = m_waterSystem.WaterTexture;
                    mappingFn = static c => c.r;
                    mapType = MapType.Transparency;
                    return true;
                case MAP_KIND_WATER_POLLUTION:
                    rt = m_waterSystem.WaterTexture;
                    mappingFn = static c => c.a;
                    mapType = MapType.Transparency;
                    return true;
                default:
                    return false;
            }
        }

        private void TickMapGeneration()
        {
            if (m_mapPhase == MapGenPhase.Idle)
            {
                if (m_mapJobQueue.Count == 0) return;
                m_activeMapJob = m_mapJobQueue.Dequeue();
                m_mapPhase = MapGenPhase.Read;
            }

            switch (m_mapPhase)
            {
                case MapGenPhase.Read:
                    if (!TryReadPixels(m_activeMapJob.source, out m_mapSourcePixels, out m_mapWidth, out m_mapHeight))
                    {
                        FinishMapJob(null);
                        return;
                    }
                    m_mapDestPixels = new Color[m_mapSourcePixels.Length];
                    m_mapRemapIndex = 0;
                    m_mapPhase = MapGenPhase.Remap;
                    break;

                case MapGenPhase.Remap:
                    m_mapRemapIndex = RemapPixelsChunk(
                        m_mapSourcePixels,
                        m_mapDestPixels,
                        m_mapRemapIndex,
                        RemapPixelsPerFrame,
                        m_activeMapJob.mappingFn,
                        m_activeMapJob.mapType);
                    if (m_mapRemapIndex >= m_mapDestPixels.Length)
                    {
                        m_mapSourcePixels = null;
                        m_mapPhase = MapGenPhase.Encode;
                    }
                    break;

                case MapGenPhase.Encode:
                {
                    Texture2D t2d = null;
                    try
                    {
                        t2d = CreateTextureFromPixels(m_mapDestPixels, m_mapWidth, m_mapHeight);
                        var dataUrl = EncodeToBase64(t2d);
                        FinishMapJob(dataUrl);
                    }
                    finally
                    {
                        if (t2d) UnityEngine.Object.Destroy(t2d);
                        m_mapDestPixels = null;
                    }
                    break;
                }
            }
        }

        private void FinishMapJob(string dataUrl)
        {
            var kind = m_activeMapJob.kind;
            if (dataUrl != null)
            {
                SetCachedCityMap(kind, dataUrl);
                sendEventToUI?.Invoke($"{SYSTEM_PREFIX}onCityMapReady", new object[] { kind, dataUrl });
            }
            m_mapPhase = MapGenPhase.Idle;
            m_activeMapJob = default;
            m_mapSourcePixels = null;
            m_mapDestPixels = null;
            m_mapRemapIndex = 0;
        }

        private MapPathDto[] RequestNetworkPaths(bool force)
        {
            if (!force && m_cachedNetworkPaths != null)
            {
                return m_cachedNetworkPaths;
            }

            if (force)
            {
                m_cachedNetworkPaths = null;
            }

            // Queue (or re-queue after in-flight work) so Reload always gets a fresh snapshot.
            m_networkPathsBuildQueued = true;
            return null;
        }

        private bool IsNetworkPathsLoading() => m_networkPathsLoading || m_networkPathsBuildQueued;

        private void TickNetworkPathGeneration()
        {
            lock (m_networkPathsResultLock)
            {
                if (m_networkPathsPendingResult != null)
                {
                    var result = m_networkPathsPendingResult;
                    m_networkPathsPendingResult = null;
                    m_networkPathsLoading = false;

                    // Discard stale result if another request was queued while building.
                    if (m_networkPathsBuildQueued)
                    {
                        // fall through to start a new build below
                    }
                    else
                    {
                        m_cachedNetworkPaths = result;
                        sendEventToUI?.Invoke($"{SYSTEM_PREFIX}onNetworkPathsReady", new object[] { m_cachedNetworkPaths });
                    }
                }
            }

            if (!m_networkPathsBuildQueued || m_networkPathsLoading) return;

            m_networkPathsBuildQueued = false;
            m_networkPathsLoading = true;
            m_networkPathSnaps = CollectNetworkPathSnaps();
            var snaps = m_networkPathSnaps;
            Task.Run(() =>
            {
                try
                {
                    var result = BuildNetworkPathDtos(snaps);
                    lock (m_networkPathsResultLock)
                    {
                        m_networkPathsPendingResult = result;
                    }
                }
                catch (Exception ex)
                {
                    LogUtils.DoWarnLog($"[AdrRegions] network path build failed: {ex}");
                    lock (m_networkPathsResultLock)
                    {
                        m_networkPathsPendingResult = Array.Empty<MapPathDto>();
                    }
                }
            });
        }

        private List<EdgePathSnap> CollectNetworkPathSnaps()
        {
            var snaps = new List<EdgePathSnap>(4096);
            CollectFromQuery(m_highwaysQuery, PATH_LAYER_HIGHWAY, snaps);
            CollectFromQuery(m_railroadsQuery, PATH_LAYER_TRAIN, snaps);
            CollectFromQuery(m_urbanRoadsQuery, PATH_LAYER_URBAN, snaps);
            return snaps;
        }

        private void CollectFromQuery(EntityQuery query, string layer, List<EdgePathSnap> snaps)
        {
            using var list = query.ToEntityArray(Allocator.Temp);
            using var listEdge = query.ToComponentDataArray<Edge>(Allocator.Temp);
            using var listCurve = query.ToComponentDataArray<Curve>(Allocator.Temp);
            using var listAggregated = query.ToComponentDataArray<Aggregated>(Allocator.Temp);
            var defaultHighwayId = default(Colossal.Hash128).ToString();

            for (var i = 0; i < list.Length; i++)
            {
                var edge = list[i];
                var netEdge = listEdge[i];
                var hasAdrRoute = TryGetAdrHighwayRoute(edge, out var adrAggregate, out var highwayId);
                var groupEntity = hasAdrRoute ? adrAggregate : listAggregated[i].m_Aggregate;
                var bez = listCurve[i].m_Bezier;
                var startPos = EntityManager.TryGetComponent<Transform>(netEdge.m_Start, out var st)
                    ? st.m_Position
                    : bez.a;
                var endPos = EntityManager.TryGetComponent<Transform>(netEdge.m_End, out var en)
                    ? en.m_Position
                    : bez.d;
                snaps.Add(new EdgePathSnap
                {
                    edge = edge,
                    start = netEdge.m_Start,
                    end = netEdge.m_End,
                    startPos = startPos,
                    endPos = endPos,
                    groupEntity = groupEntity,
                    highwayId = hasAdrRoute ? highwayId : defaultHighwayId,
                    layer = layer,
                    a = bez.a,
                    b = bez.b,
                    c = bez.c,
                    d = bez.d,
                });
            }
        }

        private static MapPathDto[] BuildNetworkPathDtos(List<EdgePathSnap> snaps)
        {
            if (snaps == null || snaps.Count == 0) return Array.Empty<MapPathDto>();

            var defaultHighwayId = default(Colossal.Hash128).ToString();
            var result = new List<MapPathDto>();

            // Always group by aggregate first — never graph-walk across unrelated roads.
            var grouped = new Dictionary<(string layer, Entity group, string highwayId), List<EdgePathSnap>>();
            foreach (var snap in snaps)
            {
                var key = (snap.layer, snap.groupEntity, snap.highwayId ?? defaultHighwayId);
                if (!grouped.TryGetValue(key, out var list))
                {
                    list = new List<EdgePathSnap>();
                    grouped[key] = list;
                }
                list.Add(snap);
            }

            var coalescedUrbanParts = new List<string>();
            foreach (var kvp in grouped)
            {
                var d = BuildChainedPathD(kvp.Value);
                if (string.IsNullOrEmpty(d)) continue;

                var isUnassociatedUrban = kvp.Key.layer == PATH_LAYER_URBAN
                    && (string.IsNullOrEmpty(kvp.Key.highwayId) || kvp.Key.highwayId == defaultHighwayId);
                if (isUnassociatedUrban)
                {
                    // DOM coalesce only: keep separate M-subpaths per aggregate, do not merge topology.
                    coalescedUrbanParts.Add(d);
                    continue;
                }

                result.Add(new MapPathDto
                {
                    entity = kvp.Key.group,
                    highwayId = kvp.Key.highwayId,
                    layer = kvp.Key.layer,
                    d = d,
                });
            }

            if (coalescedUrbanParts.Count > 0)
            {
                result.Add(new MapPathDto
                {
                    entity = Entity.Null,
                    highwayId = defaultHighwayId,
                    layer = PATH_LAYER_URBAN,
                    d = string.Join(" ", coalescedUrbanParts),
                });
            }

            return result.ToArray();
        }

        /// <summary>
        /// Trail-covers every edge in the aggregate via <see cref="Edge"/> node adjacency.
        /// Each maximal trail is node-oriented (Start/End may be swapped vs Bezier a/d).
        /// A new <c>M</c> is emitted only when the pen is not already on the next cubic's from-node.
        /// </summary>
        private static string BuildChainedPathD(List<EdgePathSnap> edges)
        {
            if (edges == null || edges.Count == 0) return string.Empty;

            var used = new bool[edges.Count];
            var byNode = new Dictionary<Entity, List<int>>();

            void AddAdj(Entity node, int edgeIndex)
            {
                if (node == Entity.Null) return;
                if (!byNode.TryGetValue(node, out var list))
                {
                    list = new List<int>();
                    byNode[node] = list;
                }
                list.Add(edgeIndex);
            }

            for (var i = 0; i < edges.Count; i++)
            {
                AddAdj(edges[i].start, i);
                AddAdj(edges[i].end, i);
            }

            // Seed order: edges that touch an odd-degree node first (open trails), then the rest.
            var seedOrder = new List<int>(edges.Count);
            for (var pass = 0; pass < 2; pass++)
            {
                for (var i = 0; i < edges.Count; i++)
                {
                    var oddTouch = NodeDegree(byNode, edges[i].start) % 2 == 1
                        || NodeDegree(byNode, edges[i].end) % 2 == 1;
                    if (pass == 0 ? oddTouch : !oddTouch)
                        seedOrder.Add(i);
                }
            }

            var sb = new StringBuilder(edges.Count * 96);
            var inv = CultureInfo.InvariantCulture;
            var penNode = Entity.Null;

            foreach (var seed in seedOrder)
            {
                if (used[seed]) continue;

                var trail = BuildMaximalTrail(edges, used, byNode, seed);
                if (trail.Count == 0) continue;
                AppendOrientedSegments(sb, trail, ref penNode, inv);
            }

            return sb.ToString().Trim();
        }

        private static int NodeDegree(Dictionary<Entity, List<int>> byNode, Entity node)
            => node != Entity.Null && byNode.TryGetValue(node, out var list) ? list.Count : 0;

        /// <summary>
        /// Builds one maximal trail starting at <paramref name="seedIndex"/>, growing both directions
        /// until no unused Edge remains at either tip (processes every reachable unused edge).
        /// </summary>
        private static List<OrientedCubic> BuildMaximalTrail(
            List<EdgePathSnap> edges,
            bool[] used,
            Dictionary<Entity, List<int>> byNode,
            int seedIndex)
        {
            var seedTip = PickTrailStartNode(edges[seedIndex], byNode);
            used[seedIndex] = true;
            var chain = new List<OrientedCubic> { OrientFromTip(edges[seedIndex], seedTip) };

            // Forward: consume any unused Edge at the tip (junctions included).
            ExtendTrail(edges, used, byNode, chain[^1].toNode, chain);

            // Backward: grow from the trail head, then reverse-prepend so the path stays continuous.
            var back = new List<OrientedCubic>();
            ExtendTrail(edges, used, byNode, chain[0].fromNode, back);
            if (back.Count > 0)
            {
                for (var i = back.Count - 1; i >= 0; i--)
                {
                    var s = back[i];
                    chain.Insert(0, new OrientedCubic
                    {
                        a = s.d,
                        b = s.c,
                        c = s.b,
                        d = s.a,
                        fromNode = s.toNode,
                        toNode = s.fromNode,
                    });
                }
            }

            return chain;
        }

        private static Entity PickTrailStartNode(EdgePathSnap edge, Dictionary<Entity, List<int>> byNode)
        {
            var startDeg = NodeDegree(byNode, edge.start);
            var endDeg = NodeDegree(byNode, edge.end);
            // Prefer odd degree (open-trail endpoint), else lower degree, else Edge.m_Start.
            var startOdd = startDeg % 2 == 1;
            var endOdd = endDeg % 2 == 1;
            if (startOdd != endOdd) return startOdd ? edge.start : edge.end;
            return startDeg <= endDeg ? edge.start : edge.end;
        }

        /// <summary>
        /// Orient Bezier so <c>a</c> is at <paramref name="tipNode"/>. Edge Start/End may be swapped vs a/d.
        /// </summary>
        private static OrientedCubic OrientFromTip(EdgePathSnap edge, Entity tipNode)
        {
            var tipPos = tipNode == edge.start ? edge.startPos : edge.endPos;
            var otherNode = tipNode == edge.start ? edge.end : edge.start;
            var aAtTip = math.distancesq(edge.a, tipPos) <= math.distancesq(edge.d, tipPos);
            if (aAtTip)
            {
                return new OrientedCubic
                {
                    a = edge.a,
                    b = edge.b,
                    c = edge.c,
                    d = edge.d,
                    fromNode = tipNode,
                    toNode = otherNode,
                };
            }

            return new OrientedCubic
            {
                a = edge.d,
                b = edge.c,
                c = edge.b,
                d = edge.a,
                fromNode = tipNode,
                toNode = otherNode,
            };
        }

        /// <summary>
        /// Keeps consuming unused Edges at <paramref name="tipNode"/> until none remain (full trail).
        /// </summary>
        private static void ExtendTrail(
            List<EdgePathSnap> edges,
            bool[] used,
            Dictionary<Entity, List<int>> byNode,
            Entity tipNode,
            List<OrientedCubic> chain)
        {
            while (tipNode != Entity.Null && byNode.TryGetValue(tipNode, out var adj))
            {
                var found = -1;
                for (var i = 0; i < adj.Count; i++)
                {
                    if (used[adj[i]]) continue;
                    found = adj[i];
                    break;
                }

                if (found < 0) break;

                used[found] = true;
                var oriented = OrientFromTip(edges[found], tipNode);
                chain.Add(oriented);
                tipNode = oriented.toNode;
            }
        }

        private static void AppendOrientedSegments(
            StringBuilder sb,
            List<OrientedCubic> segments,
            ref Entity penNode,
            CultureInfo inv)
        {
            for (var i = 0; i < segments.Count; i++)
            {
                var seg = segments[i];
                // Same Edge node as pen tip → continue curve; otherwise Move (unrelated / new trail).
                var continuous = penNode != Entity.Null && penNode == seg.fromNode;

                if (sb.Length > 0) sb.Append(' ');
                if (!continuous)
                {
                    sb.Append('M').Append(' ')
                        .Append(seg.a.x.ToString(inv)).Append(' ').Append(seg.a.z.ToString(inv))
                        .Append(' ');
                }

                sb.Append('C').Append(' ')
                    .Append(seg.b.x.ToString(inv)).Append(' ').Append(seg.b.z.ToString(inv)).Append(", ")
                    .Append(seg.c.x.ToString(inv)).Append(' ').Append(seg.c.z.ToString(inv)).Append(", ")
                    .Append(seg.d.x.ToString(inv)).Append(' ').Append(seg.d.z.ToString(inv));

                penNode = seg.toNode;
            }
        }
    }
}
