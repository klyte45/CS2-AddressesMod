# Warning sign detection — verified Game APIs (PR-WS-01…08)

*Pack: [00-README](00-README.md) · Index: [22](22-warning-sign-research-index.md) (recipes) · Pattern: [07](07-lane-pose-and-width-apis.md)*

Closes **PR-WS-01…08** via **kcs2m** backend MCP (build `Game.dll`, `Colossal.Mathematics.dll`). Detectors: [17](17-detection-curve-geometry.md) (curves), [26](26-a-6-a-15-raw-rules.md) (non-curve). Advisory speed scale: [16](16-ctb-warning-sign-registry.md).

## Summary

| ID | Topic | Primary types | Detector doc |
|----|-------|----------------|--------------|
| PR-WS-01 | Curve / Bezier sampling | `Game.Net.Curve`, `MathUtils` on `Bezier4x3` | [17](17-detection-curve-geometry.md) |
| PR-WS-02 | Junction angle noise | `Roundabout`, `NodeGeometry`, `CompositionFlags` | [26](26-a-6-a-15-raw-rules.md) Case 2 (`GetAngleToPoint`) |
| PR-WS-03 | Rail level crossing | `Gate`, `LevelCrossing` flags | [26](26-a-6-a-15-raw-rules.md) Case 5 A-39/A-40 |
| PR-WS-04 | Crosswalk | `CompositionFlags.General.Crosswalk`, `NetCompositionCrosswalk` | [26](26-a-6-a-15-raw-rules.md) Case 0 A-32b |
| PR-WS-05 | Signals + speed class | `TrafficLights`, `CarLane.m_SpeedLimit` | [26](26-a-6-a-15-raw-rules.md) Case 0 A-14 |
| PR-WS-06 | School zone | `Game.Buildings.School`, `SchoolData` | [26](26-a-6-a-15-raw-rules.md) (deferred plates) |
| PR-WS-07 | Advisory `speedScale` | `CarLane`, `RoadData`, `NetInitializeSystem` | [16](16-ctb-warning-sign-registry.md) |
| PR-WS-08 | Vehicle / net kind | `LaneFlags`, `TrackData.m_TrackType` | [26](26-a-6-a-15-raw-rules.md) Case 5, [`AdrNetKindUtil`](../../../BelzontAdr/Utils/AdrNetKind.cs) |

---

## Explicit non-APIs

| Assumption | Verified |
|------------|----------|
| Runtime `struct SpeedLimit` on edges/nodes | **No** — use `CarLane` / `RoadData` |
| Runtime `struct Crosswalk` ECS component | **No** — composition + lane flags |
| Runtime `struct LevelCrossing` ECS component | **No** — `CompositionFlags.General.LevelCrossing`, lane/light flags |
| `MathUtils.Curvature` on `Bezier4x3` | **No** — only `Bezier4x2` (`Colossal/Mathematics/MathUtils.cs` ~L241) |
| Per-lane `VehicleTypes` on `NetCompositionLane` | **No** — prefab `TrackData` + `LaneFlags` |

---

## PR-WS-01 — Curve geometry

**Product rule (locked):** heading **finite difference** on XZ tangents from `MathUtils.Tangent(Bezier4x3, t)` — see [17](17-detection-curve-geometry.md). `NetUtils.CalculateCurviness` is **reference only** (not a CTB classifier, not a prefilter).

| Concern | Type / API | File (line) | Notes |
|---------|------------|-------------|--------|
| Edge curve | `Game.Net.Curve` — `m_Bezier` (`Bezier4x3`), `m_Length` | `Game/Net/Curve.cs` (L9–L13) | Deserialize sets `m_Length = MathUtils.Length(m_Bezier)` (~L23) |
| Position / tangent | `MathUtils.Position`, `MathUtils.Tangent`, `MathUtils.Length` on **Bezier4x3** | `Colossal/Mathematics/MathUtils.cs` (~L581–L633) | ADR pose: [`AdrAggregateMarkerPoseUtil`](../../../BelzontAdr/Utils/AdrAggregateMarkerPoseUtil.cs) L133–134 |
| 2D curvature only | `MathUtils.Curvature(Bezier4x2, t)` | `MathUtils.cs` (L241–L248) | **Not** used in v1 detector |
| Game edge “curviness” | `NetUtils.CalculateCurviness(Curve, width)` | `Game/Net/NetUtils.cs` (L230–L257) | Samples t=0.25/0.5/0.75; angle/distance heuristic — **reference** |
| Lane curviness | `CarLane.m_Curviness` | `Game/Net/CarLane.cs` (L17) | Set via `NetUtils.CalculateCurviness` in `LaneSystem` — **do not** use for A-1…A-5 spans |

**Sampling recipe:** map arc length `s` → parameter `t` on `curve.m_Length`; `θ = atan2(MathUtils.Tangent(curve.m_Bezier, t).xz)`; unwrap; κ ≈ Δθ/Δs.

