# Kind settings, distance units, Addresses tab (PR-04 / PR-07 / PR-09)

*Pack: [00-README](00-README.md) · Closes gaps in [03](03-generator-framework-and-mileage.md) and [04](04-coexistence-and-we.md) · **Preset catalog v2:** [14](14-named-model-presets-up-to-20.md) supersedes fixed slot count / single mileage row UX*

## Summary

Per-kind defaults live in **`AdrAggregateMarkerKindSettingsSystem`** (`IDefaultSerializable`), **not** `AdrModData`. **Shipped:** `KindDefaults` (WE and/or custom asset); mileage **one** global row; road entrance **three** indexed presets; regional **Marking styles** subtab under Region settings. **Planned ([14](14-named-model-presets-up-to-20.md)):** **1–20** named presets per kind, `Hash128` links on `ADRNameAggregateMarkerRules`, foldable kind sections, highway model dropdowns by player name. Distance units: [`AdrRoadAddressNumbering`](../../../BelzontAdr/Utils/AdrRoadAddressNumbering.cs).

## PR-04 — Kind settings persistence

### Pattern audit

| Pattern | Host | City save? | Fit |
|---------|------|------------|-----|
| Highway registry | `AdrHighwayRoutesSystem` + `HighwayData : ISerializable` | Yes | Multi-entry CRUD — overkill for fixed kinds |
| Citywide bag | `AdrMainSystem` → `AdrCitywideSettings` | Yes | Possible nest; prefer dedicated host for clarity |
| Per-kind settings objects | `AdrVehicleSystem` → plate/serial `ISerializable` | Yes | **Closest** match |
| Player options | `AdrModData : BasicModData` | No | Wrong scope |
| Region / entity cities | `AdrRegionsSystem` / `ADRRegionCity` | Yes (entities) | Map/OC UX, not global kind defaults |
| Per-instance | `ADRHighwayMarkerData` | On entity | Instance, not kind defaults |

### Locked choice

- **New thin system** implementing `IDefaultSerializable` (same family as vehicle plate/serial settings).
- **Shipped:** `KindDefaults` per kind / road-entrance slot; custom-asset picker in regional UI; binders `getMileageDefaults`, `getRoadEntrancePreset(slot)`, etc.
- **Planned ([14](14-named-model-presets-up-to-20.md)):** `List<AggregateMarkerModelPreset>` per kind (id, name ≤30, `KindDefaults`); binders CRUD + clipboard.
- Dirty kind-settings → marker reconcile (unchanged).

Do **not** put these defaults on `AdrModData` (player options).

## PR-07 — Game distance unit APIs

Canonical backend: [`AdrRoadAddressNumbering`](../../../BelzontAdr/Utils/AdrRoadAddressNumbering.cs)

| API / constant | Role |
|----------------|------|
| `HalfKilometerMeters = 500f` | Half-km step |
| `HalfMileMeters = 804.672f` | `0.5 * 1609.344` |
| `IsFreedomUnitSystem()` | `GameManager.instance.settings.userInterface.unitSystem == Freedom` |
| `ComputeMileageMajorUnits` / `FormatMileageLabel` | Mileage labels |

Frontend (`HighwayAggregateSettings.tsx`): `loc.unitSettings.unitSystem` (Metric=0, Freedom=1); local `METERS_PER_KM` / `METERS_PER_MILE`; component stores **meters**.

**MK-07 interval UI:** reuse these helpers/constants; convert display km/mi ↔ meters using game (or per-aggregate override) unit.

## PR-09 — Addresses / region settings shell

**Shipped:** [`RegionEditor.tsx`](../../../_Frontends/UI/k45_adr_vuio/src/settings/tabs/region/RegionEditor.tsx) — subtab **Marking styles** (`aggregateMarkerSettings.tabTitle`): mileage card + three road-entrance cards.

| Recommendation | Detail |
|----------------|--------|
| UX host | **Region → Marking styles** (not highway register map) |
| Binder | `aggregateMarkerKind.*` on `AdrAggregateMarkerKindSettingsSystem` |
| Do not extend | `AdrHighwayRoutesSystem` for kind presets |

**Shipped ([14](14-named-model-presets-up-to-20.md)):** foldable **section per kind** (`AggregateMarkerKindCatalogCmp`); list up to 20 presets; copy/paste `KindDefaults` via backend clipboard.

Highway per-kind model pick: [`HighwayAggregateSettings.tsx`](../../../_Frontends/UI/k45_adr_vuio/src/components/HighwayAggregateSettings.tsx) — enable vs model rows; preset **names** in dropdowns; `mileageModelId` / `roadEntranceModelId`.

## Status

**PR-04 / PR-07 / PR-09 closed** for MK-01 / MK-07 design. **MM-* preset catalog: delivered** — [14](14-named-model-presets-up-to-20.md). **WS** regional WarningSign UI: [15](15-warning-sign-detection-overview.md) (not shipped).
