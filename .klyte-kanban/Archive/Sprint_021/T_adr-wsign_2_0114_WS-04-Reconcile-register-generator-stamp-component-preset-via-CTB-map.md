**End time:** 2026-11-25 00:22 -0300
**Start time:** 2026-11-25 00:15 -0300
# [0114] WS-04-Reconcile-register-generator-stamp-component-preset-via-CTB-map

**Developed by:** Composer 2.5 <auto@kwyt.com.br>
## Reference

RefsLibrary/2026101320_aggregate-owned-highway-markers/24-warning-sign-sprint-roadmap.md WS-04; 21-warning-sign-we-integration.md; 16-ctb-warning-sign-registry.md

## User Story

> Acting as **a Cities: Skylines 2 mod developer**, I want **WarningSign registered on aggregate marker reconcile with world spawn, ADRTrafficSignMarkerData stamp, and preset resolved from per-highway CTB map**, so that I **players see generated CTB warning signs on highways that match generator desired slots and WE formulae**.

---

## Background

Sprint D (doc 24): first task after WS-03 generator. Register AdrAggregateMarkerWarningSignGenerator on AdrAggregateMarkerReconcileSystem; spawn with KindDefaults from matched preset and fill ADRTrafficSignMarkerData per doc 21. Coordinate PSL refresh with WS-05.

---

## Definition of Ready (DoR)

- [ ] [x] WS-03 delivered — [0113] generator + post-process
- [ ] [x] WS-01 + WS-05 delivered — [0108]/[0109] types, CTB map, WE formulae
- [ ] [x] MM + MK + EN milestones delivered
- [ ] [x] RefsLibrary 16 + 21 locked; kcs2m_build_verify green on feature/ctb-a

---

## Acceptance Criteria / Definition of Done (DoD)

- [x] Register WarningSign generator on AdrAggregateMarkerReconcileSystem registry
- [x] Spawn path: KindDefaults from matched preset + ADRTrafficSignMarkerData fill per doc 21
- [x] Stable slot matching includes signCode + placed chain meter + lateral (+ anchor entity as needed)
- [x] Disable all CTB codes or clear highway route destroys WarningSign generated markers only
- [x] PSL / WE refresh after component writes (coordinate WS-05 groups)
- [x] kcs2m_build_verify succeeds after changes
- [x] Does not change mileage or road-entrance algorithms

---

## Implementation Notes

1. Register generator on existing reconcile registry like Mileage/RoadEntrance
2. Lookup Hash128 preset from rules.warningSignBindings by slot signCode; skip disabled codes
3. Match desired slots from WS-03 including signCode and chain placement
4. Stamp ADRTrafficSignMarkerData on generated entities only
5. Destroy WarningSign kind only when bindings cleared or highway route removed
6. Trigger PSL observer refresh after marker component writes

---

## Risk Assessment

| Risk | Likelihood | Mitigation |
|------|-----------|------------|
| Slot matching drift vs WS-03 placement keys | medium | Share match tuple with generator slot identity; dogfood in WS-07 |
| PSL refresh ordering vs reconcile batch | low | Follow AdrHighwayMarkerPslObserver patterns from WS-05 |

---

## Related Tasks

### Depends on



### Is dependent for

- [0115] WS-06-Regional-3-button-UX-advanced-modal-highway-CTB-UI-i18n-glossary
- [0116] WS-07-Dirty-wiring-acceptance-dogfood-checklist

---
