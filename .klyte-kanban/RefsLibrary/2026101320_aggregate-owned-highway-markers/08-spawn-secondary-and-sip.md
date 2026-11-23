# Spawn, Secondary / Owner, and SIP gate (PR-03 / PR-05 / PR-06)

*Pack: [00-README](00-README.md) · Closes gaps in [02](02-ownership-and-nonselect.md) and [04](04-coexistence-and-we.md)*

## Summary

Reuse placeable prefab **`K45_ADR_HighwayMarker`**. Stamp **`Secondary` + `Owner(member edge)`** for vanilla secondary parity; logical ADR owner stays on **`ADRNameAggregateOwnedMarker`**. Gate **`RoadMark` SIP** with a one-condition check. DefaultTool does **not** set `IgnoreSecondary` — v1 accepts SIP gate as sufficient for “no RoadMark UX”.

## PR-03 — Minimum spawn recipe

### Placeable baseline

| Piece | Evidence |
|-------|----------|
| Prefab | `StaticObjectPrefab` `K45_ADR_HighwayMarker` under `BelzontAdr/Prefabs/.Content/…` |
| Prefab components | `ADRRoadMarkerObject`, `StandingObject`, `PlaceableObject`, `AttachedObject`, `NetObject` (`m_RequireRoad`, `m_Attached: false`) |
| Archetype extras | `ADRRoadMarkerObject.GetArchetypeComponents` → `ADRHighwayMarkerData` + dirty |
| Tool create | `GenerateObjectsSystem.CreateObject`: `PrefabRef`, `Transform`, optional `Owner`, `Attached` when attach flags |
| WE bind | Prefab name → `K45_ADR_HighwayMarker.wedefault.xml` via WE prefab-template filter (`PrefabRef` + `Transform`) |

### Procedural create (reconciler)

1. `CreateEntity` from `ObjectData.m_Archetype` of `K45_ADR_HighwayMarker` (same pattern as `SecondaryObjectSystem`).
2. Set `PrefabRef` to that prefab.
3. Set `Transform` (world pose **including facing** — see [07](07-lane-pose-and-width-apis.md) / [10](10-we-facing-and-density.md)).
4. Set `Attached { m_Parent = member edge, m_CurvePosition = t }` (required for WE sibling formulas). **`AdrAttachPositionOverrides`** rebuilds `AttachPositionSystem.m_UpdateQuery` to `Exclude<ADRNameAggregateOwnedMarker>` so owned markers are not snapped to placeable road rules.
5. Initialize `ADRHighwayMarkerData` (`Initialized`, `displayInformation` = CUSTOM_N from kind settings, numeric params); refresh PSL registration after writes.
6. Add **`Secondary`** + **`Owner(member edge)`**.
7. Add **`ADRNameAggregateOwnedMarker`** (aggregate + slot + edge + curve t); append `ADRNameAggregateMarker` buffer on aggregate.
8. **Do not** register into edge `SubObject` as source of truth (ADR buffer owns lifecycle).
9. WE resolve: owned edge/curve first, else `Attached` (manuals).

**Recommendation:** reuse the placeable prefab (shared WE name/layout). Do **not** invent a second prefab for v1.

## PR-05 — Secondary / Owner / raycast

| Fact | Detail |
|------|--------|
| `Game.Objects.Secondary` | Empty tag (`IEmptySerializable`) |
| Vanilla create set | `SecondaryObjectSystem`: `ComponentTypeSet(Secondary, Owner)` then `Owner(owner)` = **net edge** |
| Raycast skip | `RaycastJobs`: skip if `(flags & IgnoreSecondary) != 0` **and** entity has `Secondary` |
| Who sets `IgnoreSecondary` | **ObjectTool**, **NetTool** — yes. **`ToolBaseSystem` clears** it. **`DefaultTool` does not set** it |
| Editor | `InspectorPanelSystem` skips entities with `Secondary` |

### Locked product choices

- **`Owner.m_Owner` → member net edge** (vanilla Secondary parity). Aggregate link = `ADRNameAggregateOwnedMarker.m_Aggregate` only.
- **v1 acceptance:** SIP owned-marker gate + object-tool ignore is enough. DefaultTool may still raycast the mesh; **no RoadMark UX**. Note residual pick feel in MK-09 smoke only if needed — **no Harmony invent in docs**.

## PR-06 — SIP `RoadMark` path

[`AdrSelectionInfoPanelSystem.GetEntityOptions`](../../../BelzontAdr/Systems/AdrSelectionInfoPanelSystem.cs):

```csharp
if (EntityManager.HasComponent<ADRHighwayMarkerData>(e))
{
    resultList.Add(new() { type = AdrEntityType.RoadMark });
}
```

**Product gate (MK-05):**

```csharp
if (EntityManager.HasComponent<ADRHighwayMarkerData>(e)
    && !EntityManager.HasComponent<ADRNameAggregateOwnedMarker>(e))
```

No other ADR entity types need this ownership check for RoadMark today.

## Status

**PR-03 / PR-05 / PR-06 closed** for MK-04/MK-05 design. Residual: DefaultTool mesh hit is acceptance smoke, not a research blocker.
