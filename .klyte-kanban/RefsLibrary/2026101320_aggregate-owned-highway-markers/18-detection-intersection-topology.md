# Detection — intersection topology (A-6, A-7a/b, A-8, A-9, A-12, A-13a/b)

*Registry: [16](16-ctb-warning-sign-registry.md) · Overview: [15](15-warning-sign-detection-overview.md)*

## Goal

Classify **member junctions** using `ConnectedEdge` incidence and approach angles; emit CTB plates **by official id** (**A-6** single cross; **A-7a/b** side roads; **A-8** / **A-9** T vs Y; **A-12** roundabout; **A-13a/b** merge) **upstream** on the member approach.

## Prerequisites

- Road-entrance node scan pattern: [`AdrAggregateMarkerRoadEntranceGenerator`](../../../BelzontAdr/Systems/AggregateMarkers/AdrAggregateMarkerRoadEntranceGenerator.cs)
- [`TryResolveChainNodeTopology`](../../../BelzontAdr/Utils/AdrAggregateMarkerChainUtil.cs)
- [`HasIncomingTurnOntoMember`](../../../BelzontAdr/Utils/AdrAggregateMarkerJunctionTurnUtil.cs)
- `Game.Net.Roundabout` on node entity
- Two-way gate: [`AnalyzeCrossSection`](../../../BelzontAdr/Utils/AdrAggregateMarkerPoseUtil.cs)

## Roads-only junction gate (crossing-related)

Before topology classification for **A-6**, **A-7a/b**, **A-8**, **A-9**, **A-12**, **A-13a/b**:

1. Collect all **connected** edges at the node used as junction legs (same set as angle / leg count).
2. Require **every** such edge to pass [`AdrNetKindUtil.IsRoadEdge`](../../../BelzontAdr/Utils/AdrNetKind.cs).
3. If **any** leg is Train, Tram, Pathway, Subway, Waterway, Taxiway, etc. → **skip** road-intersection signs at this node (rail / tram handled in [20](20-detection-proximity-crossnet.md) — **A-40** / **A-16**).

Member approach used for advisory must also be **car-capable** (road lanes with `LaneFlags.Road` — [16](16-ctb-warning-sign-registry.md)).

## Two-way gate (A-6, A-7a/b, A-8, A-9)

For each junction candidate, require **at least one** incident **road** edge (member or non-member) with `!CrossSection.IsOneWay`. Otherwise skip **A-6 … A-9** (A-12 / A-13a/b may still apply when roads-only gate passes).

---

## Algorithm

### 1. Enumerate junctions

For each `Entity` node incident to ≥1 **member** edge:

1. Build road incident list via `ConnectedEdge` + `AdrNetKindUtil.IsRoadEdge`.
2. Compute oriented chain meter `J` at node ([`AdrAggregateMarkerChainUtil`](../../../BelzontAdr/Utils/AdrAggregateMarkerChainUtil.cs)).

### 2. Approach angles

For each incident road edge at node:

1. Sample tangent **toward** node at `t = 0` or `1` depending on incidence direction.
2. Normalize to XZ unit vector `vᵢ`.
3. Pairwise angles `α_ij = acos(dot(vᵢ, v_j))` in degrees.

### 3. Leg count and CTB mapping (MBST Vol. II)

| Topology (heuristic) | CTB plate | Notes |
|----------------------|-----------|--------|
| Generic **crossroads** at grade (4-road or MBST “cruzamento de vias”) | **A-6** | **Roads-only** legs; **never** `A-6a/b`. Superseded by A-12 / A-14 / **A-40** / **A-16** per [16](16-ctb-warning-sign-registry.md). |
| Side road joins member; lateral arm on **left** | **A-7a** | *Via lateral à esquerda* |
| Side road joins member; lateral arm on **right** | **A-7b** | *Via lateral à direita* |
| **T** intersection: angle between crossing legs **&gt; 120°** | **A-8** | Single plate — not `A-8a/b` |
| **Y** bifurcation: angle between diverging legs **&lt; 120°** | **A-9** | Single plate — not `A-9a/b` |

**Disambiguation order** (after roundabout / level-crossing / signal checks): merge **A-13** if ramp heuristic matches → else **A-7** if single dominant lateral join → else **A-8** vs **A-9** by MBST angle rule on the non-through legs → else **A-6** when cross pattern holds.

Use tolerances: `angleCrossToleranceDeg` ≈ 25°, `angleTvsYDeg` ≈ **120** (MBST threshold between **A-8** and **A-9**).

### 4. Roundabout (A-12)

If `HasComponent<Roundabout>(node)` → emit **A-12** only; **precedence** suppresses **A-6** at same node ([16](16-ctb-warning-sign-registry.md)).

### 5. Merge / confluência (A-13a/b)

When **one-way** non-member (or member ramp) has [`HasIncomingTurnOntoMember`](../../../BelzontAdr/Utils/AdrAggregateMarkerJunctionTurnUtil.cs) onto member **two-way** carriageway at node → **A-13a** or **A-13b** from merge side relative to member orientation (MBST angle bands — [16](16-ctb-warning-sign-registry.md)).

### 6. Condition anchor

| Field | Value |
|-------|--------|
| `anchorKind` | `Node` |
| `conditionAnchor` | Junction node |
| `conditionChainMeter` | `J` |

Ideal sign uses advisory from [16](16-ctb-warning-sign-registry.md) (global × speed at approach edge).

### 7. Dedup at detector

One raw candidate per `(node, signCode, chainTravelDirection)` before chain post-process.

---

## Tunable constants

| Constant | Suggested |
|----------|-----------|
| `angleCrossToleranceDeg` | 25 |
| `angleTvsYDeg` | 120 |
| `minRoadLegsForCross` | 4 |

---

## Verified APIs (PR-WS-02) — **Closed**

See [23](23-warning-sign-verified-backend-apis.md) § PR-WS-02.

| API | Use |
|-----|-----|
| `Game.Net.Roundabout` on node | **A-12** gate |
| `Game.Net.NodeGeometry.m_Offset`, `m_Flatness` | Down-rank micro-nodes before leg-angle buckets |
| `CompositionFlags.General.FixedNodeSize` / `Roundabout` | Suppress false cross / Y-T on spurious geometry |

Suggested: treat `|m_Offset|` above a tunable threshold as low-confidence junction for **A-6…A-9** (still emit **A-12** when `Roundabout` present).

---

## Contrast with road entrance

| | Road entrance EN | Warning intersection |
|--|------------------|----------------------|
| Placement | **Downstream** ~300 m reassurance | **Upstream** advisory |
| Kind | `RoadEntrance` | `WarningSign` |
| Purpose | Highway ID | Hazard geometry |

---

## Acceptance (doc)

- [x] PR-WS-02 closed — [23](23-warning-sign-verified-backend-apis.md)
- [ ] **Roads-only** junction gate documented (all legs road)
- [ ] Two-way gate documented
- [ ] **A-6**, **A-8**, **A-9** are single CTB ids (no invented a/b)
- [ ] **A-7a/b** = side road L/R (not T-junction)
- [ ] A-12 precedence noted
- [ ] A-13 reuses junction turn util
- [ ] Angle bucketing cites MBST 120° for A-8 vs A-9

## Later

Offset / channelized turn lanes (angle noise)
Pedestrian-only connectors ignored in leg count