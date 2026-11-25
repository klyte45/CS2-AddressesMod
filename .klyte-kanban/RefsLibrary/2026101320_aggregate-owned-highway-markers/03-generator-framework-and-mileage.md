# Generator framework and mileage algorithm

*Pack: [00-README](00-README.md) · Numbering helpers: [`AdrRoadAddressNumbering`](../../../BelzontAdr/Utils/AdrRoadAddressNumbering.cs) · Research: [07](07-lane-pose-and-width-apis.md), [09](09-settings-units-and-addresses-tab.md), [10](10-we-facing-and-density.md) · Preset catalog v2: [14](14-named-model-presets-up-to-20.md)*

## Kind-pluggable foundation

| Piece | Role |
|-------|------|
| `AdrAggregateMarkerKind` | `Mileage = 0`, `RoadEntrance = 1`; **`WarningSign` planned** (WS — [15](15-warning-sign-detection-overview.md)); further values reserved |
| Kind **settings host** | **Shipped:** `AdrAggregateMarkerKindSettingsSystem` v3 — **1–20** named presets/kind per `AdrAggregateMarkerKind`, `Hash128` ids — [09](09-settings-units-and-addresses-tab.md), [14](14-named-model-presets-up-to-20.md) |
| `IAdrAggregateMarkerGenerator` (or strategy table) | `CollectDesiredSlots(aggregate) → slots`; `ApplyVisualDefaults(marker, slot)` via settings host |
| `AdrAggregateMarkerReconcileSystem` | Dirty-driven create / move / destroy to match desired slots vs `ADRNameAggregateMarker` buffer |

Product registers **mileage** + **road entrance** generators ([13](13-road-entrance-markers-design-and-roadmap.md)). **WarningSign** (future) adds [`AdrAggregateMarkerWarningSignGenerator`](15-warning-sign-detection-overview.md) + **`ADRTrafficSignMarkerData`** on spawned entities — **not** [`ADRHighwayMarkerData`](../../../BelzontAdr/Components/ADRHighwayMarkerData.cs) for CTB semantics ([21](21-warning-sign-we-integration.md)). Adding another kind = new strategy + rules/settings fields; ownership unchanged.

### Kind settings persistence (verified — was research gap)

- **Host:** new thin `IDefaultSerializable` system — **not** `AdrModData`, not highway registry CRUD.
- **v1 fields:** `displayInformation` (CUSTOM_N) + `numericCustomParam1` / `2`.
- **Prefab:** hard-code `K45_ADR_HighwayMarker` in spawn; no settings prefab picker in v1.
- Full audit + Addresses binder: [09](09-settings-units-and-addresses-tab.md).

## Authored rules on aggregate — `ADRNameAggregateMarkerRules`

Always present with defaults (same discipline as `EnsureHighwayData`).

| Field | Type / default | Notes |
|-------|----------------|-------|
| `mileageEnabled` | `bool` / **false** | Opt-in; assigning highway alone does not flood markers |
| `mileageIntervalMeters` | `int` / **1000** | Internal storage |
| `mileageIntervalUnitOverride` | enum: FollowGame / ForceKm / ForceMi | Used in reconcile + future UI; **no v1 UI** (UI always FollowGame) |
| `roadEntranceEnabled` | `bool` / **false** | Road entrance generator — [13](13-road-entrance-markers-design-and-roadmap.md) |
| `mileageModelId` | `Hash128` | Per-highway preset pick — **shipped** [14](14-named-model-presets-up-to-20.md) |
| `roadEntranceModelId` | `Hash128` | Replaces v1 `roadEntranceModelSlot` on migrate |
| (reserved) | versioned | Future kinds; optional hidden-slot hooks |

Highway identity stays on `ADRNameAggregateHighwayData`. Mileage generator runs only when `HasHighwayRoute` **and** `mileageEnabled` (and valid `mileageModelId` after doc 14).

### Interval authoring (product v1 UI)

- Steps: **integers or halves** only in display units (e.g. 1, 1.5, 2).
- Display/edit: **global game** distance units (km or mi).
- Convert to meters for storage using game (or override) unit.
- Per-aggregate override field exists for generation math even when UI ignores it.

### Game unit APIs (verified — was research gap)

Reuse [`AdrRoadAddressNumbering`](../../../BelzontAdr/Utils/AdrRoadAddressNumbering.cs): `IsFreedomUnitSystem()`, `HalfKilometerMeters`, `HalfMileMeters`, mileage format helpers. VUIO: `loc.unitSettings.unitSystem`. Details: [09](09-settings-units-and-addresses-tab.md).

## Mileage placement algorithm (v1)

1. Walk `ADRNameAggregateElement` in order; use [`AdrRoadAddressNumbering`](../../../BelzontAdr/Utils/AdrRoadAddressNumbering.cs) (`TryGetDistanceAlongAdr` / `HighwayNumberingContext`) — honor `mileageOverrideMeters` + `reverseCounting` + orientation ref.
2. Emit target chain-meters: **0**, then `interval`, `2×interval`, … while ≤ chain length (**locked:** always include chain start).
3. Map each target → `(edge, curvePos)` on the member walk.
4. For each target, expand **lateral** instances by **role** ([07](07-lane-pose-and-width-apis.md)) → slots with stable ids `(kind, meters, lateralRole)`.
5. Spawn/reuse marker entities; apply kind settings (**CUSTOM_N** + two ints); set `Attached`, owned-marker, `Secondary` + `Owner(edge)`; set `Transform` facing per role; update buffer.
6. Destroy orphans; move `Attached` / `Transform` when edge/curve drifts.

Dirty sources: membership / maintenance, highway data writes, marker-rules writes, kind-settings writes, member edge geometry updates.

## Lateral / dual carriageway pose

Product roles and Game APIs: **[07-lane-pose-and-width-apis.md](07-lane-pose-and-width-apis.md)**.

| Role | When |
|------|------|
| **Left** / **Right** | Always when emitting shoulders: `Road` + `LeftLimit`/`RightLimit`, else half-width + 1 m |
| **MedianLeft** / **MedianRight** | **Two-way + median only**; **2 m** apart; each faces a carriageway |
| One-way | Left + Right only; no median pair; non-driven side **Y+180°**; median treatment aligns with shoulders |

| Cross-section | Count |
|---------------|-------|
| Fallback / one-way / two-way no median | **2** (Left, Right) |
| Two-way + median + limits | **4** (Left, Right, MedianLeft, MedianRight) |

### Dual markers vs WE facing (verified — was research gap)

Facing = **`Transform` rotation per role**. No per-side `displayInformation` / numeric variants. WE layout Y=270 relative to object. Defaults stamp **CUSTOM_N** from kind settings — [10](10-we-facing-and-density.md).

## Reconcile sketch

```text
On dirty(aggregate):
  desired = ∪ generators.CollectDesiredSlots(aggregate)   // mileage only in v1
  actual  = buffer ADRNameAggregateMarker
  match by stable slot id (kind + meters + lateralRole)
  missing → spawn + buffer add
  extra   → destroy entity + buffer remove
  moved   → update Attached (edge, curvePos) + Transform
```
