# Change map and MK catalog (future coding sprint)

*Pack: [00-README](00-README.md) · Design: [02](02-ownership-and-nonselect.md)–[04](04-coexistence-and-we.md) · Gaps: [06](06-pending-research.md)*

**This document is a roadmap only.** Do not implement until a coding sprint is explicitly started. Prefer closing critical items in [06-pending-research.md](06-pending-research.md) (or pairing research with early MK tasks) before heavy spawn/pose work. Kanban board tasks: **only when the user asks** via MCP.

## Prerequisites

| Depends on | Why |
|------------|-----|
| Highway reattach (HW-* delivered) | `ADRNameAggregateHighwayData` + WE resolve from aggregate |
| ADR membership + maintenance | Aggregate host + remap dirty sources |
| Placeable marker prefab + WE integration | Reuse spawn/WE layout family |
| Gap-closing research (recommended) | Shoulder/median, Secondary parity, spawn recipe — see [06](06-pending-research.md) |

## File-level change map (expected)

Paths relative to repo root. Names may shift slightly at implement time; intent is stable.

### A. Components / enums

| Path | Change |
|------|--------|
| `BelzontAdr/Components/AdrAggregateMarkerKind.cs` (new) | Enum: Mileage + reserved |
| `BelzontAdr/Components/ADRNameAggregateMarker.cs` (new) | Buffer element: marker entity, kind, slot |
| `BelzontAdr/Components/ADRNameAggregateOwnedMarker.cs` (new) | Component on generated markers |
| `BelzontAdr/Components/ADRNameAggregateMarkerRules.cs` (new) | Enable, interval meters, unit override; versioned reserve |
| Kind settings host (new; pattern TBD) | Per-kind WE layout + ints + prefab ref — **gap** |

### B. Systems

| Path | Change |
|------|--------|
| `BelzontAdr/Systems/AdrNameAggregateMembershipSystem.cs` | `EnsureMarkerRules`, buffer create, destroy generated markers on aggregate teardown |
| `BelzontAdr/Systems/AdrNameAggregateMaintenanceSystem.cs` | Dirty marker reconcile on remap / ensure rules backfill |
| `BelzontAdr/Systems/AdrAggregateMarkerReconcileSystem.cs` (new) | Registry + create/move/destroy |
| Mileage generator type (new) | Slots from chain distance + lateral expansion |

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
| New Addresses settings tab + binder | Per-kind defaults |
| i18n | Via `kcs2m_i18n_*` at implement time (not this pack) |

### E. Explicit non-touch (v1)

| Path | Note |
|------|------|
| Manual marker tool / `RoadMarkSettings.tsx` | Unchanged coexistence |
| Vanilla `Aggregate` / `Aggregated` | No marker host |
| Edge `SubObject` as SoT | Do not own ADR markers there |

## Task catalog

| Order | ID | Title | Size | Depends | Outcome |
|-------|-----|-------|------|---------|---------|
| 1 | MK-01 | Components: buffer, owned-marker, marker-rules (excl. hooks), kind enum; ensure/teardown; kind settings host skeleton | M | prereqs | Types serialize; aggregate lifecycle owns empty buffer + default rules |
| 2 | MK-02 | Reconcile system skeleton + generator registry | M | MK-01 | Dirty path runs; no-op until mileage registered |
| 3 | MK-03 | Mileage generator + distance→edge/curve + lateral (after lane research) | L | MK-02, research PR-01/PR-02 | Desired slots match algorithm |
| 4 | MK-04 | Entity spawn/despawn/pose (`Attached`, `Secondary`, kind defaults) | L | MK-03, research PR-03/PR-04 | Markers appear in world |
| 5 | MK-05 | Non-select + SIP/object-tool gates; default-tool prop-like | M | MK-04, research PR-05 | No `RoadMark` on generated |
| 6 | MK-06 | WE resolve prefer ownership; formula smoke | M | MK-04 | Mileage/route text from aggregate |
| 7 | MK-07 | SIP + Road Grouping enable/interval; Addresses per-kind tab; i18n | M | MK-01 setters | Player can opt in |
| 8 | MK-08 | Dirty wiring: membership / highway / rules / geometry / kind settings | M | MK-02 | Edits refresh markers |
| 9 | MK-09 | Acceptance / dogfood checklist | S | MK-05…MK-08 | Product acceptance green |

```text
MK-01 ──► MK-02 ──► MK-03 ──► MK-04
              │                │
              │                ├──► MK-05
              │                └──► MK-06
              └──► MK-08
MK-07 (after MK-01 setters)
         └──► MK-09
```

Research items **PR-*** live in [06-pending-research.md](06-pending-research.md); critical ones should complete or spike before/during MK-03–MK-05.

## Product acceptance checklist (future sprint — not this pack)

- [ ] ADR highway aggregate + mileage enabled → markers along chain at interval (incl. distance 0)
- [ ] Lateral: shoulders/median when detectable; else half width + 1 m per side
- [ ] WE shows route/mileage from aggregate highway data
- [ ] Default tool: prefab-prop-like; not individually `RoadMark`
- [ ] Manual markers still placeable/editable; untouched by reconcile
- [ ] Disabling mileage or clearing highway removes **generated** only
- [ ] Membership remap keeps generated markers coherent
- [ ] Per-kind defaults editable in Addresses tab; applied to new/reconciled instances
- [ ] Per-aggregate unit override serializes (no UI) and affects generation when set
- [ ] No generated-marker picker/hide UI; slot ids stable
- [ ] Foundation allows a second kind without ownership redesign
- [ ] i18n via `kcs2m_i18n_*` only

## Key reuse

- [`ADRNameAggregate` / `ADRNameAggregateElement` / `ADRNameAggregated`](../../../BelzontAdr/Components/)
- [`ADRNameAggregateHighwayData`](../../../BelzontAdr/Components/ADRNameAggregateHighwayData.cs)
- [`AdrRoadAddressNumbering`](../../../BelzontAdr/Utils/AdrRoadAddressNumbering.cs)
- [`AdrHighwayMarkerWEFn`](../../../BelzontAdr/WriteEverywhere/AdrHighwayMarkerWEFn.cs) + `K45_ADR_HighwayMarker`
- [`HighwayAggregateSettings.tsx`](../../../_Frontends/UI/k45_adr_vuio/src/components/HighwayAggregateSettings.tsx)
