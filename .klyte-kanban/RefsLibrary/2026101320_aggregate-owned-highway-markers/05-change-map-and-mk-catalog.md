# Change map and product catalog

*Pack: [00-README](00-README.md) · Design: [02](02-ownership-and-nonselect.md)–[04](04-coexistence-and-we.md) · Research: [07](07-lane-pose-and-width-apis.md)–[10](10-we-facing-and-density.md) · Status: [06](06-pending-research.md)*

**File-level change map + task catalogs.** **MK** / **EN** / **MM** = **delivered** in repo. **WS** = planned ([15](15-warning-sign-detection-overview.md)). Briefs: [11](11-mileage-markers-sprint-roadmap.md) (MK-*), [14](14-named-model-presets-up-to-20.md) (MM-*), [15](15-warning-sign-detection-overview.md) (WS-*). Kanban: **only when the user asks** via MCP.

## Prerequisites

| Depends on | Why |
|------------|-----|
| Highway reattach (HW-* delivered) | `ADRNameAggregateHighwayData` + WE resolve from aggregate |
| ADR membership + maintenance | Aggregate host + remap dirty sources |
| Placeable marker prefab + WE integration | Reuse spawn/WE layout family |
| Gap-closing research | **Done** — see [06](06-pending-research.md) / [07](07-lane-pose-and-width-apis.md)–[10](10-we-facing-and-density.md) |

## File-level change map (expected)

Paths relative to repo root. Names may shift slightly at implement time; intent is stable.

### A. Components / enums

| Path | Change |
|------|--------|
| `BelzontAdr/Components/AdrAggregateMarkerKind.cs` (new) | Enum: Mileage + reserved |
| `BelzontAdr/Components/ADRNameAggregateMarker.cs` (new) | Buffer element: marker entity, kind, slot (`lateralRole`) |
| `BelzontAdr/Components/ADRNameAggregateOwnedMarker.cs` (new) | Component on generated markers |
| `BelzontAdr/Components/ADRNameAggregateMarkerRules.cs` (new) | Enable, interval meters, unit override; versioned reserve |
| Kind settings host (new `IDefaultSerializable` system) | Per-kind WE layout N + two ints; prefab hard-coded — [09](09-settings-units-and-addresses-tab.md) |

### B. Systems

| Path | Change |
|------|--------|
| `BelzontAdr/Systems/AdrNameAggregateMembershipSystem.cs` | `EnsureMarkerRules`, buffer create, destroy generated markers on aggregate teardown |
| `BelzontAdr/Systems/AdrNameAggregateMaintenanceSystem.cs` | Dirty marker reconcile on remap / ensure rules backfill |
| `BelzontAdr/Systems/AdrAggregateMarkerReconcileSystem.cs` (new) | Registry + create/move/destroy |
| Mileage generator type (new) | Slots from chain distance + lateral expansion ([07](07-lane-pose-and-width-apis.md)) |

### C. WE / bridge

| Path | Change |
|------|--------|
| `BelzontAdr/WriteEverywhere/AdrHighwayMarkerWEFn.cs` | Prefer owned-aggregate resolve |
| `BelzontAdr/Bridge/RoadMarkerInfoBridge.cs` | Same resolve path |

### D. SIP / gates / UX

| Path | Change |
|------|--------|
| `BelzontAdr/Systems/AdrSelectionInfoPanelSystem.cs` | Skip `RoadMark` when owned-marker present; highway DTO fields for mileage rules |
| `_Frontends/.../HighwayAggregateSettings.tsx` (or sibling) | Enable + interval controls |
| `_Frontends/.../RoadGroupingToolOptions.tsx` | Parity with SIP for ADR selection |
| New Addresses **root** tab + **new** binder | Per-kind layout N + ints ([09](09-settings-units-and-addresses-tab.md)) |
| i18n | Via `kcs2m_i18n_*` at implement time (not this pack) |

### E. Explicit non-touch (v1)

