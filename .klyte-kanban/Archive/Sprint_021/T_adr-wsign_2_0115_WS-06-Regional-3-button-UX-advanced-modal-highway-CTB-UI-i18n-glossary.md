**End time:** 2026-11-25 00:23 -0300
**Start time:** 2026-11-25 00:22 -0300
# [0115] WS-06-Regional-3-button-UX-advanced-modal-highway-CTB-UI-i18n-glossary

**Developed by:** Composer 2.5 <auto@kwyt.com.br>
## Reference

RefsLibrary/2026101320_aggregate-owned-highway-markers/24-warning-sign-sprint-roadmap.md WS-06; 15-warning-sign-detection-overview.md; 16-ctb-warning-sign-registry.md

## User Story

> Acting as **a Cities: Skylines 2 mod developer**, I want **regional WarningSign setup UX, highway per-CTB preset map UI, and glossary i18n with reference labels**, so that I **players configure CTB bindings and WarningSign presets with CTB/MUTCD/Vienna reference display without per-instance sign picking**.

---

## Background

Sprint D (doc 24): large L task after WS-04. Regional card with Setup with first, Remove all, Advanced per doc 15. TrafficSignReferenceSystem drives formatted preset labels from [enum int] names. Highway SIP per-code dropdown filtered by signCode prefix. Full i18n for new glossary keys via kcs2m_i18n_*.

---

## Definition of Ready (DoR)

- [ ] [x] WS-04 backlog ready — [0114] reconcile path delivers spawned markers
- [ ] [x] MM delivered — named preset catalog (doc 14)
- [ ] [x] WS-01 delivered — [0108] types, CTB map, catalog cap
- [ ] [x] RefsLibrary 15–16 UX decisions locked

---

## Acceptance Criteria / Definition of Done (DoD)

- [x] Regional WarningSign card: Setup with first, Remove all, Advanced per doc 15
- [x] TrafficSignReferenceSystem setting (CTB / MUTCD / Vienna) formats preset labels from [int] + reference table
- [x] Highway SIP / grouping: per-code preset dropdown filtered by [{signCode}] prefix or disable
- [x] Glossary keys K45::ADR.vuio[glossary.ctbWarning.{enumName}] + UI chrome with full shipped locale coverage
- [x] Frontend binders in _Frontends/; backend list DTOs return stored name + optional formatted label
- [x] kcs2m_build_verify succeeds after changes
- [x] Does not change mileage or road-entrance regional UX

---

## Implementation Notes

1. Follow Mileage/RoadEntrance regional card patterns; WarningSign 3-button chrome
2. Reference system setting in regional settings; default CTB
3. Highway bindings UI reuses aggregate marker rules DTO from WS-01
4. Use kcs2m_i18n_master_edit + ollamaTranslateLocales for new keys; validate all locales
5. Preset dropdown filters WarningSign catalog by [signCode] regex from doc 16
6. No per-instance sign picker or hide controls (out of scope)

---

## Risk Assessment

| Risk | Likelihood | Mitigation |
|------|-----------|------------|
| Large i18n surface for full CTB enum glossary | high | Batch master_edit with ollamaTranslateLocales; scope validate to new keys |
| Frontend/backend DTO drift on formatted labels | medium | Single reference-format helper shared server-side |

---

## Related Tasks

### Depends on



### Is dependent for


