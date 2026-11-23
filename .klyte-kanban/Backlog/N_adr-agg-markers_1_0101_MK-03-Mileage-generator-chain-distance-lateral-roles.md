# [0101] MK-03-Mileage-generator-chain-distance-lateral-roles

**Developed by:** 

## Reference

RefsLibrary/2026101320_aggregate-owned-highway-markers/11-mileage-markers-sprint-roadmap.md MK-03; 07-lane-pose-and-width-apis.md; 03-generator-framework-and-mileage.md

## User Story

> Acting as **a Cities: Skylines 2 mod developer**, I want **a mileage generator that emits stable slots along the ADR chain with lateral roles**, so that I **desired marker placements match the locked algorithm before world spawn**.

---

## Background

Gate HasHighwayRoute and mileageEnabled. Walk ADRNameAggregateElement; AdrRoadAddressNumbering/HighwayNumberingContext. Emit 0 then interval multiples. Map to edge+curvePos. Expand Left/Right via LeftLimit/RightLimit or half-width+1m; MedianLeft/MedianRight on two-way+median (2m); one-way shoulders only.

---

## Definition of Ready (DoR)

- [ ] MK-02 reconcile registry exists
- [ ] RefsLibrary 07 lateral roles locked
- [ ] AdrRoadAddressNumbering helpers available

---

## Acceptance Criteria / Definition of Done (DoD)

- [ ] Mileage generator registered and CollectDesiredSlots honors highway+enabled gate
- [ ] Slots include chain distance 0 plus interval multiples within chain length
- [ ] Meters map to edge and curvePos on member walk
- [ ] Lateral roles Left/Right/MedianLeft/MedianRight per 07; up to 4 per chain-meter on two-way+median
- [ ] One-way emits Left+Right only
- [ ] Stable slot ids include lateralRole
- [ ] Interval uses meters; unit override field affects math when set (no UI)
- [ ] Compile succeeds after build verify or user build

---

## Implementation Notes

1. Spike exact median NetCompositionArea offset only if needed
2. Facing Y+180 for non-driven one-way side is MK-04 Transform work
3. Dry-run logging OK before MK-04 spawn

---

## Risk Assessment

| Risk | Likelihood | Mitigation |
|------|-----------|------------|
| Limit-lane detection wrong on some prefabs | medium | Fallback half-width+1m; optional live sampling in MK-09 |

---

## Related Tasks

### Depends on

- [0100] MK-02-Reconcile-skeleton-generator-registry

### Is dependent for



## Other Notes

Size L.
