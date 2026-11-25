# Aggregate-owned CTB warning signs — multi-sprint roadmap & Kanban catalog

*Added: 2026-11-24 · Hub: [15](15-warning-sign-detection-overview.md) · Registry: [16](16-ctb-warning-sign-registry.md) · Detectors: [17](17-detection-curve-geometry.md)–[20](20-detection-proximity-crossnet.md) · WE: [21](21-warning-sign-we-integration.md) · Research: [22](22-warning-sign-research-index.md), [23](23-warning-sign-verified-backend-apis.md) · Presets: [14](14-named-model-presets-up-to-20.md) (**MM shipped**) · Foundation: MK / EN / MM delivered*

## Goal

Ship **procedural CTB Série A warning-sign placement** on ADR name-aggregates with a highway route: detector pipeline, **precedence + 100 m redistribution**, per-CTB-code preset binding, reconcile spawn, regional UX, and in-repo BelzontWE formulae — per locked specs in docs **15–23**.

This catalog is for **future** coding sprints. Create Kanban board tasks via MCP **only when explicitly requested**.

## Prerequisites

| Depends on | Why |
|------------|-----|
| MK + EN + **MM** (**delivered**) | Reconcile, ownership, lateral pose, `Hash128` catalog, highway rules host |
| [16](16-ctb-warning-sign-registry.md) | `CtbWarningSignCode`, advisory, spacing, precedence |
| [17](17-detection-curve-geometry.md)–[20](20-detection-proximity-crossnet.md) | Detector algorithms + tunables |
| [23](23-warning-sign-verified-backend-apis.md) | PR-WS **closed** — backend facts for implement |
| [21](21-warning-sign-we-integration.md) | `ADRTrafficSignMarkerData` vs `ADRHighwayMarkerData` |

Do **not** change mileage or road-entrance algorithms ([11](11-mileage-markers-sprint-roadmap.md), [13](13-road-entrance-markers-design-and-roadmap.md)).

## Scope (summary)

| In | Out |
|----|-----|
| `AdrAggregateMarkerKind.WarningSign` generator (**highway aggregates only**) | City-wide scan without aggregate host |
| `ADRTrafficSignMarkerData` + slot **v2** (`signCode`, extent fields) | Master `warningSignsEnabled` flag |
| Per-highway **CTB code → preset / disabled** map | Legal CTB certification claims |
| Warning preset catalog **3 × N**; `[enum int]` names; reference labels in UI | Per-instance sign picker / hide |
| Regional **Setup with first**, **Remove all**, **Advanced** + reference system | Third-party WE asset-pack guides |
| Dogfood vs docs 17–20 acceptance rows | Full CTB A-series beyond v1 table |

---

## Recommended epic / sprint plan

| Field | Value |
|-------|--------|
| Epic label | **ADR aggregate CTB warning signs** |
| Epic slug | `adr-wsign` (≤15 chars) |
| Sprint plan | **Multi-sprint** — WS-01…WS-07 (not one sprint; WS-02 + WS-03 are **L** spikes) |
| Effort band | ~**3–4** coding sprints at MK/EN velocity (see grouping below) |
| Board IDs | **0108**–**0113** archived (Sprints A–C); **0114** (WS-04), **0115** (WS-06), **0116** (WS-07) backlog **N**, epic `adr-wsign` — Sprint D not started |
| Research | PR-WS **closed** — no research sprint gate |

### Suggested sprint grouping (planning only)

| Sprint | Tasks | Focus |
|--------|-------|--------|
| **A** | WS-01, WS-05 | Types, rules CTB map, catalog cap, WE formulae + PSL |
| **B** | WS-02 | Detector **util** libraries (17–20 primitives) |
| **C** | WS-03 | Generator + post-process (16 precedence/spacing/advisory) |
| **D** | WS-04, WS-06, WS-07 | Reconcile stamp, regional/highway UI + i18n, dogfood |

```text
MM (doc 14) — delivered
  │
  ▼
Sprint A: WS-01 ──────────────┐
         WS-05 ───────────────┤ (parallel after WS-01 types)
                              ▼
Sprint B: WS-02 (17–20 utils)
                              ▼
Sprint C: WS-03 (generator + 16 post-process)
                              ▼
Sprint D: WS-04 ──► WS-06 ──► WS-07
```

---

## Task catalog (superficial)

