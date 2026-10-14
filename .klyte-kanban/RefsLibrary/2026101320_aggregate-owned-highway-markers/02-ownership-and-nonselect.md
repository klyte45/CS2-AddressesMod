# Ownership and non-select

*Pack: [00-README](00-README.md) · Related: membership [07](../2026090907_custom-road-name-aggregation/07-membership-maintenance-edge-cases.md) · Highway host [20](../2026090907_custom-road-name-aggregation/20-highway-reattach-on-adr-aggregates.md)*

## Goal

Generated markers are **siblings of the ADR name-aggregate**, analogous to how member edges appear in `ADRNameAggregateElement` / `ADRNameAggregated`, while staying **non-selectable as free-standing objects** (prefab road-prop behavior).

## Model

```text
ADR name-aggregate entity
  ├─ ADRNameAggregate
  ├─ ADRNameAggregateHighwayData
  ├─ ADRNameAggregateMarkerRules          (new)
  ├─ DynamicBuffer<ADRNameAggregateElement>   → edges
  └─ DynamicBuffer<ADRNameAggregateMarker>    → generated markers (new)

Generated marker entity
  ├─ ADRNameAggregateOwnedMarker          (new) → m_Aggregate, kind, slot
  ├─ Game.Objects.Attached                → m_Parent = member edge, m_CurvePosition
  ├─ Game.Objects.Secondary               (intended) — prefab-prop-like
  ├─ ADRHighwayMarkerData                 (visual / WE layout fields)
  └─ PrefabRef / Transform / …            (spawn archetype — see gaps)
```

| Side | Proposed type | Role |
|------|---------------|------|
| Aggregate → markers | `ADRNameAggregateMarker` (`IBufferElementData`) | `m_Marker`, `kind` (`AdrAggregateMarkerKind`), stable `slot` (e.g. kind + target chain-meters + lateral index) |
| Marker → aggregate | `ADRNameAggregateOwnedMarker` (`IComponentData`) | Logical owner; distinguishes generated from manual |
| Spatial | `Game.Objects.Attached` | Pose on member net edge |
| Non-select | `Game.Objects.Secondary` + owned-marker | Default tool like prefab-belonging props; exclude `RoadMark` SIP |

**Do not** put markers on vanilla `Aggregate` / `Aggregated`.

**Do not** use the vanilla edge `SubObject` buffer as source of truth for ADR marker membership — that couples teardown/rebuild to `SecondaryObjectSystem`. ADR buffer + owned-marker own lifecycle; `Attached` owns pose.

### Stable slots (for later exclusions)

`slot` must survive entity recreate across reconcile (not raw `Entity` ids). Suggested composite: `(kind, targetChainMeters, lateralIndex)` or a packed int. Future hide/exclusion sets key off `slot`; **v1 does not implement hide** — see [01-non-goals.md](01-non-goals.md).

## Vanilla analogy (shallow)

Known from prior kcs2m sampling (highway reattach / planning):

- `Game.Common.Owner` — child → parent entity
- `Game.Objects.SubObject` buffer — parent → children
- `Game.Objects.Secondary` — tag for secondary/net-owned objects
- `SecondaryObjectSystem` / `SubObjectSystem` — create/maintain net prefab sub-objects from `NetSubObjects`

ADR mirrors the **membership shape** (buffer + back-link) but keeps ownership on the **ADR aggregate**, not the edge prefab pipeline.

### Research gap — Secondary / Owner / raycast parity

| Field | Detail |
|-------|--------|
| **Unknown** | Exact component set and raycast/default-tool behavior for “prefab-belonging road props” on nets; whether generated markers also need `Owner` pointing at the **edge** (or aggregate) for pose/hidden/temp systems; whether `Secondary` alone is sufficient to avoid `RoadMark` pick |
| **Why it matters** | MK-04/MK-05 spawn and non-select gates; wrong archetype may break attach pose, temp tools, or still select as StaticObject |
| **Suggested next** | `kcs2m_backend_search` on `Game.Objects.Secondary`, `SecondaryObjectSystem` create paths, default-tool raycast filters for `Secondary`; compare components on a vanilla road sub-prop vs placeable `K45_ADR_HighwayMarker` |

## Lifecycle hooks

| Event | Behavior |
|-------|----------|
| `CreateAggregate` | `EnsureMarkerRules` + empty `ADRNameAggregateMarker` buffer (sibling of `EnsureHighwayData`) |
| `DestroyAggregate` | Destroy all buffered generated markers, clear buffer, then destroy aggregate |
| Membership remap / edge replace | Dirty marker reconcile (reattach or rebuild slots) — [`AdrNameAggregateMaintenanceSystem`](../../../BelzontAdr/Systems/AdrNameAggregateMaintenanceSystem.cs) family |
| Clear `highwayDataId` or disable mileage | Destroy all `Mileage` kind siblings; **leave manual markers alone** |
| Game deletes generated entity | Next reconcile recreates from desired slots |

## SIP / tool gates

- `AdrEntityType.RoadMark` / marker SIP: **only** if marker has `ADRHighwayMarkerData` **and** lacks `ADRNameAggregateOwnedMarker`.
- Object tool: do not treat generated markers as player-authored placeables.
- Default tool: parent road/net interaction (prefab-prop-like), not marker options.

### Research gap — ADR SIP classification path

| Field | Detail |
|-------|--------|
| **Unknown** | Exact branch in [`AdrSelectionInfoPanelSystem`](../../../BelzontAdr/Systems/AdrSelectionInfoPanelSystem.cs) that assigns `RoadMark` today; whether any other ADR entity types need ownership checks |
| **Why it matters** | MK-05 one-line gate vs broader audit |
| **Suggested next** | In-repo read of SIP entity-type resolution; grep `RoadMark` / `ADRHighwayMarkerData` |
