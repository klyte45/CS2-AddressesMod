**End time:** 2026-11-24 22:53 -0300
**Start time:** 2026-11-24 22:50 -0300
# [0108] WS-01-Types-component-slot-v2-rules-CTB-map-WarningSign-catalog-cap

**Developed by:** Composer 2.5 <auto@kwyt.com.br>
## Reference

RefsLibrary/2026101320_aggregate-owned-highway-markers/24-warning-sign-sprint-roadmap.md WS-01; 16-ctb-warning-sign-registry.md; 15-warning-sign-detection-overview.md; 14-named-model-presets-up-to-20.md

## User Story

> Acting as **a Cities: Skylines 2 mod developer**, I want **serializable warning-sign types, slot v2, per-highway CTB bindings, and WarningSign catalog cap on the existing aggregate marker stack**, so that I **detector and reconcile work can gate on CTB maps and save/load warning presets without a master enable flag**.

---

## Background

First Sprint A task of epic adr-wsign (multi-sprint catalog in RefsLibrary 24). Add TrafficSignGroup, TrafficSignAnchorKind, CtbWarningSignCode, ADRTrafficSignMarkerData, AdrAggregateMarkerSlot v2 sign fields, ADRNameAggregateMarkerRules.warningSignBindings, WarningSign kind in settings with catalog max 3×N and [enum int] name regex. EnsureCatalog(WarningSign) must leave list empty on new city/migrate (doc 14 exception).

---

## Definition of Ready (DoR)

- [ ] MM-01…MM-08 delivered (doc 14)
- [ ] MK + EN milestones delivered
- [ ] RefsLibrary 16 + 15 decisions locked
- [ ] PR-WS-01…08 closed (doc 23)

---

## Acceptance Criteria / Definition of Done (DoD)

- [x] TrafficSignGroup, TrafficSignAnchorKind, CtbWarningSignCode enum per doc 16 (no synthetic a/b on single plates)
- [x] ADRTrafficSignMarkerData: group, code, distances start/end, anchor, optional detectorRevision
- [x] AdrAggregateMarkerSlot v2: signCode, conditionEndChainMeter (or sentinel = start); existing chain/lateral/anchor fields preserved
- [x] ADRNameAggregateMarkerRules.warningSignBindings (code → Hash128 or disabled); no warningSignsEnabled master flag
- [x] WarningSign in AdrAggregateMarkerKindSettingsSystem: catalog max 3×N; stored name regex ^\[{int}\]; parse → CtbWarningSignCode
- [x] EnsureCatalog(WarningSign) leaves list empty on new city/migrate — no CreateFactoryPreset; CreateFactorySeed only on player Add row
- [x] Version bumps / register components like other ADR marker types
- [x] kcs2m_build_verify succeeds after changes

---

## Implementation Notes

1. Follow MM catalog infrastructure; doc 14 exception — no factory catalog seed for WarningSign
2. Generation gate = any non-disabled CTB binding in map
3. Do not change mileage or road-entrance algorithms
4. Lock enum/table with 16-ctb-warning-sign-registry.md

---

## Risk Assessment

| Risk | Likelihood | Mitigation |
|------|-----------|------------|
| Slot v2 serialize bump affects save compatibility | low | Versioned slot fields + migration like other marker kinds |
| AdrAggregateMarkerKind WarningSign byte not aligned with doc 03 | low | Reserve documented value before generator registration |

---

## Related Tasks

### Depends on



### Is dependent for

- [0109] WS-05-AdrTrafficSignMarkerWEFn-PSL-groups-wedefault-smoke

---