| Order | ID | Title | Size | Depends | Primary docs | Outcome |
|-------|-----|-------|------|---------|--------------|---------|
| 1 | WS-01 | Types, component, slot v2, rules CTB map, WarningSign catalog cap | M | MM ✓ | [16](16-ctb-warning-sign-registry.md), [15](15-warning-sign-detection-overview.md) | Save/load; preset cap **3 × N** |
| 2 | WS-02 | Detector utils (curve, junction, profile, proximity) | **L** | WS-01 | [17](17-detection-curve-geometry.md)–[20](20-detection-proximity-crossnet.md), [23](23-warning-sign-verified-backend-apis.md) | Raw candidate emission APIs |
| 3 | WS-03 | `AdrAggregateMarkerWarningSignGenerator` + chain post-process | **L** | WS-02 | [16](16-ctb-warning-sign-registry.md), [15](15-warning-sign-detection-overview.md) | Desired slots w/ placed chain meters |
| 4 | WS-04 | Reconcile: register generator; stamp component; preset via CTB map | M | WS-03 | [21](21-warning-sign-we-integration.md), [16](16-ctb-warning-sign-registry.md) | World props + metadata |
| 5 | WS-05 | `AdrTrafficSignMarkerWEFn` + PSL groups + optional wedefault smoke | M | WS-01 | [21](21-warning-sign-we-integration.md) | WE reads sign semantics |
| 6 | WS-06 | Regional 3-button UX, advanced modal, highway CTB UI, i18n glossary | **L** | WS-04, MM ✓ | [15](15-warning-sign-detection-overview.md), [16](16-ctb-warning-sign-registry.md) | Player config + reference labels |
| 7 | WS-07 | Dirty wiring + acceptance / dogfood checklist | M | WS-03–06 | [17](17-detection-curve-geometry.md)–[20](20-detection-proximity-crossnet.md) | Checklist green |

---

### WS-01 — Types, rules, catalog exception

**Outcome:** Serializable warning-sign model; generation gate = **any** non-disabled CTB binding.

- `TrafficSignGroup`, `TrafficSignAnchorKind`, `CtbWarningSignCode` enum per [16](16-ctb-warning-sign-registry.md) table (**no synthetic** `a/b` on single plates).
- `ADRTrafficSignMarkerData` (locked name): group, code, distances start/end, anchor, optional `detectorRevision`.
- `AdrAggregateMarkerSlot` **v2**: `signCode`, `conditionEndChainMeter` (or sentinel = start), existing chain/lateral/anchor fields.
- `ADRNameAggregateMarkerRules`: `warningSignBindings` (code → `Hash128` or disabled); **no** `warningSignsEnabled`.
- WarningSign in `AdrAggregateMarkerKindSettingsSystem`: catalog max **3 × N**; stored name regex `^\[{int}\]`; parse → `CtbWarningSignCode`.
- **No factory catalog seed** (doc [14](14-named-model-presets-up-to-20.md) exception): `EnsureCatalog(WarningSign)` leaves list **empty** on new city / migrate — **no** `CreateFactoryPreset` unlike Mileage / RoadEntrance; **no** rules fallback to first preset; **`CreateFactorySeed()`** only when player **Add** row.
- Version bumps / register components like other ADR marker types.

### WS-02 — Detector utilities (no full generator yet)

**Outcome:** Stateless helpers return **raw candidates** `(signCode, anchor, conditionChainMeter, conditionEndChainMeter, travel context)` per oriented member walk.

| Util (suggested name) | Doc | Codes (superficial) |
|------------------------|-----|---------------------|
| `AdrTrafficSignCurveUtil` | [17](17-detection-curve-geometry.md) | A-1a/b … A-5a/b; span merge; EdgeCurve anchors |
| `AdrTrafficSignNodeUtil` | [18](18-detection-intersection-topology.md) | A-6, A-7a/b, A-8, A-9, A-12, A-13a/b; roads-only + two-way gates |
| `AdrTrafficSignProfileUtil` | [19](19-detection-profile-elevation.md) | A-20a/b, A-21a–c (± d/e Later), A-22, A-25, A-42a/b/c |
| `AdrTrafficSignProximityUtil` | [20](20-detection-proximity-crossnet.md) | A-32b, A-33a/b, A-14, A-16, A-39, A-40; scan window + vehicle-type gates |

- Wire constants from [23](23-warning-sign-verified-backend-apis.md) where cited (speed m/s, `Gate`, `Crosswalk`, lane/track flags).
- Reuse [`AdrNetKindUtil`](../../../BelzontAdr/Utils/AdrNetKind.cs), chain/junction helpers from road entrance / mileage stack.
- Unit tests or dev-only logging acceptable for util smoke; world entities optional.

### WS-03 — Warning sign generator + post-process

**Outcome:** `CollectDesiredSlots` for `WarningSign` matches [15](15-warning-sign-detection-overview.md) pipeline.

- Gate: `HasHighwayRoute` + ≥1 CTB code enabled in bindings map.
- Walk oriented aggregate chain; invoke WS-02 utils → merge raw list.
- Advisory: `idealChainMeterSign` = condition − (`globalDefaultMeters` × speed scale); per-code overrides from [16](16-ctb-warning-sign-registry.md); `speedRef` / `speedDesignMax` from [23](23-warning-sign-verified-backend-apis.md).
- **Precedence** pass: semantic duplicates only ([16](16-ctb-warning-sign-registry.md) rank table).
- **Spacing redistribution**: ≥ **100 m** along chain; recompute `distanceToConditionMeters` / `distanceToConditionEndMeters`; map to `(edge, curvePos)`.
- Lateral: drive-side shoulder (same convention as road entrance unless doc 17 optional second lateral deferred).
- Emit slots with `signCode`; lookup `Hash128` from bindings (skip disabled).
- Terminal overflow / backward-push behavior per [16](16-ctb-warning-sign-registry.md) (log + clamp; spacing discard last resort).

