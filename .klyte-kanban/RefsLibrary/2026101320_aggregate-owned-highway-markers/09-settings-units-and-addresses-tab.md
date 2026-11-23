# Kind settings, distance units, Addresses tab (PR-04 / PR-07 / PR-09)

*Pack: [00-README](00-README.md) · Closes gaps in [03](03-generator-framework-and-mileage.md) and [04](04-coexistence-and-we.md)*

## Summary

Per-kind defaults live in a **new city-save `IDefaultSerializable` system** (vehicle-plate pattern), **not** `AdrModData`. v1 stores **layout N + two ints** only; spawn prefab is **hard-coded** `K45_ADR_HighwayMarker`. Distance units already have ADR helpers. Addresses settings gets a **new root tab** + **dedicated binder**.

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
- Record keyed by `AdrAggregateMarkerKind` (v1: Mileage only):
  - `displayInformation` / CUSTOM layout index **N**
  - `numericCustomParam1`, `numericCustomParam2`
- **Prefab:** hard-code **`K45_ADR_HighwayMarker`** in spawn code — **no prefab field / picker in v1** (later kinds may add identity).
- Dedicated MultiUI / binder for the Addresses tab (get/set kind defaults). Dirty kind-settings → marker reconcile.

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

## PR-09 — Addresses settings tab shell

Shell: [`AdrSettingsPanel.tsx`](../../../_Frontends/UI/k45_adr_vuio/src/settings/AdrSettingsPanel.tsx) — root tabs `namesets` | `overrides` | `roadPrefix` | `region`.

| Recommendation | Detail |
|----------------|--------|
| UX host | **New root tab** (e.g. aggregate markers) — not nested under region highway register (registry CRUD + map) |
| Binder | **New controller/service** for kind defaults — same style as highway register CRUD binders, **not** MultiUIValueBinding tool state |
| Do not extend | `AdrHighwayRoutesSystem` already owns placeable-marker tool/SIP + highway registry serialization |
| Form template | Overrides plate editors / road-prefix (single settings bag), not highway register list |

v1 tab content: mileage kind row — layout N + two ints (prefab fixed).

## Status

**PR-04 / PR-07 / PR-09 closed** for MK-01 / MK-07 design.
