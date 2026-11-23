# Ownership and non-select

*Pack: [00-README](00-README.md) · Related: membership [07](../2026090907_custom-road-name-aggregation/07-membership-maintenance-edge-cases.md) · Highway host [20](../2026090907_custom-road-name-aggregation/20-highway-reattach-on-adr-aggregates.md) · Research: [08](08-spawn-secondary-and-sip.md)*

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
  ├─ Game.Objects.Secondary               + Game.Common.Owner → member edge
  ├─ ADRHighwayMarkerData                 (visual / WE layout fields)
  └─ PrefabRef / Transform / …            (K45_ADR_HighwayMarker archetype — see [08](08-spawn-secondary-and-sip.md))
```

| Side | Proposed type | Role |
|------|---------------|------|
| Aggregate → markers | `ADRNameAggregateMarker` (`IBufferElementData`) | `m_Marker`, `kind` (`AdrAggregateMarkerKind`), stable `slot` (kind + target chain-meters + **`lateralRole`**) |
| Marker → aggregate | `ADRNameAggregateOwnedMarker` (`IComponentData`) | Logical owner; distinguishes generated from manual |
| Spatial | `Game.Objects.Attached` | Pose on member net edge |
| Non-select | `Game.Objects.Secondary` + `Owner(edge)` + owned-marker SIP gate | Object/Net tool ignore Secondary; SIP skips RoadMark when owned |

**Do not** put markers on vanilla `Aggregate` / `Aggregated`.

**Do not** use the vanilla edge `SubObject` buffer as source of truth for ADR marker membership — that couples teardown/rebuild to `SecondaryObjectSystem`. ADR buffer + owned-marker own lifecycle; `Attached` owns pose.

### Stable slots (for later exclusions)

`slot` must survive entity recreate across reconcile (not raw `Entity` ids). Composite: `(kind, targetChainMeters, lateralRole)` where `lateralRole` ∈ {`Left`, `Right`, `MedianLeft`, `MedianRight`} (or packed 0..3). Future hide/exclusion sets key off `slot`; **v1 does not implement hide** — see [01-non-goals.md](01-non-goals.md). Lateral expansion: [07](07-lane-pose-and-width-apis.md).

## Vanilla analogy (verified)

- `Game.Common.Owner` — child → parent entity
- `Game.Objects.SubObject` buffer — parent → children (ADR does **not** use as SoT)
- `Game.Objects.Secondary` — empty tag for secondary/net-owned objects
- `SecondaryObjectSystem` create: `CreateEntity(archetype)` + **`Secondary` + `Owner`** with `Owner` = **net edge**
- Raycast: skip Secondary only when `RaycastFlags.IgnoreSecondary` is set (`ObjectTool` / `NetTool`); **`DefaultTool` does not set it**

ADR mirrors the **membership shape** (buffer + back-link) but keeps logical ownership on the **ADR aggregate**, not the edge prefab pipeline. Vanilla `Owner` still points at the **member edge** for Secondary parity.

### Secondary / Owner / raycast (verified — was research gap)

| Field | Detail |
|-------|--------|
| **Components** | Spawn with `Secondary` + `Owner(member edge)` alongside `Attached` and `ADRNameAggregateOwnedMarker` |
| **RoadMark SIP** | Owned-marker gate — not Secondary alone (see below) |
| **DefaultTool** | May still raycast Secondary meshes; v1 accepts **no RoadMark UX** via SIP gate ([08](08-spawn-secondary-and-sip.md)) |
| **Full recipe** | [08-spawn-secondary-and-sip.md](08-spawn-secondary-and-sip.md) |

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
- Object tool: do not treat generated markers as player-authored placeables (`IgnoreSecondary` already helps).
- Default tool: no RoadMark options on generated; residual mesh hit is MK-09 smoke only.

### ADR SIP classification path (verified — was research gap)

[`AdrSelectionInfoPanelSystem.GetEntityOptions`](../../../BelzontAdr/Systems/AdrSelectionInfoPanelSystem.cs) today:

```csharp
if (EntityManager.HasComponent<ADRHighwayMarkerData>(e))
    resultList.Add(… RoadMark …);
```

**MK-05 gate:** also require `!HasComponent<ADRNameAggregateOwnedMarker>(e)`. No other ADR entity types need this ownership check for RoadMark. Details: [08](08-spawn-secondary-and-sip.md).
