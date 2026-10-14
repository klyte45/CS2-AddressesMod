# Generator framework and mileage algorithm

*Pack: [00-README](00-README.md) · Numbering helpers: [`AdrRoadAddressNumbering`](../../../BelzontAdr/Utils/AdrRoadAddressNumbering.cs)*

## Kind-pluggable foundation

| Piece | Role |
|-------|------|
| `AdrAggregateMarkerKind` | Enum: `Mileage = 0`, reserved for later (`Exit`, …) |
| Kind **settings entity** | Per-kind defaults: WE custom layout index (N), two integer layout params, spawn prefab reference, other visual defaults |
| `IAdrAggregateMarkerGenerator` (or strategy table) | `CollectDesiredSlots(aggregate) → slots`; `ApplyVisualDefaults(marker, slot)` via settings entity |
| `AdrAggregateMarkerReconcileSystem` | Dirty-driven create / move / destroy to match desired slots vs `ADRNameAggregateMarker` buffer |

v1 registers **only** the mileage generator. Adding a kind = new strategy + rules/settings fields; ownership unchanged.

### Research gap — kind settings entity persistence

| Field | Detail |
|-------|--------|
| **Unknown** | Best ADR pattern for “settings entity per kind”: serialized singleton, buffer of structs on a mod settings entity, `AdrModData` blob, or ECS entity with `ISerializable` created at load — and how Addresses settings tab binds to it |
| **Why it matters** | MK-01/MK-07 storage + UI; wrong choice fights save/load and multiplayer assumptions |
| **Suggested next** | Audit existing ADR registry/settings hosts (`AdrHighwayRoutesSystem.HighwayData`, region register, `AdrModData`); pick one pattern and document in a follow-up research note |

## Authored rules on aggregate — `ADRNameAggregateMarkerRules`

Always present with defaults (same discipline as `EnsureHighwayData`).

| Field | Type / default | Notes |
|-------|----------------|-------|
| `mileageEnabled` | `bool` / **false** | Opt-in; assigning highway alone does not flood markers |
| `mileageIntervalMeters` | `int` / **1000** | Internal storage |
| `mileageIntervalUnitOverride` | enum: FollowGame / ForceKm / ForceMi | Used in reconcile + future UI; **no v1 UI** (UI always FollowGame) |
| (reserved) | versioned | Future kinds; optional hidden-slot hooks |

Highway identity stays on `ADRNameAggregateHighwayData`. Mileage generator runs only when `HasHighwayRoute` **and** `mileageEnabled`.

### Interval authoring (product v1 UI)

- Steps: **integers or halves** only in display units (e.g. 1, 1.5, 2).
- Display/edit: **global game** distance units (km or mi).
- Convert to meters for storage using game (or override) unit.
- Per-aggregate override field exists for generation math even when UI ignores it.

### Research gap — game unit APIs

| Field | Detail |
|-------|--------|
| **Unknown** | Canonical CS2/ADR API to read player km vs mi preference and conversion constants already used by address/mileage UI |
| **Why it matters** | MK-07 interval control must match house-number / mileage card units |
| **Suggested next** | Grep in-repo for mile/km unit helpers; `kcs2m` for game settings distance unit if needed |

## Mileage placement algorithm (v1)

1. Walk `ADRNameAggregateElement` in order; use [`AdrRoadAddressNumbering`](../../../BelzontAdr/Utils/AdrRoadAddressNumbering.cs) (`TryGetDistanceAlongAdr` / `HighwayNumberingContext`) — honor `mileageOverrideMeters` + `reverseCounting` + orientation ref.
2. Emit target chain-meters: **0**, then `interval`, `2×interval`, … while ≤ chain length (**locked:** always include chain start).
3. Map each target → `(edge, curvePos)` on the member walk.
4. For each target, expand **lateral** instances (see below) → slots with stable ids.
5. Spawn/reuse marker entities; apply kind settings (WE layout N + two ints); set `Attached`, owned-marker, `Secondary`; update buffer.
6. Destroy orphans; move `Attached` when edge/curve drifts.

Dirty sources: membership / maintenance, highway data writes, marker-rules writes, kind-settings writes, member edge geometry updates.

## Lateral / dual carriageway pose

| Priority | Placement |
|----------|-----------|
| Primary | **Both sides** when shoulder (or equivalent) lanes detectable on current edge prefab; **plus median** when a median lane is present |
| Fallback | No median **and** no shoulder lane: offset each side by **half net width + 1 m** from centerline → **two** markers per chain-meter slot |

### Research gap — shoulder / median / half-width detection

| Field | Detail |
|-------|--------|
| **Unknown** | How to detect shoulder vs median vs carriageway lanes on a net edge prefab (`NetLane` flags, `LaneFlags`, geometry buffers, `NetComposition`, etc.); reliable **half width** source for fallback; behavior on one-way / asymmetric / elevated nets |
| **Why it matters** | Core of MK-03 pose; wrong detection → markers in traffic lanes or wrong count |
| **Suggested next** | `kcs2m_backend_search` for median/shoulder lane flags / `NetSubObjects` roadside props; sample highway vs street prefabs; document API table before coding |

### Research gap — dual markers vs WE facing

| Field | Detail |
|-------|--------|
| **Unknown** | Whether left/right/median instances need distinct rotation / `displayInformation` / integer params so WE faces traffic correctly |
| **Why it matters** | Kind defaults may need per-lateral overrides, not one global layout only |
| **Suggested next** | Inspect placeable marker orientation relative to `Attached`; WE layout assumptions in `K45_ADR_HighwayMarker.wedefault.xml` |

## Reconcile sketch

```text
On dirty(aggregate):
  desired = ∪ generators.CollectDesiredSlots(aggregate)   // mileage only in v1
  actual  = buffer ADRNameAggregateMarker
  match by stable slot id
  missing → spawn + buffer add
  extra   → destroy entity + buffer remove
  moved   → update Attached (edge, curvePos) + transform
```
