# Automated warning sign detection — overview and roadmap

*Added: 2026-11-24 · Foundation: [02](02-ownership-and-nonselect.md)–[04](04-coexistence-and-we.md), [03](03-generator-framework-and-mileage.md) · Presets: [14](14-named-model-presets-up-to-20.md) (**WarningSign exception** below) · Deep specs: [16](16-ctb-warning-sign-registry.md)–[21](21-warning-sign-we-integration.md)

## Goal

Ship **procedural CTB Série A warning-sign placement** on **ADR name-aggregates that have a highway route**: scan the oriented member walk (net graph: `Edge`, `Node`, `Curve`, composition, elevation), emit detected conditions, place aggregate-owned markers upstream, stamp `ADRTrafficSignMarkerData` (sign code + distance to condition **start** and **end** when the hazard has length), resolve **per-CTB-code** visual presets via doc 14 `Hash128` ids.

ADR acts as a **traffic rule scanner**; BelzontWE in-repo formulae expose metadata ([21](21-warning-sign-we-integration.md)). **Third-party WE asset packs are out of scope** for this pack (optional consumer note only).

**WS product coding:** **not started.** This catalog is the implement spec for WS-01…WS-07; sprint breakdown in [24](24-warning-sign-sprint-roadmap.md). **MM is shipped** — see [14](14-named-model-presets-up-to-20.md). Create Kanban board tasks via MCP **only when explicitly requested**.

## Prerequisites

| Depends on | Why |
|------------|-----|
| MK-01…MK-09 + EN (**shipped**) | Reconcile, ownership, lateral pose, junction scans |
| **MM-01…MM-08** (**shipped**, doc 14) | Per-kind preset catalog, `Hash128`, regional marking UI, highway model ids |
| [16](16-ctb-warning-sign-registry.md) | `CtbWarningSignCode`, spacing, advisory math |
| [07](07-lane-pose-and-width-apis.md) | Cross-section / shoulder roles for sign pose |

Do **not** change mileage or road-entrance algorithms ([11](11-mileage-markers-sprint-roadmap.md), [13](13-road-entrance-markers-design-and-roadmap.md)).

## Scope

| In                                                                                                 | Out                                                                              |
| -------------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------- |
| `AdrAggregateMarkerKind.WarningSign` generator on **highway aggregates**                           | City-wide scan without aggregate host                                            |
| `ADRTrafficSignMarkerData` on generated markers                                                    | Overloading `ADRHighwayMarkerData` for sign semantics                            |
| CTB Série A codes in [16](16-ctb-warning-sign-registry.md) (+ sub-codes as enum values)            | Legal/regulatory certification claims                                            |
| Per-highway **CTB code → preset id | disabled** map                                                | Master `warningSignsEnabled` (off = all codes disabled)                          |
| Warning preset catalog **3 × N**; names `[enum int]` (e.g. `[10]`); UI reference label CTB/MUTCD/… | 20/kind cap for WarningSign ([14](14-named-model-presets-up-to-20.md) exception) |
| Regional: **Setup with first**, **Remove all**, **Advanced** modal                                 | Per-instance sign picker / hide                                                  |
| In-repo WE formulae + PSL                                                                          | WE community **asset pack** authoring guides                                     |
| Detector specs [17](17-detection-curve-geometry.md)–[20](20-detection-proximity-crossnet.md)       | Edge-only metadata without spawn entities                                        |

---

## Locked product decisions

| Topic               | Rule                                                                                                                                                                                                                                     |
| ------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Host                | ADR name-aggregate + `HasHighwayRoute`                                                                                                                                                                                                   |
| Metadata            | `ADRTrafficSignMarkerData` — see [21](21-warning-sign-we-integration.md); separate from [`ADRHighwayMarkerData`](../../../BelzontAdr/Components/ADRHighwayMarkerData.cs)                                                                 |
| Enable              | **Per-CTB mapping only** — each code disabled or bound to a preset; no aggregate master warning flag                                                                                                                                     |
| Presets             | Doc 14 + **WarningSign**: max `3 × N` (`N` = enum rows in [16](16-ctb-warning-sign-registry.md)); **stored** name prefix `[{signCode int}]` — e.g. `[10]`; **display** uses `TrafficSignReferenceSystem` (CTB / MUTCD / Vienna / future) |
| Slot id             | `AdrAggregateMarkerSlot` **v2:** add `signCode` byte; `conditionEndChainMeter` (or sentinel = start when point condition); keep `targetChainMeters`, `lateralRole`, anchor entity                                                        |
| Advisory            | Global default meters × **speed scale** → ideal sign chain meter; sparse per-code overrides in [16](16-ctb-warning-sign-registry.md)                                                                                                     |
| Post-process        | Full chain → **precedence** (semantic dupes only) → **redistribute** for **≥ 100 m** spacing from **chain start** — **no discard for spacing**                                                                                           |
| A-6…A-9, A-12, A-13 | **Roads-only** junction — every leg `IsRoadEdge`; ≥ one **two-way** arm where applicable ([16](16-ctb-warning-sign-registry.md), [18](18-detection-intersection-topology.md))                                                            |
| Rail / tram         | **A-40** (`Gate` on node) / **A-39** (LC without `Gate`); **A-16** tram — vehicle-type check per segment ([20](20-detection-proximity-crossnet.md), [23](23-warning-sign-verified-backend-apis.md))                                        |
| CTB baseline        | Geometric/heuristic baseline bridging Vienna + MUTCD **reference only**                                                                                                                                                                  |

