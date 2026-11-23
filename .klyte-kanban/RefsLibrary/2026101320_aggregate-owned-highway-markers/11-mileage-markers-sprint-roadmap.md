# Aggregate-owned mileage markers — single-sprint roadmap & Kanban catalog

*Added: 2026-11-23 · Design: [02](02-ownership-and-nonselect.md)–[04](04-coexistence-and-we.md) · Change map: [05](05-change-map-and-mk-catalog.md) · Research: [07](07-lane-pose-and-width-apis.md)–[10](10-we-facing-and-density.md) · Non-goals: [01](01-non-goals.md) · PR status: [06](06-pending-research.md)*

## Goal

Ship **opt-in generated mileage markers** owned by ADR name-aggregates that have a highway route: kind-pluggable foundation, reconcile lifecycle, lateral pose, WE display, SIP/Road Grouping enable+interval, and Addresses per-kind defaults tab — **all in one coding sprint**.

This catalog is for a **future** coding sprint. Create Kanban board tasks via MCP **only when explicitly requested**.

## Prerequisites

| Depends on | Why |
|------------|-----|
| Highway reattach (HW-* delivered) | `ADRNameAggregateHighwayData` + WE resolve from aggregate |
| ADR membership + maintenance | Aggregate host; remap dirty sources |
| Placeable `K45_ADR_HighwayMarker` + WE integration | Spawn/WE layout family |
| Research PR-01…PR-10 | **Closed** — [06](06-pending-research.md) / [07](07-lane-pose-and-width-apis.md)–[10](10-we-facing-and-density.md) |

Do **not** start MK-* before ADR aggregates + highway data exist; generated markers have nowhere to attach.

## Scope

| In | Out |
|----|-----|
| `AdrAggregateMarkerKind`, buffer, owned-marker, marker-rules | Non-mileage generators (exits, rail, …) — foundation only |
| Kind settings host (`IDefaultSerializable`: layout N + two ints) | Prefab picker / second prefab for generated markers |
| Reconcile + mileage generator (chain 0 + intervals; lateral roles) | Per-instance picker / hide tool |
| Spawn: placeable prefab + `Attached` + `Secondary` + `Owner(edge)` | Edge `SubObject` as source of truth |
| SIP gate: no `RoadMark` when owned-marker | Editing generated markers in marker SIP / object tool |
| WE resolve prefer owned-aggregate; CUSTOM_N stamp | Parallel TMP / non-WE label system |
| SIP + Road Grouping: enable + interval (½ steps, game units) | Per-aggregate km/mi override **UI** (field serializes only) |
| Addresses **root** tab for per-kind defaults | Retiring manual placeable markers |
| Dirty wiring + MK-09 dogfood | Board creation until user asks; numeric density caps |

## Recommended epic / sprint

| Field | Value |
|-------|--------|
| Epic label | **ADR aggregate mileage markers** |
| Epic slug | `adr-agg-markers` (≤15 chars for board) |
| Sprint plan | **Single sprint** — MK-01…MK-09 end-to-end |
| Effort band | Sized like HW reattach (one sprint); MK-03/MK-04 are the L spikes |
| Board IDs | **0099–0107** (backlog `N`, epic `adr-agg-markers`; sprint **not** started) |

## Task catalog

| Order | ID | Board | Title | Size | Depends | Outcome |
|-------|-----|-------|-------|------|---------|---------|
| 1 | MK-01 | **0099** | Components + kind settings host + aggregate lifecycle | M | prereqs | Types serialize; empty marker buffer + default rules; settings host skeleton |
| 2 | MK-02 | **0100** | Reconcile skeleton + generator registry | M | MK-01 / 0099 | Dirty path runs; no-op until mileage registered |
| 3 | MK-03 | **0101** | Mileage generator: chain distance + lateral roles | L | MK-02 / 0100 | Desired slots = algorithm (up to 4/chain-meter) |
| 4 | MK-04 | **0102** | Spawn / despawn / pose (`Attached`, Secondary+Owner, CUSTOM_N) | L | MK-03 / 0101 | Markers appear in world with facing |
| 5 | MK-05 | **0103** | Non-select + SIP / object-tool gates | M | MK-04 / 0102 | No `RoadMark` on generated |
| 6 | MK-06 | **0104** | WE resolve prefer ownership + formula smoke | M | MK-04 / 0102 | Route/mileage text from aggregate |
| 7 | MK-07 | **0105** | SIP + Road Grouping enable/interval; Addresses kind tab; i18n | M | MK-01 / 0099 | Player can opt in + edit kind defaults |
| 8 | MK-08 | **0106** | Dirty wiring (membership / highway / rules / geometry / kind settings) | M | MK-02 / 0100 | Edits refresh markers |
| 9 | MK-09 | **0107** | Acceptance / dogfood checklist | S | MK-05…MK-08 / 0103–0106 | Checklist green |

