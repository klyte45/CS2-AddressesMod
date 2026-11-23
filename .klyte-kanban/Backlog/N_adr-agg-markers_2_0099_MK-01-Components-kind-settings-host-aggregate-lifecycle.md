# [0099] MK-01-Components-kind-settings-host-aggregate-lifecycle

**Developed by:** 

## Reference

RefsLibrary/2026101320_aggregate-owned-highway-markers/11-mileage-markers-sprint-roadmap.md MK-01; 02-ownership-and-nonselect.md; 09-settings-units-and-addresses-tab.md

## User Story

> Acting as **a Cities: Skylines 2 mod developer**, I want **serializable aggregate marker ownership types plus a per-kind settings host and ensure/teardown on ADR aggregates**, so that I **generated mileage markers have a durable host and kind defaults without touching vanilla Aggregate**.

---

## Background

First task of epic adr-agg-markers (single-sprint catalog in RefsLibrary 11). Add AdrAggregateMarkerKind, ADRNameAggregateMarker buffer, ADRNameAggregateOwnedMarker, ADRNameAggregateMarkerRules (mileageEnabled default false, interval meters, unit override serialized no UI). EnsureMarkerRules + empty buffer on CreateAggregate; DestroyAggregate destroys buffered generated markers. New IDefaultSerializable kind-settings host (CUSTOM_N + two ints); not AdrModData; not AdrHighwayRoutesSystem. Prefab hard-coded later in MK-04.

---

## Definition of Ready (DoR)

- [ ] Highway reattach HW-* delivered (ADRNameAggregateHighwayData exists)
- [ ] ADR membership create/destroy stable
- [ ] RefsLibrary 11 MK-01 + 02/09 decisions locked
- [ ] Research PR-01…PR-10 closed

---

## Acceptance Criteria / Definition of Done (DoD)

- [ ] AdrAggregateMarkerKind enum with Mileage=0 and reserved values
- [ ] ADRNameAggregateMarker buffer with m_Marker, kind, stable slot (kind+meters+lateralRole)
- [ ] ADRNameAggregateOwnedMarker with m_Aggregate, kind, slot
- [ ] ADRNameAggregateMarkerRules with mileageEnabled default false, mileageIntervalMeters default 1000, mileageIntervalUnitOverride FollowGame/ForceKm/ForceMi; versioned reserve; no hide behavior
- [ ] EnsureMarkerRules + empty marker buffer on CreateAggregate; maintenance backfill
- [ ] DestroyAggregate destroys all buffered generated markers then clears buffer
- [ ] Kind settings IDefaultSerializable host stores CUSTOM_N + two ints; not AdrModData; not overloading AdrHighwayRoutesSystem
- [ ] Components ISerializable and registered like other ADR types
- [ ] Compile succeeds after kcs2m_build_verify or user build

---

## Implementation Notes

1. Add BelzontAdr/Components types per RefsLibrary 02/05/11
2. Wire EnsureMarkerRules beside EnsureHighwayData in AdrNameAggregateMembershipSystem
3. Teardown path must destroy generated marker entities before aggregate destroy
4. Always-present MarkerRules with defaults
5. Stable slot composite includes lateralRole
6. No SubObject as SoT; no picker/hide

---

## Risk Assessment

| Risk | Likelihood | Mitigation |
|------|-----------|------------|
| Kind settings host pattern diverges from vehicle-plate IDefaultSerializable | medium | Follow 09 audit; dedicated thin system |
| DestroyAggregate forgets generated markers | low | DoD teardown case; mirror membership destroy walk |

---

## Related Tasks

### Depends on



### Is dependent for



## Other Notes

Size M. Unblocks MK-02 and MK-07 setters.