---

## Architecture

### Pipeline (generator)

```text
Gate: HasHighwayRoute + at least one CTB code enabled in per-highway map
  1. Walk ADRNameAggregateElement (oriented chain)
  2. Run detectors → raw candidates (code, conditionAnchor, `conditionChainMeter`, optional `conditionEndChainMeter`)
  3. idealSign = conditionChainM - advisoryEffective (global × speedScale)
  4. Precedence pass → drop semantic duplicates only
  5. Spacing redistribution → placed chain meters (min 100 m apart, all signs kept)
  6. Map (edge, curvePos), lateral role, preset Hash128 from CTB map
  7. AdrAggregateMarkerDesiredSlot → reconcile → ADRTrafficSignMarkerData + KindDefaults
```

```mermaid
flowchart TB
  subgraph agg [Highway aggregate]
    Rules[CTB code to preset map]
    Walk[Member chain walk]
  end
  subgraph detect [Detectors]
    D17[17 curves]
    D18[18 intersections]
    D19[19 profile]
    D20[20 proximity]
  end
  subgraph post [Post-process]
    Prec[Precedence dupes]
    Space[100m redistribute]
  end
  Walk --> detect
  detect --> Raw[Raw candidates]
  Raw --> Prec
  Prec --> Space
  Space --> Slots[Desired slots]
  Rules --> Slots
  Slots --> Reconcile[AdrAggregateMarkerReconcileSystem]
```

### Reuse (do not reinvent)

| Concern | Anchor |
|---------|--------|
| Chain meters | [`AdrAggregateMarkerChainUtil`](../../../BelzontAdr/Utils/AdrAggregateMarkerChainUtil.cs) |
| Junctions | [`AdrAggregateMarkerRoadEntranceGenerator`](../../../BelzontAdr/Systems/AggregateMarkers/AdrAggregateMarkerRoadEntranceGenerator.cs) |
| Turns / merges | [`AdrAggregateMarkerJunctionTurnUtil`](../../../BelzontAdr/Utils/AdrAggregateMarkerJunctionTurnUtil.cs) |
| Lateral | [`AdrAggregateMarkerPoseUtil`](../../../BelzontAdr/Utils/AdrAggregateMarkerPoseUtil.cs), [07](07-lane-pose-and-width-apis.md) |
| Rail | [`AdrNetKind`](../../../BelzontAdr/Utils/AdrNetKind.cs) |
| Presets | [`AdrAggregateMarkerKindSettingsSystem`](../../../BelzontAdr/Systems/AdrAggregateMarkerKindSettingsSystem.cs), [`AggregateMarkerModelPreset`](../../../BelzontAdr/Components/AggregateMarkerModelPreset.cs) |

### Dirty sources

Membership / maintenance, highway data, **CTB map** or catalog changes, member `Curve` / `EdgeGeometry` / `Composition` / `Elevation`, nearby building or track graph changes in scan windows ([20](20-detection-proximity-crossnet.md)).

---

## WarningSign preset catalog (doc 14 exception)

| Topic          | Mileage / RoadEntrance (doc 14) | **WarningSign**                                                                                                                                              |
| -------------- | ------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| New-city factory preset | **1** per kind (`EnsureCatalog` → placeholder mesh) | **None** — catalog starts **empty**; no `CreateFactoryPreset` on bootstrap ([14](14-named-model-presets-up-to-20.md) exception) |
| Max presets    | 20                              | `3 × N` (`N` = count of `CtbWarningSignCode` values shipped)                                                                                                 |
| Naming         | Free (≤30 chars)                | `[signCode int]` prefix — e.g. `[10]`, `[30]`; optional suffix after `]`                                                                                     |
| Display labels | Raw `displayName` in dropdowns  | **Formatted** label: reference code for parsed int + suffix ([16](16-ctb-warning-sign-registry.md) **reference display**)                                    |
| Highway link   | One `Hash128` per kind          | **Map per** `CtbWarningSignCode` → `Hash128` or disabled                                                                                                     |
| Regional UI    | Add/remove/rename rows          | **+ Setup with first**, **Remove all**, **Advanced** modal; **reference system** picker (CTB / MUTCD / Vienna); optional card chrome for WarningSign presets |

**Setup with first:** for each implemented `signCode`, bind **first** catalog preset with prefix `[{signCode}]`; **skip** codes with no match.

**Remove all:** set every code in the highway map to **disabled** (default).

**Advanced:** list each shipped enum row with **reference label** (per `TrafficSignReferenceSystem`) → preset dropdown filtered by `[{int}]` prefix (or none) + **disable**.

---

## Per-highway rules (sketch)

