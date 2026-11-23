# Coexistence with manual markers and Write Everywhere

*Pack: [00-README](00-README.md) · WE entry: [`AdrHighwayMarkerWEFn`](../../../BelzontAdr/WriteEverywhere/AdrHighwayMarkerWEFn.cs) · Non-goals: [01](01-non-goals.md) · Research: [08](08-spawn-secondary-and-sip.md), [09](09-settings-units-and-addresses-tab.md), [10](10-we-facing-and-density.md)*

## Coexistence matrix

| Concern | Manual (today) | Generated (future product) |
|---------|----------------|----------------------------|
| Placement | Object tool | Reconciler only |
| Selectable / SIP `RoadMark` | Yes | **No** (`ADRNameAggregateOwnedMarker` gate) |
| Aggregate marker buffer | No | Yes |
| `ADRNameAggregateOwnedMarker` | Absent | Present |
| WE resolve | `Attached` → edge → `ADRNameAggregated` → highway | Prefer **owned aggregate** link; still need `Attached` for curve/mileage-at-marker; fallback to Attached path |
| Visual SIP / pylon edits | Yes (`RoadMarkSettings`) | No — kind defaults + aggregate rules |
| Destroyed by reconciler | **Never** | Yes, when slots/rules/highway change |
| Object-tool delete/move | Player authorship | Ignored as authorship; recreate on reconcile if removed |

Manual markers remain the escape hatch for custom placement; generated markers never absorb or convert them (no migration of manuals → generated in this epic).

## Write Everywhere

### Resolve path (product change)

Extend [`TryResolveAdrHighwayFromMarker`](../../../BelzontAdr/WriteEverywhere/AdrHighwayMarkerWEFn.cs):

1. If `ADRNameAggregateOwnedMarker` present → use `m_Aggregate` for `ADRNameAggregateHighwayData` (+ registry).
2. Else keep today’s path: `Attached` → edge → `ADRNameAggregated` → highway.
3. Mileage-at-marker still needs attached edge + `m_CurvePosition` + `AdrRoadAddressNumbering.TryGetDistanceAlongAdr`.

Keep public formula surface stable: route prefix/suffix/full name, direction, mileage label, highway summary, highway data id. Bridge [`RoadMarkerInfoBridge`](../../../BelzontAdr/Bridge/RoadMarkerInfoBridge.cs) should follow the same resolve.

### Dependency

Generated markers **require BelzontWE** for useful display (same as placeable markers). Without WE they remain inert props. **No** parallel TMP / citywide label system for mileage posts in this epic.

### Kind → layout

Per `AdrAggregateMarkerKind`, settings host stores:

- Custom WE layout index **N** (`ADRHighwayMarkerData.displayInformation` / CUSTOM_*)
- Two integer params (`numericCustomParam1` / `2`)

Spawn prefab is **hard-coded** `K45_ADR_HighwayMarker` in v1 ([09](09-settings-units-and-addresses-tab.md)). Reconciler applies CUSTOM_N + ints to every instance of that kind. Product UX: **new Addresses settings tab**.

### Spawn archetype vs placeable prefab (verified — was research gap)

Reuse **`K45_ADR_HighwayMarker`** archetype: `PrefabRef` + `Transform` + `Attached` + `ADRHighwayMarkerData` + `Secondary` + `Owner(edge)` + owned-marker. WE binds by prefab name. Full recipe: [08](08-spawn-secondary-and-sip.md).

### WE performance / staticization (verified — was research gap)

PSL already shipped in BelzontWE. v1 stays **opt-in**; MK-09 = dense-interval **smoke**, **no numeric density cap** in docs. Facing/density notes: [10](10-we-facing-and-density.md).

## UX surfaces (product v1)

| Surface | Content |
|---------|---------|
| Addresses SIP + Road Grouping tool options (ADR highway block) | Mileage **enable** + **interval** (integer/half, game units) beside [`HighwayAggregateSettings`](../../../_Frontends/UI/k45_adr_vuio/src/components/HighwayAggregateSettings.tsx) |
| Addresses window — **new root tab** | Per-kind defaults (layout N + two ints); mileage row only at first; **new binder** — [09](09-settings-units-and-addresses-tab.md) |
| Manual marker tool / [`RoadMarkSettings`](../../../_Frontends/UI/k45_adr_vuio/src/components/RoadMarkSettings.tsx) | Unchanged |
| Per-aggregate km/mi override | Serialized; **no UI** in v1 |
| Generated-marker picker | **None** — [01](01-non-goals.md) |

### Addresses tab shell (verified — was research gap)

New root tab on [`AdrSettingsPanel`](../../../_Frontends/UI/k45_adr_vuio/src/settings/AdrSettingsPanel.tsx); dedicated binder; **do not** extend `AdrHighwayRoutesSystem`. Details: [09](09-settings-units-and-addresses-tab.md).
