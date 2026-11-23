# [0100] MK-02-Reconcile-skeleton-generator-registry

**Developed by:** 

## Reference

RefsLibrary/2026101320_aggregate-owned-highway-markers/11-mileage-markers-sprint-roadmap.md MK-02; 03-generator-framework-and-mileage.md

## User Story

> Acting as **a Cities: Skylines 2 mod developer**, I want **a dirty-driven reconcile system with a pluggable generator registry for aggregate-owned markers**, so that I **mileage and future kinds can share create/move/destroy without redesigning ownership**.

---

## Background

Add AdrAggregateMarkerReconcileSystem and generator strategy table (CollectDesiredSlots, ApplyVisualDefaults). Match buffer vs desired by stable slot id. Clear highwayDataId or mileageEnabled=false destroys Mileage siblings only; never touch manual markers. Mileage generator body filled in MK-03/MK-04.

---

## Definition of Ready (DoR)

- [ ] MK-01 components, MarkerRules, marker buffer, owned-marker, kind settings host exist
- [ ] RefsLibrary 11 MK-02 agreed

---

## Acceptance Criteria / Definition of Done (DoD)

- [ ] AdrAggregateMarkerReconcileSystem (or equivalent) exists and can run on dirty aggregates
- [ ] Generator registry/strategy interface supports CollectDesiredSlots and ApplyVisualDefaults
- [ ] Match by stable slot id with hooks for spawn/move/destroy
- [ ] Clearing highway or disabling mileage destroys Mileage kind siblings only
- [ ] Manual markers never destroyed by reconcile path
- [ ] Compile succeeds after build verify or user build

---

## Implementation Notes

1. Register only no-op or stub until MK-03 registers mileage
2. Wire enough dirty entry for MK-08 to expand
3. Membership teardown already destroys via MK-01

---

## Risk Assessment

| Risk | Likelihood | Mitigation |
|------|-----------|------------|
| Reconcile destroys manual placeable markers | medium | Only touch entities with ADRNameAggregateOwnedMarker / buffer entries |

---

## Related Tasks

### Depends on

- [0099] MK-01-Components-kind-settings-host-aggregate-lifecycle

### Is dependent for



## Other Notes

Size M.
