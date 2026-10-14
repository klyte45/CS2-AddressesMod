# Coexistence with manual markers and Write Everywhere

*Pack: [00-README](00-README.md) · WE entry: [`AdrHighwayMarkerWEFn`](../../../BelzontAdr/WriteEverywhere/AdrHighwayMarkerWEFn.cs) · Non-goals: [01](01-non-goals.md)*

## Coexistence matrix

| Concern | Manual (today) | Generated (future product) |
|---------|----------------|----------------------------|
| Placement | Object tool | Reconciler only |
| Selectable / SIP `RoadMark` | Yes | **No** |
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

Per `AdrAggregateMarkerKind`, settings entity stores:

- Custom WE layout index **N** (`ADRHighwayMarkerData.displayInformation` / CUSTOM_*)
- Two integer params (`numericCustomParam1` / `2`)
- Spawn prefab reference

Reconciler applies these to every instance of that kind (v1: mileage only). Product UX: **new Addresses settings tab** to edit defaults per kind.

### Research gap — spawn archetype vs placeable prefab

| Field | Detail |
|-------|--------|
| **Unknown** | Whether reconciler should instantiate the existing placeable `K45_ADR_HighwayMarker` prefab (then stamp Secondary/owned) or a dedicated generated-only prefab that shares WE resources; required components for WE to bind layouts on procedurally created entities; interaction with `NetObject` / `AttachedObject` prefab components when not player-placed |
| **Why it matters** | MK-04 spawn; broken WE = feature fails acceptance |
| **Suggested next** | Trace object-tool apply path for highway marker; list runtime components; compare with `SecondaryObjectSystem` create; document minimum spawn recipe |

### Research gap — WE performance / staticization

| Field | Detail |
|-------|--------|
| **Unknown** | How many generated markers per long highway are acceptable under current WE; whether planned WE “staticization” is required before citywide enable-by-default (v1 stays opt-in, which mitigates) |
| **Why it matters** | Dogfood / acceptance; README already flags WE perf for 0.5+ marker expansion |
| **Suggested next** | Coordinate with BelzontWE roadmap; smoke-test dense intervals after MK-04; note limits in MK-09 |

## UX surfaces (product v1)

| Surface | Content |
|---------|---------|
| Addresses SIP + Road Grouping tool options (ADR highway block) | Mileage **enable** + **interval** (integer/half, game units) beside [`HighwayAggregateSettings`](../../../_Frontends/UI/k45_adr_vuio/src/components/HighwayAggregateSettings.tsx) |
| Addresses window — **new tab** | Per-kind defaults (layout N, two ints, prefab/settings fields); mileage row only at first |
| Manual marker tool / [`RoadMarkSettings`](../../../_Frontends/UI/k45_adr_vuio/src/components/RoadMarkSettings.tsx) | Unchanged |
| Per-aggregate km/mi override | Serialized; **no UI** in v1 |
| Generated-marker picker | **None** — [01](01-non-goals.md) |

### Research gap — Addresses tab shell

| Field | Detail |
|-------|--------|
| **Unknown** | Best existing VUIO tab pattern in Addresses settings for a new “Aggregate markers” (or similar) tab; binder surface (new controller vs extend `AdrHighwayRoutesSystem`) |
| **Why it matters** | MK-07 sizing |
| **Suggested next** | In-repo scan of `k45_adr_vuio` settings tabs / region highway register as template |