### WS-04 — Reconcile integration

**Outcome:** Generated WarningSign markers match desired slots; metadata stamped.

- Register generator on existing `AdrAggregateMarkerReconcileSystem` registry.
- Spawn path: `KindDefaults` from matched preset + **`ADRTrafficSignMarkerData`** fill ([21](21-warning-sign-we-integration.md)).
- Stable slot matching includes `signCode` + placed chain meter + lateral (+ anchor entity as needed).
- Disable all codes / clear highway → destroy **WarningSign** generated only.
- PSL / WE refresh after component writes (coordinate with WS-05 groups).

### WS-05 — Write Everywhere

**Outcome:** Formulae return safe defaults without component; live values on generated signs.

- New `AdrTrafficSignMarkerWEFn` (or equivalent): group, code, distances, extent helper, anchor kind ([21](21-warning-sign-we-integration.md)).
- Register PSL update groups (`detectorRevision`, attach, membership family).
- Optional in-repo `wedefault.xml` child + dogfood `mustDraw` when `signCode > 0`.
- **No** CTB semantics on `ADRHighwayMarkerData`.

### WS-06 — Player UX + i18n

**Outcome:** Configure per-highway CTB map and global WarningSign presets with reference labels.

- Regional WarningSign card: **Setup with first**, **Remove all**, **Advanced** ([15](15-warning-sign-detection-overview.md)).
- `TrafficSignReferenceSystem` setting (CTB / MUTCD / Vienna): format preset labels from `[int]` + reference table ([16](16-ctb-warning-sign-registry.md)).
- Highway SIP / grouping: per-code preset dropdown filtered by `[{signCode}]` prefix or disable.
- Glossary keys `K45::ADR.vuio[glossary.ctbWarning.{enumName}]` + UI chrome via **`kcs2m_i18n_*`** only.
- Frontend binders in `_Frontends/` as needed; backend list DTOs return stored name + optional formatted label.

### WS-07 — Dirty wiring + dogfood

**Outcome:** Acceptance rows from detector docs exercised on real aggregates.

- Expand dirty sources: CTB map, catalog, member geometry, composition/elevation, proximity window invalidates ([15](15-warning-sign-detection-overview.md)).
- Dogfood matrix (superficial): one smoke per detector family **17–20**; precedence spot-check (A-12 vs A-6); spacing clamp on short chain; rail/tram node (A-40 / A-16 vs A-6).
- Document known false positives / tuning backlog; bump `detectorRevision` when constants change.
- Build verify via **`kcs2m_build_verify`** after product changes.

---

## Doc ↔ task map (16–23)

| Doc | Role in implementation | Tasks |
|-----|------------------------|-------|
| [16](16-ctb-warning-sign-registry.md) | Enum, precedence, advisory, spacing, preset naming, reference display | WS-01, WS-03, WS-06 |
| [17](17-detection-curve-geometry.md) | Curve / winding / S-curve heuristics | WS-02, WS-07 |
| [18](18-detection-intersection-topology.md) | Junction topology + gates | WS-02, WS-07 |
| [19](19-detection-profile-elevation.md) | Grade, width, bridge, two-way, median | WS-02, WS-07 |
| [20](20-detection-proximity-crossnet.md) | LC, tram, signals, school, crosswalk | WS-02, WS-07 |
| [21](21-warning-sign-we-integration.md) | Component vs highway marker; formulae | WS-04, WS-05 |
| [22](22-warning-sign-research-index.md) | PR-WS index (**closed**) | — (reference only) |
| [23](23-warning-sign-verified-backend-apis.md) | Locked backend facts for utils | WS-02, WS-03 |

---

## Acceptance checklist (product — future)

- [ ] Highway aggregate + ≥1 CTB code bound → upstream warning signs along chain
- [ ] `ADRTrafficSignMarkerData` on generated WarningSign only; mileage / entrance / manual unchanged
- [ ] Precedence removes semantic dupes; **100 m** redistribution without spacing discard (except documented chain-too-short edge case)
- [ ] Per-highway map: each shipped code disabled or bound to `[int]`-prefixed preset
- [ ] UI shows reference label (CTB default) while stored name keeps `[enum int]` prefix
- [ ] WE formulae return code + distances; optional in-repo layout visible in dev smoke
- [ ] Roads-only + two-way gates per [16](16-ctb-warning-sign-registry.md) / [18](18-detection-intersection-topology.md)
- [ ] Rail/tram nodes emit A-39 / A-40 / A-16 instead of A-6 family when applicable
- [ ] Dirty edits (geometry, bindings, catalog) refresh markers coherently
- [ ] i18n full locale coverage for **new** keys introduced in WS-06
- [ ] All WS-01…WS-07 completed per sprint plan above

## Later (not this epic)

- City-wide non-aggregate warning signs; série B/C on `TrafficSignGroup`
- A-32a pedestrian area; A-21d/e widening detectors ([19](19-detection-profile-elevation.md))
- Player-editable advisory tables in regional settings
- Community WE pack documentation ([21](21-warning-sign-we-integration.md) Later consumers)