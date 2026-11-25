**End time:** 2026-11-24 23:48 -0300
**Start time:** 2026-11-24 23:46 -0300
# [0113] WS-03-AdrAggregateMarkerWarningSignGenerator-chain-post-process

**Developed by:** Composer 2.5 <auto@kwyt.com.br>
## Reference

RefsLibrary/2026101320_aggregate-owned-highway-markers/24-warning-sign-sprint-roadmap.md WS-03; 15-warning-sign-detection-overview.md; 16-ctb-warning-sign-registry.md; 23-warning-sign-verified-backend-apis.md

## User Story

> Acting as **a Cities: Skylines 2 mod developer**, I want **AdrAggregateMarkerWarningSignGenerator with doc-15 pipeline (merge WS-02 utils, advisory, precedence, 100 m spacing) emitting desired WarningSign slots**, so that I **reconcile can stamp world markers once WS-04 registers the generator**.

---

## Background

Sprint C (doc 24): large L spike after WS-02 detector utils. Implement CollectDesiredSlots for AdrAggregateMarkerKind.WarningSign per RefsLibrary 15 pipeline and 16 precedence/advisory/spacing. Gate on HasHighwayRoute plus at least one enabled CTB binding. Do not register on reconcile in this task (WS-04).

---

## Definition of Ready (DoR)

- [ ] [x] WS-02 delivered — [0110] detector utils (curve, junction, profile, proximity)
- [ ] [x] WS-01 + WS-05 delivered — [0108]/[0109] types, slot v2, CTB map, WE formulae
- [ ] [x] MM + MK + EN milestones delivered
- [ ] [x] RefsLibrary 15–16 + 23 locked; PR-WS closed
- [ ] [x] kcs2m_build_verify green on feature/ctb-a after Sprint B

---

## Acceptance Criteria / Definition of Done (DoD)

- [x] CollectDesiredSlots for WarningSign gates on HasHighwayRoute and >=1 enabled CTB code in bindings map
- [x] Oriented chain walk merges WS-02 util output into raw candidate list using shared contract
- [x] Advisory pass sets ideal sign chain meters per doc 16 global default x speed scale plus per-code overrides
- [x] Precedence pass drops semantic duplicates only per doc 16 rank table
- [x] Spacing redistribution enforces >= 100 m along chain; updates distance fields; maps placed meters to (edge, curvePos)
- [x] Desired slots include signCode and lateral shoulder role; skip disabled CTB bindings
- [x] Terminal overflow / backward-push per doc 16 with log and clamp; spacing discard only as documented last resort
- [x] Does not register generator on AdrAggregateMarkerReconcileSystem (WS-04)
- [x] kcs2m_build_verify succeeds after changes
- [x] Does not change mileage or road-entrance algorithms

---

## Implementation Notes

1. Implement AdrAggregateMarkerWarningSignGenerator implementing IAdrAggregateMarkerGenerator
2. Walk oriented aggregate chain; invoke AdrTrafficSignDetectorUtil / WS-02 utils; merge raw candidates
3. Advisory: idealChainMeterSign = condition - (globalDefaultMeters x speed scale); per-code overrides from doc 16; speedRef/speedDesignMax from doc 23
4. Precedence pass: semantic duplicates only per doc 16 rank table
5. Spacing redistribution: >= 100 m along chain; recompute distanceToConditionMeters / distanceToConditionEndMeters
6. Lateral: drive-side shoulder convention aligned with road entrance
7. Emit slots with signCode; lookup Hash128 from bindings (skip disabled)
8. Terminal overflow / backward-push per doc 16 (log + clamp; spacing discard last resort)
9. No reconcile generator registration yet (WS-04)

---

## Risk Assessment

| Risk | Likelihood | Mitigation |
|------|-----------|------------|
| Chain-too-short edge case drops or clamps signs | medium | Match doc 16 terminal overflow rules; dogfood in WS-07 |
| Precedence table drift vs detectors | low | Centralize rank lookup from CtbWarningSignCode metadata per doc 16 |

---

## Related Tasks

### Depends on

- [0110] WS-02-Detector-utils-curve-junction-profile-proximity
### Is dependent for

---