```text
prereqs (HW + membership + research)
    │
    ▼
MK-01 ──► MK-02 ──► MK-03 ──► MK-04
              │                │
              │                ├──► MK-05
              │                └──► MK-06
              └──► MK-08
MK-07 (after MK-01 setters; parallel with MK-02…MK-06 OK)
         └──► MK-09
```

---

### MK-01 — Components + kind settings + lifecycle

**Outcome:** Serializable ownership model and settings host exist; aggregates ensure/teardown cleanly.

- Add `AdrAggregateMarkerKind` (`Mileage = 0`, reserved values documented).
- Add `ADRNameAggregateMarker` buffer: `m_Marker`, `kind`, stable `slot` (kind + target chain-meters + `lateralRole`).
- Add `ADRNameAggregateOwnedMarker`: `m_Aggregate`, `kind`, `slot`.
- Add `ADRNameAggregateMarkerRules`: `mileageEnabled` (default false), `mileageIntervalMeters` (default 1000), `mileageIntervalUnitOverride` (FollowGame / ForceKm / ForceMi); versioned reserve for future exclusion hooks — **no hide behavior**.
- `EnsureMarkerRules` + empty marker buffer on `CreateAggregate` (sibling of `EnsureHighwayData`); maintenance backfill.
- `DestroyAggregate`: destroy all buffered generated markers, clear buffer, then destroy entity.
- New thin **`IDefaultSerializable`** system for per-kind defaults: CUSTOM layout **N** + two ints; **not** `AdrModData`; **not** overload `AdrHighwayRoutesSystem` — [09](09-settings-units-and-addresses-tab.md).
- Prefab identity for spawn remains hard-coded later in MK-04 (`K45_ADR_HighwayMarker`).
- Register components / serialize like other ADR types.

### MK-02 — Reconcile skeleton + generator registry

**Outcome:** Dirty-driven reconcile loop exists; registry can host generators; mileage not yet registered (or registered as no-op until MK-03).

- Add `AdrAggregateMarkerReconcileSystem` (or equivalent).
- Strategy interface / table: `CollectDesiredSlots`, `ApplyVisualDefaults`.
- Match buffer vs desired by **stable slot id**; hooks for spawn/move/destroy (bodies filled in MK-03/MK-04).
- Clear `highwayDataId` or `mileageEnabled=false` → destroy `Mileage` siblings only; never touch manual markers.
- Wire enough dirty entry that MK-08 can expand; membership teardown already destroys via MK-01.

### MK-03 — Mileage generator (distance + lateral)

**Outcome:** Desired slot list matches locked algorithm; no world entities required yet (or dry-run logging OK).

- Gate: `HasHighwayRoute` **and** `mileageEnabled`.
- Walk `ADRNameAggregateElement`; use `AdrRoadAddressNumbering` / `HighwayNumberingContext` (override + reverse + orientation).
- Emit chain meters: **0**, then `interval`, `2×interval`, … while ≤ chain length.
- Map meters → `(edge, curvePos)`.
- Expand laterals per [07](07-lane-pose-and-width-apis.md):
  - **Left** / **Right**: `LaneFlags.Road` + `LeftLimit`/`RightLimit`, else `±(m_Width/2 + 1)`.
  - **MedianLeft** / **MedianRight**: two-way + `NetAreaFlags.Median` only; **2 m** apart.
  - One-way: Left+Right only; non-driven side facing note for MK-04 (**Y+180°**).
- Interval unit: convert using game unit or serialized override (override UI not in this sprint).
- Spike residual only if needed: exact median area position math.

### MK-04 — Spawn / despawn / pose

**Outcome:** Generated markers visible in-world, posed and stamped for WE.

- Create from `K45_ADR_HighwayMarker` archetype (`ObjectData.m_Archetype`); set `PrefabRef`, `Transform` (pose + **per-role facing**), `Attached` (edge + t).
- Add `Secondary` + `Owner(member edge)` + `ADRNameAggregateOwnedMarker`; append aggregate buffer — [08](08-spawn-secondary-and-sip.md).
- Stamp `ADRHighwayMarkerData`: `Initialized`, CUSTOM_N + ints from kind settings; refresh WE/PSL registration after writes.
- **Do not** register into edge `SubObject` as SoT.
- Reconcile: create missing, destroy extras, update `Attached`/`Transform` on move.
- Facing: Transform only; same CUSTOM_N for all roles — [10](10-we-facing-and-density.md).