| Path | Note |
|------|------|
| Manual marker tool / `RoadMarkSettings.tsx` | Unchanged coexistence |
| Vanilla `Aggregate` / `Aggregated` | No marker host |
| Edge `SubObject` as SoT | Do not own ADR markers there |
| `AdrHighwayRoutesSystem` | Do not overload for kind-settings host |

### F. Named presets (MM-* — [14](14-named-model-presets-up-to-20.md)) — **Delivered**

| Path | Change |
|------|--------|
| `BelzontAdr/Systems/AdrAggregateMarkerKindSettingsSystem.cs` | Per-kind preset list (v3 serialize); guid index; clipboard; migration from dict + `[3]` |
| `BelzontAdr/Components/ADRNameAggregateMarkerRules.cs` | v2: `mileageModelId`, `roadEntranceModelId`; drop `roadEntranceModelSlot` |
| `BelzontAdr/Systems/AdrSelectionInfoPanelSystem.cs` | Model ids + preset summaries for SIP |
| `BelzontAdr/Systems/AdrAggregateMarkerReconcileSystem.cs` | Resolve defaults by Hash128 (if touched) |
| `_Frontends/.../settings/tabs/aggregateMarkers/*` | Foldable kind catalog UI, copy/paste |
| `_Frontends/.../settings/tabs/region/RegionEditor.tsx` | Host new catalog component |
| `_Frontends/.../HighwayAggregateSettings.tsx` | Conditional model rows; string id dropdowns |
| `_Frontends/.../adr/index.ts` | Binder typings |
| i18n | Factory preset names per kind, copy/paste, section chrome |

### G. Warning signs (WS-* — [15](15-warning-sign-detection-overview.md)) — **Planned (next epic)**

| Path | Change |
|------|--------|
| `BelzontAdr/Components/AdrAggregateMarkerKind.cs` | `WarningSign` enum value |
| `BelzontAdr/Components/ADRTrafficSignMarkerData.cs` (new) | `TrafficSignGroup`, `CtbWarningSignCode`, distance to condition **start/end**, anchor |
| `BelzontAdr/Components/ADRNameAggregateMarkerRules.cs` | Serializable **per-CTB** preset map; version bump |
| `BelzontAdr/Components/ADRNameAggregateMarker.cs` | `AdrAggregateMarkerSlot` v2 + `signCode` + `conditionEndChainMeter` |
| `BelzontAdr/Utils/TrafficSignDetection/AdrTrafficSignCurveUtil.cs` | [17](17-detection-curve-geometry.md) |
| `BelzontAdr/Utils/TrafficSignDetection/AdrTrafficSignDoc26Util.cs` | [26](26-a-6-a-15-raw-rules.md) (Cases 0–5; Case 2 `GetAngleToPoint`) |
| `BelzontAdr/Utils/TrafficSignDetection/AdrTrafficSignChainGeometryUtil.cs` | Shared junction / Bezier azimuth helpers |
| `BelzontAdr/Utils/TrafficSignDetection/AdrTrafficSignDetectorUtil.cs` | Facade: curve + doc26 collectors |
| `BelzontAdr/Systems/AggregateMarkers/AdrAggregateMarkerWarningSignGenerator.cs` (new) | CollectDesiredSlots + chain post-process |
| `BelzontAdr/Systems/AdrAggregateMarkerReconcileSystem.cs` | Register generator; stamp `ADRTrafficSignMarkerData`; preset by CTB map |
| `BelzontAdr/Systems/AdrAggregateMarkerKindSettingsSystem.cs` | WarningSign catalog cap **3×N**; validate `^\[\d+\]` name prefix → `CtbWarningSignCode`; `TrafficSignReferenceSystem` for formatted labels |
| `BelzontAdr/WriteEverywhere/AdrTrafficSignMarkerWEFn.cs` (new) | [21](21-warning-sign-we-integration.md) |
| `_Frontends/.../aggregateMarkers/*` | Warning section: Setup with first, Remove all, Advanced modal, reference system (CTB/MUTCD/…) |
| `_Frontends/.../HighwayAggregateSettings.tsx` | Per-highway CTB bindings (advanced) |
| i18n | CTB glossary + Warning UI chrome |

