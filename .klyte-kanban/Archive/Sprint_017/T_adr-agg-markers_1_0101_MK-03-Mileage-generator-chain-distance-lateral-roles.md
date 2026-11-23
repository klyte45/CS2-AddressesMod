**End time:** 2026-11-23 01:34 -0300
**Start time:** 2026-11-23 01:34 -0300
# [0101] MK-03-Mileage-generator-chain-distance-lateral-roles

**Developed by:** Auto <auto@kwyt.com.br>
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

- [x] Mileage generator registered and CollectDesiredSlots honors highway+enabled gate
- [x] Slots include chain distance 0 plus interval multiples within chain length
- [x] Meters map to edge and curvePos on member walk
- [x] Lateral roles Left/Right/MedianLeft/MedianRight per 07; up to 4 per chain-meter on two-way+median
- [x] One-way emits Left+Right only
- [x] Stable slot ids include lateralRole
- [x] Interval uses meters; unit override field affects math when set (no UI)
- [x] Compile succeeds after build verify or user build

---

## Implementation Notes

1. Spike exact median NetCompositionArea offset only if needed
2. Facing Y+180 for non-driven one-way side is MK-04 Transform work
3. Dry-run logging OK before MK-04 spawn
4. AdrAggregateMarkerMileageGenerator + chain/pose utils; lateral roles per doc 07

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