Extend `ADRNameAggregateMarkerRules` (version bump at implement):

| Field | Role |
|-------|------|
| `warningSignBindings` | Serializable list or map: `CtbWarningSignCode` → `Hash128 presetId` or sentinel **disabled** |
| (no `warningSignsEnabled`) | Generation active iff **any** code has non-disabled preset |

Spawn: for each desired slot, `signCode` → lookup binding → `GetDefaultsForAggregateSpawn(WarningSign, presetId)` (doc 14 path).

---

## Reading order

| # | Doc |
|---|-----|
| 15 | This file — overview, WS catalog, presets exception |
| 16 | [CTB registry, spacing, advisory](16-ctb-warning-sign-registry.md) |
| 17 | [Curve A-1a/b … A-5a/b](17-detection-curve-geometry.md) |
| 18 | [Intersection variants A-6…A-13](18-detection-intersection-topology.md) |
| 19 | [Profile variants A-20…A-42](19-detection-profile-elevation.md) |
| 20 | [Proximity A-32a/b, A-33a/b, A-14, A-16, A-40](20-detection-proximity-crossnet.md) |
| 21 | [WE / ADRTrafficSignMarkerData](21-warning-sign-we-integration.md) |
| 22 | [PR-WS research index](22-warning-sign-research-index.md) |
| 23 | [Verified backend APIs](23-warning-sign-verified-backend-apis.md) (PR-WS **closed**) |
| 24 | [Multi-sprint roadmap & Kanban catalog](24-warning-sign-sprint-roadmap.md) |

---

## WS task catalog (future coding)

*Detailed sprint grouping and superficial subtasks: [24](24-warning-sign-sprint-roadmap.md).*

| Order | ID | Title | Size | Depends | Outcome |
|-------|-----|-------|------|---------|---------|
| 1 | WS-01 | Types: `TrafficSignGroup`, `CtbWarningSignCode`, `ADRTrafficSignMarkerData`, slot v2, CTB map on rules; WarningSign catalog cap | M | MM ✓ | Save/load + preset cap |
| 2 | WS-02 | `AdrTrafficSignCurveUtil`, `NodeUtil`, `ProfileUtil`, `ProximityUtil` | L | WS-01 | Detector primitives |
| 3 | WS-03 | `AdrAggregateMarkerWarningSignGenerator` + chain post-process | **L** | WS-02, [16](16-ctb-warning-sign-registry.md) | Desired slots |
| 4 | WS-04 | Reconcile: component stamp, preset by CTB map | M | WS-03 | World props |
| 5 | WS-05 | In-repo WE formulae + PSL group | M | WS-01 | [21](21-warning-sign-we-integration.md) |
| 6 | WS-06 | Regional 3-button UX, advanced modal, highway CTB UI, i18n glossary | **L** | WS-04, MM ✓ | Player config |
| 7 | WS-07 | Dogfood checklist | M | WS-03–06 | PR-WS research **closed** ([23](23-warning-sign-verified-backend-apis.md)) |

```text
MM (doc 14) — delivered
  │
  ▼
WS-01 ──► WS-02 ──► WS-03 ──► WS-04 ──► WS-07
  │                    │
  └──► WS-05 ──────────┘
  WS-06 ◄── WS-04
```

Epic slug suggestion: `adr-wsign` (≤15). **Multi-sprint** WS epic; **MM delivered**. WS-02 + WS-03 are L spikes.

---

## Acceptance checklist (doc pack)

- [x] Docs 15–22 exist and cross-link
- [x] Locked decisions match AskQuestions 2026-11-24 (spacing redistribute, CTB map, no master enable)
- [x] WarningSign preset exception documented vs doc 14
- [x] PR-WS rows in [22](22-warning-sign-research-index.md)
- [x] Pack index [00](00-README.md), [01](01-non-goals.md), [03](03-generator-framework-and-mileage.md), [05](05-change-map-and-mk-catalog.md), [06](06-pending-research.md) updated
- [x] WS doc pack only — **no WS product code** yet (**MM** preset code already shipped)
- [ ] WS-01…WS-07 product acceptance (future)

## Resolved decisions

| Subject   | Decision                                                                                          |
| --------- | ------------------------------------------------------------------------------------------------- |
| Component | `ADRTrafficSignMarkerData` + `TrafficSignGroup`                                                   |
| Spacing   | Redistribute; min 100 m from chain start; no spacing discard                                      |
| Enable    | CTB map only                                                                                      |
| Presets   | 3× **N**; stored `[enum int]`; UI reference CTB/MUTCD/Vienna; **MM shipped**                        |
| Factory catalog | **No** auto preset on new city (`EnsureCatalog` empty); player **Add** only; **Add** may use `CreateFactorySeed()` mesh ([14](14-named-model-presets-up-to-20.md)) |
| CTB enum  | **Official plate id** — letters only when CTB defines a/b ([16](16-ctb-warning-sign-registry.md)) |

## Later (not this epic)

- City-wide non-aggregate warning signs
- Regulatory / série B on same component (`TrafficSignGroup`)
- Duplicate-preset action beyond Setup with first