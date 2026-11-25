**End time:** 2026-11-24 22:56 -0300
**Start time:** 2026-11-24 22:53 -0300
# [0109] WS-05-AdrTrafficSignMarkerWEFn-PSL-groups-wedefault-smoke

**Developed by:** Composer 2.5 <auto@kwyt.com.br>
## Reference

RefsLibrary/2026101320_aggregate-owned-highway-markers/24-warning-sign-sprint-roadmap.md WS-05; 21-warning-sign-we-integration.md; 16-ctb-warning-sign-registry.md

## User Story

> Acting as **a Cities: Skylines 2 mod developer**, I want **BelzontWE formulae and PSL groups that expose CTB warning-sign semantics on generated markers**, so that I **Write Everywhere layouts can read sign code, distances, and anchor without overloading ADRHighwayMarkerData**.

---

## Background

Sprint A parallel task (doc 24) after WS-01 types land. New AdrTrafficSignMarkerWEFn (or equivalent) for group, code, distances, extent helper, anchor kind; register PSL update groups; optional in-repo wedefault.xml child + dogfood mustDraw when signCode > 0. No CTB semantics on ADRHighwayMarkerData.

---

## Definition of Ready (DoR)

- [ ] WS-01 types + ADRTrafficSignMarkerData registered
- [ ] RefsLibrary 21 locked
- [ ] MM WE resolve patterns available (MK-06)

---

## Acceptance Criteria / Definition of Done (DoD)

- [x] AdrTrafficSignMarkerWEFn (or equivalent): group, code, distances, extent helper, anchor kind per doc 21
- [x] Formulae return safe defaults when component absent; live values on generated signs
- [x] PSL update groups registered (detectorRevision, attach, membership family)
- [x] Optional in-repo wedefault.xml child + dogfood mustDraw when signCode > 0
- [x] ADRHighwayMarkerData unchanged — no CTB fields on highway marker component
- [x] kcs2m_build_verify succeeds after changes

---

## Implementation Notes

1. Coordinate PSL refresh with WS-04 reconcile path (future sprint)
2. Sprint A can land smoke without full generator
3. Follow existing AdrHighwayMarker WE patterns in doc 21

---

## Risk Assessment

| Risk | Likelihood | Mitigation |
|------|-----------|------------|
| PSL group missing dirty source | medium | Mirror membership/attach groups from MK-06 |
| Formula defaults diverge from component defaults | low | Single helper for default payload |

---

## Related Tasks

### Depends on

- [0108] WS-01-Types-component-slot-v2-rules-CTB-map-WarningSign-catalog-cap

### Is dependent for


