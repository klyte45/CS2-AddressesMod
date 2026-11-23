**End time:** 2026-11-23 01:36 -0300
**Start time:** 2026-11-23 01:35 -0300
# [0104] MK-06-WE-resolve-prefer-ownership-formula-smoke

**Developed by:** Auto <auto@kwyt.com.br>
## Reference

RefsLibrary/2026101320_aggregate-owned-highway-markers/11-mileage-markers-sprint-roadmap.md MK-06; 04-coexistence-and-we.md; 10-we-facing-and-density.md

## User Story

> Acting as **a Cities: Skylines 2 player with Write Everywhere**, I want **generated mileage markers to show route and mileage from the owning ADR highway aggregate**, so that I **procedural markers display useful highway text without per-marker authorship**.

---

## Background

Extend AdrHighwayMarkerWEFn.TryResolveAdrHighwayFromMarker: owned-marker uses m_Aggregate for highway; still need Attached for curve/mileage; fallback Attached path for manuals. Update RoadMarkerInfoBridge. CUSTOM_N layout. Without WE inert props OK.

---

## Definition of Ready (DoR)

- [ ] MK-04 markers spawn with Attached and owned-marker
- [ ] Highway data on ADR aggregate
- [ ] WE integration present

---

## Acceptance Criteria / Definition of Done (DoD)

- [x] TryResolveAdrHighwayFromMarker prefers ADRNameAggregateOwnedMarker.m_Aggregate when present
- [x] Manual markers still resolve via Attached edge path
- [x] Formula API surface stable; RoadMarkerInfoBridge matches
- [x] Smoke: enabled mileage on highway ADR shows WE route/mileage text
- [x] Compile succeeds after build verify or user build

---

## Implementation Notes

1. Keep GetMileageLabel and route/direction helpers
2. Document WE dependency
3. WE TryResolve prefers OwnedMarker.m_Aggregate; Attached still used for curve

---

## Risk Assessment

| Risk | Likelihood | Mitigation |
|------|-----------|------------|
| Resolve misses Attached curve for mileage-at-marker | medium | DoD requires Attached still used for distance |

---

## Related Tasks

### Depends on

- [0102] MK-04-Spawn-despawn-pose-Attached-Secondary-Owner-CUSTOM-N

### Is dependent for



## Other Notes

Size M.
