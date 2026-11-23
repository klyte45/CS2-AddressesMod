**End time:** 2026-11-23 01:36 -0300
**Start time:** 2026-11-23 01:36 -0300
# [0106] MK-08-Dirty-wiring-membership-highway-rules-geometry-kind-settings

**Developed by:** Auto <auto@kwyt.com.br>
## Reference

RefsLibrary/2026101320_aggregate-owned-highway-markers/11-mileage-markers-sprint-roadmap.md MK-08; 02-ownership-and-nonselect.md

## User Story

> Acting as **a Cities: Skylines 2 mod developer**, I want **marker reconcile to dirty from membership, highway, rules, geometry, and kind-settings changes**, so that I **generated markers stay coherent when roads or settings change**.

---

## Background

Dirty AdrAggregateMarkerReconcileSystem from membership add/remove/reorder/remap, highway data writes, marker-rules writes, kind-settings writes, member edge geometry updates. Clearing highway or disabling mileage removes generated Mileage only.

---

## Definition of Ready (DoR)

- [ ] MK-02 reconcile system exists
- [ ] Membership and maintenance systems available
- [ ] MarkerRules and kind settings write paths exist (MK-01/MK-07)

---

## Acceptance Criteria / Definition of Done (DoD)

- [x] Membership changes dirty marker reconcile
- [x] Highway data writes dirty marker reconcile
- [x] MarkerRules writes dirty marker reconcile
- [x] Kind-settings writes dirty marker reconcile
- [x] Member edge geometry updates dirty marker reconcile
- [x] Clearing highway or disabling mileage removes generated Mileage only
- [x] Manual markers never destroyed by reconcile
- [x] Compile succeeds after build verify or user build

---

## Implementation Notes

1. Hook AdrNameAggregateMembershipSystem and AdrNameAggregateMaintenanceSystem
2. Reuse same dirty bit/tag pattern as other ADR rules
3. EnsureNameDirty marks marker reconcile
4. SIP highway + marker-rules setters MarkAggregateMarkersDirty
5. Maintenance remaps dirty markers
6. Kind settings IsDirty consumed by reconcile

---

## Risk Assessment

| Risk | Likelihood | Mitigation |
|------|-----------|------------|
| Missed dirty source leaves stale poses | medium | DoD lists each source; smoke in MK-09 |

---

## Related Tasks

### Depends on

- [0100] MK-02-Reconcile-skeleton-generator-registry

### Is dependent for



## Other Notes

Size M.