## Task catalog

| Order | ID | Title | Size | Depends | Outcome |
|-------|-----|-------|------|---------|---------|
| 1 | MK-01 | Components: buffer, owned-marker, marker-rules (excl. hooks), kind enum; ensure/teardown; kind settings host skeleton | M | prereqs | Types serialize; aggregate lifecycle owns empty buffer + default rules |
| 2 | MK-02 | Reconcile system skeleton + generator registry | M | MK-01 | Dirty path runs; no-op until mileage registered |
| 3 | MK-03 | Mileage generator + distance→edge/curve + lateral roles ([07](07-lane-pose-and-width-apis.md)) | L | MK-02, PR-01/02 closed | Desired slots match algorithm (up to 4/slot) |
| 4 | MK-04 | Entity spawn/despawn/pose (`Attached`, `Secondary`+`Owner`, CUSTOM_N) | L | MK-03, PR-03/04 closed | Markers appear in world |
| 5 | MK-05 | Non-select + SIP/object-tool gates | M | MK-04, PR-05/06 closed | No `RoadMark` on generated |
| 6 | MK-06 | WE resolve prefer ownership; formula smoke | M | MK-04 | Mileage/route text from aggregate |
| 7 | MK-07 | SIP + Road Grouping enable/interval; Addresses per-kind tab; i18n | M | MK-01 setters | Player can opt in |
| 8 | MK-08 | Dirty wiring: membership / highway / rules / geometry / kind settings | M | MK-02 | Edits refresh markers |
| 9 | MK-09 | Acceptance / dogfood checklist (incl. dense-interval smoke) | S | MK-05…MK-08 | Product acceptance green |

```text
MK-01 ──► MK-02 ──► MK-03 ──► MK-04
              │                │
              │                ├──► MK-05
              │                └──► MK-06
              └──► MK-08
MK-07 (after MK-01 setters)
         └──► MK-09
```

Research items **PR-***: closed index in [06-pending-research.md](06-pending-research.md).

## Product acceptance checklist (future sprint — not this pack)

- [ ] ADR highway aggregate + mileage enabled → markers along chain at interval (incl. distance 0)
- [ ] Lateral: Left/Right via limits (or half-width+1 m); MedianLeft/MedianRight (2 m) on two-way+median; one-way = shoulders only
- [ ] WE shows route/mileage from aggregate highway data (CUSTOM_N)
- [ ] SIP: not individually `RoadMark` when owned-marker present
- [ ] Manual markers still placeable/editable; untouched by reconcile
- [ ] Disabling mileage or clearing highway removes **generated** only
- [ ] Membership remap keeps generated markers coherent
- [ ] Per-kind defaults editable in Addresses tab; applied to new/reconciled instances
- [ ] Per-aggregate unit override serializes (no UI) and affects generation when set
- [ ] No generated-marker picker/hide UI; slot ids stable (`lateralRole`)
- [ ] Foundation allows a second kind without ownership redesign
- [ ] i18n via `kcs2m_i18n_*` only
- [ ] Dense-interval smoke (no hard density fail gate)

## Key reuse

- [`ADRNameAggregate` / `ADRNameAggregateElement` / `ADRNameAggregated`](../../../BelzontAdr/Components/)
- [`ADRNameAggregateHighwayData`](../../../BelzontAdr/Components/ADRNameAggregateHighwayData.cs)
- [`AdrRoadAddressNumbering`](../../../BelzontAdr/Utils/AdrRoadAddressNumbering.cs)
- [`AdrHighwayMarkerWEFn`](../../../BelzontAdr/WriteEverywhere/AdrHighwayMarkerWEFn.cs) + `K45_ADR_HighwayMarker`
- [`HighwayAggregateSettings.tsx`](../../../_Frontends/UI/k45_adr_vuio/src/components/HighwayAggregateSettings.tsx)