### MK-05 — Non-select + SIP / tool gates

**Outcome:** Generated markers never show Addresses `RoadMark` options.

- In `AdrSelectionInfoPanelSystem.GetEntityOptions`: require `ADRHighwayMarkerData` **and** `!ADRNameAggregateOwnedMarker` for `RoadMark`.
- Confirm object tool does not treat generated as player placeables (`IgnoreSecondary` helps).
- No picker / hide UI (non-goal).
- DefaultTool residual mesh hit: note for MK-09 smoke only — no Harmony invent.

### MK-06 — WE resolve + formula smoke

**Outcome:** Generated markers show route/mileage/direction from owning aggregate.

- Extend `AdrHighwayMarkerWEFn.TryResolveAdrHighwayFromMarker`: if owned-marker → highway from `m_Aggregate`; still need `Attached` for curve/mileage-at-marker; fallback Attached→edge→ADR path for manuals.
- Keep formula API surface stable; update `RoadMarkerInfoBridge` to same resolve.
- Smoke: enable mileage on a highway ADR aggregate; confirm WE text (CUSTOM_N layout).
- Without WE: inert props acceptable (document dependency).

### MK-07 — UX: enable/interval + kind defaults tab + i18n

**Outcome:** Players can opt in from SIP/tool and edit global kind defaults.

- **SIP + Road Grouping** (ADR highway block / `HighwayAggregateSettings` sibling): `mileageEnabled` + interval (integer or **half** steps in **global game** km/mi); store meters via `AdrRoadAddressNumbering` helpers — [09](09-settings-units-and-addresses-tab.md).
- Per-aggregate unit override: serialize/read in backend; **no UI**.
- **Addresses root tab** (new): mileage kind row — layout N + two ints; dedicated binder (not MultiUI tool state; not highway registry).
- Writes dirty reconcile (ties to MK-08).
- i18n via **`kcs2m_i18n_*`** only (no hand-edit locale CSV).

### MK-08 — Dirty wiring

**Outcome:** Marker set stays coherent under edits and net churn.

- Dirty reconcile from: membership add/remove/reorder/remap (`AdrNameAggregateMembershipSystem` / `AdrNameAggregateMaintenanceSystem`), highway data writes, marker-rules writes, kind-settings writes, member edge geometry updates.
- Clearing highway or disabling mileage removes generated `Mileage` only.
- Manual markers never destroyed by reconcile.

### MK-09 — Acceptance / dogfood

**Outcome:** Checklist below green in the **same** sprint.

- Opt-in + interval smoke; optional dense-interval note (no hard density fail gate) — [10](10-we-facing-and-density.md).
- Optional: DefaultTool mesh-hit feel; live highway vs street limit-lane sampling — residual only.

---

## Acceptance checklist

- [ ] ADR highway aggregate + **mileage enabled** → markers along chain at interval (**including distance 0**)
- [ ] Lateral: Left/Right via limits (or half-width+1 m); MedianLeft/MedianRight (2 m) on two-way+median; one-way = shoulders only
- [ ] WE shows route/mileage from aggregate highway data (CUSTOM_N from kind settings)
- [ ] SIP: generated markers are **not** `RoadMark`; manual markers still are
- [ ] Manual markers remain placeable/editable; untouched by reconcile
- [ ] Disabling mileage or clearing highway removes **generated** only
- [ ] Membership remap / edge replace keeps generated markers coherent
- [ ] Per-kind defaults editable in Addresses root tab; applied on spawn/reconcile
- [ ] SIP + Road Grouping expose enable + interval; edits consistent
- [ ] Per-aggregate unit override serializes (no UI) and affects generation when set
- [ ] No generated-marker picker/hide UI; slot ids stable (`lateralRole`)
- [ ] Destroying ADR aggregate destroys its generated markers
- [ ] Foundation allows a second `AdrAggregateMarkerKind` without ownership redesign
- [ ] i18n via `kcs2m_i18n_*` only
- [ ] Dense-interval smoke noted (no numeric cap fail gate)
- [ ] All MK-01…MK-09 completed in the **same** sprint

## Later (not this epic)

- Exit / junction / rail generators ([01](01-non-goals.md))
- Per-instance picker / hide ([01](01-non-goals.md))
- Per-aggregate km/mi override UI
- Prefab picker / generated-only prefab variant
- Numeric citywide density caps
- Highway shields on world name labels (aggregation pack [17](../2026090907_custom-road-name-aggregation/17-label-extensions-text-images-look.md))