---

## PR-WS-02 — Intersection / roundabout noise

| Concern | Type / API | File (line) | Notes |
|---------|------------|-------------|--------|
| Roundabout tag | `Game.Net.Roundabout` (empty) on **node** | `Game/Net/Roundabout.cs` (L6) | → **A-12** |
| Node sizing hints | `NodeGeometry` — `m_Bounds`, `m_Position`, `m_Flatness`, `m_Offset` | `Game/Net/NodeGeometry.cs` (L7–L15) | Filter micro-offset / noisy legs before `acos` leg pairs |
| Composition node flags | `CompositionFlags.General.Roundabout`, `FixedNodeSize`, `LevelCrossing` | `Game/Prefabs/CompositionFlags.cs` | With `GeometrySystem` — skip spurious cross/Y-T buckets |

**Heuristic (doc):** before leg-count / angle topology on [18](18-detection-intersection-topology.md), down-rank or skip nodes with extreme `NodeGeometry.m_Offset` or non-road pseudo-connectors (same `IsRoadEdge` gate as product).

---

## PR-WS-03 — At-grade rail (A-39 / A-40)

| Concern | Type / API | File (line) | Notes |
|---------|------------|-------------|--------|
| Gated crossing | `Game.Net.Gate` — `Entity m_Domain` on **node** | `Game/Net/Gate.cs` (L6–L8) | Prefab: `Game/Prefabs/GateData.cs` (L6) |
| Level-crossing composition | `CompositionFlags.General.LevelCrossing` | `Game/Prefabs/CompositionFlags.cs` (~L18) | On net composition at crossing |
| Node traffic lights | `TrafficLights.m_Flags` — `TrafficLightFlags.LevelCrossing` | `Game/Net/TrafficLights.cs` (L10), `TrafficLightFlags.cs` (~L8) | LC signal mode |
| Runtime lanes | `CarLaneFlags.LevelCrossing`, `TrackLaneFlags.LevelCrossing` | `Game/Net/CarLaneFlags.cs`, `TrackLaneFlags.cs` | Set in `LaneSystem` when composition LC |

**Predicates (locked):**

