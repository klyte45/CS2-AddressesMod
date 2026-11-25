# Write Everywhere integration — ADRTrafficSignMarkerData

*Overview: [15](15-warning-sign-detection-overview.md) · Registry: [16](16-ctb-warning-sign-registry.md) · WE patterns: [10](10-we-facing-and-density.md)*

## Goal

Expose **`ADRTrafficSignMarkerData`** to BelzontWE via **`[ModFormula]`** methods and PSL update groups. **Do not** store CTB semantics on [`ADRHighwayMarkerData`](../../../BelzontAdr/Components/ADRHighwayMarkerData.cs).

**Out of scope:** third-party WE **asset pack** layout guides (≤1 paragraph “Later consumers” at end).

## Separation of concerns

| Layer | Responsibility |
|-------|----------------|
| `ADRHighwayMarkerData` | Prop shell: `displayInformation` CUSTOM slots, numeric params, pylons — player/kind defaults |
| `KindDefaults` | Which prefab / CUSTOM_N layout family for generated marker |
| **`ADRTrafficSignMarkerData`** | Traffic sign **semantics:** group, CTB code, distance to condition **start/end**, anchor |
| [`AdrHighwayMarkerWEFn`](../../../BelzontAdr/WriteEverywhere/AdrHighwayMarkerWEFn.cs) | Highway route resolve from marker attach (unchanged for mileage/entrance) |

Generated **WarningSign** markers receive **both** `KindDefaults` stamp and **`ADRTrafficSignMarkerData`** when spawned by reconcile.

Manual markers: **no** `ADRTrafficSignMarkerData` — formulae return safe defaults (`None`, 0, empty).

---

## Formulae (sketch)

New static class e.g. `AdrTrafficSignMarkerWEFn` (or extend category beside highway marker):

| Method | Return | Source field |
|--------|--------|--------------|
| `GetTrafficSignGroup(Entity marker)` | int / enum | `ADRTrafficSignMarkerData.group` |
| `GetCtbWarningSignCode(Entity marker)` | int | `signCode` |
| `GetDistanceToConditionMeters(Entity marker)` | float | `distanceToConditionMeters` (**start**) |
| `GetDistanceToConditionEndMeters(Entity marker)` | float | `distanceToConditionEndMeters`; equals start when point condition |
| `GetConditionExtentMeters(Entity marker)` | float | `max(0, end - start)` helper (optional convenience) |
| `GetTrafficSignAnchorKind(Entity marker)` | int | `anchorKind` |

All require marker entity with component; else default.

### PSL update groups

Register group(s) alongside [`AdrUpdateGroups`](../../../BelzontAdr/WriteEverywhere/AdrHighwayMarkerWEFn.cs):

- Traffic sign metadata created/updated
- Member net / aggregate membership (same family as `AttachedParentNet`)
- `detectorRevision` bump invalidates frozen layouts per [10](10-we-facing-and-density.md) PSL pattern

---

## In-repo layout (optional)

Extend [`K45_ADR_HighwayMarker.wedefault.xml`](../../../BelzontAdr/WriteEverywhere/.Resources/layouts/PrefabDefaults/K45_ADR_HighwayMarker.wedefault.xml) with child mesh:

```xml
<!-- Doc-only sketch — implement in WS-05 -->
<mustDraw formulae="BelzontAdr.AdrTrafficSignMarkerWEFn;GetCtbWarningSignCode.&gt;0">1</mustDraw>
```

Text for distance via formula binding on CUSTOM slot or dedicated layout node — product choice at implement; doc requires **some** in-repo path for dogfood.

---

## Presets

Warning signs use **per-`CtbWarningSignCode`** `Hash128` from aggregate map ([15](15-warning-sign-detection-overview.md)); `KindDefaults` from matched catalog preset defines prop mesh. Catalog **`displayName`** is bound by **`[enum int]`** prefix ([16](16-ctb-warning-sign-registry.md)); CTB/MUTCD labels are **UI-only**. WE reads **`signCode` + start/end distances** from `ADRTrafficSignMarkerData`, not from preset name strings or `numericCustomParam1/2`.

---

## Coexistence

| Marker type | `ADRTrafficSignMarkerData` | Formulae |
|-------------|---------------------------|----------|
| Manual `K45_ADR_HighwayMarker` | Absent | Defaults |
| Mileage / RoadEntrance generated | Absent | Defaults |
| WarningSign generated | Present | Live values |

Owned-marker + `Secondary` unchanged ([02](02-ownership-and-nonselect.md)).

---

## Later consumers

After WS ships, community WE layouts **may** branch `mustDraw` / CUSTOM textures on `GetCtbWarningSignCode` — no ADR support commitment, no pack documentation in this repo.

---

## Acceptance (doc)

- [ ] Separation from `ADRHighwayMarkerData` explicit
- [ ] Formula list + PSL note
- [ ] Asset packs out of scope
- [ ] Manual vs generated table

## WS-05 outcome

Formulae compile; PSL refresh on marker spawn smoke; optional wedefault child visible when code &gt; 0 in dev layout.