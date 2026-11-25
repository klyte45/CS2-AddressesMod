# Detection — cross-network and proximity (A-32a/b, A-14, A-33a/b, A-16, A-40)

*Registry: [16](16-ctb-warning-sign-registry.md) · Overview: [15](15-warning-sign-detection-overview.md)*

## Goal

Detect **gated rail crossings**, **tram/VLT crossings**, **crosswalks**, **signalized high-speed approaches**, and **school zones** near the highway aggregate chain using cross-net graph queries and building proximity — without city-wide full-map scans.

**Out of v1:** **A-39** (*sem barreira*) — CS2 does not model unguarded at-grade rail crossings; use **A-40** only when a gated crossing exists.

## Performance

- Window: member chain ± `proximityScanMarginMeters` (default **500**) for building queries; nodes use full junction set from member walk.
- Invalidate when train / tram graph, buildings, or traffic light components change inside window.

---

## Vehicle / net kind checks (A-40, A-16)

Shared helpers with intersection **roads-only** gate ([18](18-detection-intersection-topology.md)) — [16](16-ctb-warning-sign-registry.md).

| Leg | Requirement |
|-----|-------------|
| **Member approach** (road) | [`IsRoadEdge`](../../../BelzontAdr/Utils/AdrNetKind.cs) and ≥1 lane with **`LaneFlags.Road`** (car-usable — same lane walk as [`AdrAggregateMarkerPoseUtil`](../../../BelzontAdr/Utils/AdrAggregateMarkerPoseUtil.cs)) |
| **Train leg** (A-40) | `AdrNetKind.Train` on incident edge; composition allows **train** vehicle type on that segment (PR-WS-08) |
| **Tram leg** (A-16) | `AdrNetKind.Tram` or track with **`TrackTypes.Tram`**; tram lanes allow **tram** vehicles on that segment (PR-WS-08) |

Do not emit **A-40** / **A-16** when the member edge is not car-capable, or when the track leg does not carry the expected vehicle type (e.g. decorative track without tram traffic).

---

## A-40 Gated rail at-grade

### Algorithm

1. For each junction node on member walk where **roads-only** gate **fails** due to **Train** leg (or mixed node — do not emit **A-6** here).
2. Member **road** leg satisfies **car-capable** check above.
3. Incident **Train** edge at node; **train** vehicle type allowed on track segment.
4. **`HasComponent<Gate>(node)`** or level-crossing gate on edge (PR-WS-03) — **required** in CS2 (no A-39 fallback).
5. **Anchor:** `Node`; precedence vs **A-6** ([16](16-ctb-warning-sign-registry.md)).
6. Advisory override 300 m.

### PR-WS-03

`kcs2m_backend_search`: `Game.Net.Gate`, level crossing components on track–road nodes.

---

## A-16 Tram / VLT crossing

### Algorithm

1. Junction on member walk with incident **`AdrNetKind.Tram`** edge (or train track classified tram-only per [`TryGetNetKind`](../../../BelzontAdr/Utils/AdrNetKind.cs)).
2. Member **road** leg **car-capable**; tram leg **tram-capable** (PR-WS-08).
3. Emit when crossing geometry threatens same node as highway approach (shared node with tram track — not roads-only → no **A-6**).
4. **Anchor:** `Node`; advisory override 300 m (same family as A-40).

### PR-WS-08

Lane / track **allowed vehicle** discovery for crossing pair validation (`LaneFlags`, `TrackTypes`, car vs tram types).

---

## A-14 Traffic signals on high-speed roads

### Algorithm

1. Node has `TrafficLights` component; **roads-only** junction (all legs road) when co-located with intersection signs.
2. Approach member edge speed class (prefab) ≥ `speedSignalWarnMinKph` or lane count ≥ highway threshold.
3. Member approach **car-capable**.
4. Emit upstream; precedence over A-6 when co-located.
5. Advisory override 250 m.

| Constant | Suggested |
|----------|-----------|
| `speedSignalWarnMinKph` | 70 |

### PR-WS-05

Confirm speed field on `NetCompositionData` / lane vs `SpeedLimit` component.

---

## A-32a / A-32b Pedestrians (pending PR-WS-04)

### Algorithm

1. **A-32b** when vanilla **marked crosswalk** (signed crossing) within `crosswalkLateralMaxMeters` of member chain (mid-block, not at classified A-6 node).
2. **A-32a** when pedestrian demand / crossing **zone** without a signed crosswalk marker on chain — e.g. recurring pedestrian path attachment along member (heuristic TBD).
3. Map nearest chain meter to feature center; **Anchor:** `ChainMeter` or `EdgeCurve`.

**Status:** **provisional** until PR-WS-04 distinguishes crosswalk ECS vs generic pedestrian activity.

### PR-WS-04

Search patterns: `Crosswalk`, pedestrian lane flags, pathfind connection types (kcs2m recipe in [22](22-warning-sign-research-index.md)).

---

## A-33a / A-33b School zone (pending PR-WS-06)

### Algorithm

1. **A-33a** — education building within `schoolRadiusMeters` of chain sample points → *área escolar* upstream of access / along frontage.
2. **A-33b** — when **marked school crosswalk** (or paired horizontal marking) at same zone → emit at crosswalk approach (may follow **A-33a** upstream per MBST).
3. First hit along chain → condition at nearest approach chain meter; lateral tie-break via building access road.

| Constant | Suggested |
|----------|-----------|
| `schoolRadiusMeters` | 80 |
| `schoolSampleStepMeters` | 50 |

### PR-WS-06

`School` component, `Game.Buildings` prefab categories — kcs2m search before implement.

---

## Acceptance (doc)

- [ ] **A-39** absent from enum + detectors
- [ ] A-40 gated-only; vehicle checks on road + train legs
- [ ] A-16 tram crossing + vehicle checks
- [ ] Each code references research id where open
- [ ] Windowed scan documented
- [ ] Precedence cross-refs to 16

## Later

Hospital / elderly zone codes
Multiple crosswalk dedup along same block