| Code | When |
|------|------|
| **A-40** | Train leg + car-capable road leg + **`HasComponent<Gate>(node)`** (+ [PR-WS-08](#pr-ws-08--vehicle--net-kind)) |
| **A-39** | Same topology + level-crossing flags (`General.LevelCrossing` and/or `TrafficLightFlags.LevelCrossing` / lane LC on approach) and **no** `Gate` on node |

---

## PR-WS-04 — Crosswalk (A-32b v1)

**v1:** **A-32b** only. **A-32a** deferred (Later) — no pathway/pedestrian-strip heuristic in this closure.

| Concern | Type / API | File (line) | Notes |
|---------|------------|-------------|--------|
| Marked crosswalk | `CompositionFlags.General.Crosswalk` | `Game/Prefabs/CompositionFlags.cs` | Primary A-32b signal at node/edge composition |
| Crosswalk strips | `DynamicBuffer<NetCompositionCrosswalk>` — `m_Start`, `m_End`, `m_Lane`, `m_Flags` | `Game/Prefabs/NetCompositionCrosswalk.cs` (L7–L15) | Prefab composition buffer |
| Pedestrian lanes | `LaneFlags.Pedestrian` on `NetCompositionLane` | `Game/Prefabs/LaneFlags.cs` (L12) | Supporting; not A-32a v1 |

Discovery: walk member junctions / composition entities — **no** city-wide `Crosswalk` component query.

---

## PR-WS-05 — Traffic signals + high speed (A-14)

| Concern | Type / API | File (line) | Notes |
|---------|------------|-------------|--------|
| Signals at node | `Game.Net.TrafficLights` on **node** | `Game/Net/TrafficLights.cs` (L6–L18) | Exclude LC-only: `(m_Flags & LevelCrossing) != 0` without road intersection semantics |
| Threshold speed | `CarLane.m_SpeedLimit` (m/s) on approach car lanes | `Game/Net/CarLane.cs` (L15) | Compare to `speedSignalWarnMinKph` via **× 3.6** |
| Prefab fallback | `RoadData.m_SpeedLimit` | `Game/Prefabs/RoadData.cs` (L10) | m/s after init |
| Highway hint | `CarLaneFlags.Highway` | `Game/Net/CarLaneFlags.cs` | Optional co-gate with doc constant |

**Doc constant:** `speedSignalWarnMinKph` = **70** → **19.444… m/s** at runtime compare.

---

## PR-WS-06 — School zone (A-33a/b) — deferred (not shipped in v1 catalog)

| Concern | Type / API | File (line) | Notes |
|---------|------------|-------------|--------|
| School building | `Game.Buildings.School` on building entity | `Game/Buildings/School.cs` (L6–L14) | Windowed query near chain samples |
| Prefab | `SchoolData` — `m_EducationLevel`, capacity fields | `Game/Prefabs/SchoolData.cs` (L7–L13) | Optional filter |
| A-33b | Combine `School` proximity + `CompositionFlags.General.Crosswalk` at access node | [20](20-detection-proximity-crossnet.md) | School crossing plate |

---

## PR-WS-07 — Speed scale (advisory)

### Unit chain (kcs2m)

| Layer | Unit | Example (100 km/h sign) |
|-------|------|-------------------------|
| `RoadPrefab.m_SpeedLimit` | **km/h** (authoring) | `100` (`Game/Prefabs/RoadPrefab.cs` ~L18) |
| `RoadData.m_SpeedLimit` after bake | **m/s** = prefab `/ 3.6f` | `27.777…` (`Game/Prefabs/NetInitializeSystem.cs` ~L2018) |
| `CarLane.m_SpeedLimit` / `m_DefaultSpeedLimit` | **m/s** on runtime lanes | `Game/Net/CarLane.cs` (L13–L15) |
| Display / vanilla signs | km/h | `× 3.6f` (`Game/Objects/SecondaryObjectSystem.cs` ~L2265, L2904) |

**Do not use** simulation halving: `CarLaneSpeedIterator` applies `m_SpeedLimit * 0.5f` (or `0.8f` secured) for drive speed only (`Game/Simulation/CarLaneSpeedIterator.cs` ~L175).

### Locked formula ([16](16-ctb-warning-sign-registry.md))

```text
speedRef       = max CarLane.m_SpeedLimit on car-capable lanes of member approach at condition (m/s)
speedDesignMax = EdgeCurve anchor: max m_SpeedLimit on that edge’s car lanes
                 Node anchor: max m_SpeedLimit across car-capable road legs at the node
speedScale     = clamp(speedRef / speedDesignMax, speedScaleMin, speedScaleMax)
```

---

## PR-WS-08 — Vehicle / net kind (crossing pairs)

| Check | API | Notes |
|-------|-----|--------|
| Car-capable road | `NetCompositionLane` with `LaneFlags.Road` | Same as [07](07-lane-pose-and-width-apis.md) |
| Train / tram edge kind | `TrackData.m_TrackType` — `TrackTypes.Train`, `Tram`, … | `Game/Prefabs/TrackData.cs` (L9) |
| ADR mapping | [`AdrNetKindUtil.MapTrackType`](../../../BelzontAdr/Utils/AdrNetKind.cs) | Train vs tram vs subway |
| Runtime track lanes | `Game.Net.TrackLane` — `m_SpeedLimit`, flags | Under train/tram edge sub-lanes |

Pathfind `CarTypes` / `m_VehicleTypes` are **not** used for crossing validation at net build time.

---

## kcs2m recipes (audit)

Copied from [22](22-warning-sign-research-index.md) — executed for this closure.

### PR-WS-01

```text
kcs2m_backend_search pattern="struct Curve" dlls=["Game.dll"]
kcs2m_backend_context dll=Game.dll file=Game/Net/Curve.cs line=9
kcs2m_backend_search pattern="Tangent" dlls=["Colossal.Mathematics.dll","Game.dll"]
```

### PR-WS-02

```text
kcs2m_backend_search pattern="Roundabout|NodeGeometry" dlls=["Game.dll"]
```

### PR-WS-03

```text
kcs2m_backend_search pattern="struct Gate|LevelCrossing" dlls=["Game.dll"]
kcs2m_backend_context dll=Game.dll file=Game/Net/Gate.cs line=6
```

### PR-WS-04

```text
kcs2m_backend_search pattern="Crosswalk" dlls=["Game.dll"]
```

### PR-WS-05

```text
kcs2m_backend_search pattern="TrafficLights|m_SpeedLimit" dlls=["Game.dll"] pathFilter=Net
```

### PR-WS-06

```text
kcs2m_backend_search pattern="School" dlls=["Game.dll"]
```

### PR-WS-07

```text
kcs2m_backend_search pattern="m_SpeedLimit" dlls=["Game.dll"] pathFilter=Prefabs/Road
kcs2m_backend_context dll=Game.dll file=Game/Prefabs/NetInitializeSystem.cs line=2018
```

### PR-WS-08

```text
kcs2m_backend_search pattern="LaneFlags|TrackTypes|struct TrackData" dlls=["Game.dll"]
```

Pair with [`AdrNetKindUtil`](../../../BelzontAdr/Utils/AdrNetKind.cs).

---

## Acceptance (doc)

- [x] PR-WS-01…08 verified tables with file:line anchors
- [x] Recipes recorded
- [x] Non-APIs listed
- [x] Linked from [22](22-warning-sign-research-index.md) as **Closed**