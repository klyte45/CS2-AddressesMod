**End time:** 2026-11-23 01:36 -0300
**Start time:** 2026-11-23 01:36 -0300
# [0105] MK-07-SIP-Road-Grouping-enable-interval-Addresses-kind-tab-i18n

**Developed by:** Auto <auto@kwyt.com.br>
## Reference

RefsLibrary/2026101320_aggregate-owned-highway-markers/11-mileage-markers-sprint-roadmap.md MK-07; 09-settings-units-and-addresses-tab.md

## User Story

> Acting as **a Cities: Skylines 2 player**, I want **to enable mileage markers and set interval from SIP/Road Grouping and edit per-kind WE defaults in Addresses settings**, so that I **I can opt in to procedural mileage posts and tune their layout without placing each marker**.

---

## Background

SIP + Road Grouping: mileageEnabled + interval (integer/half steps in global game km/mi); store meters via AdrRoadAddressNumbering. Unit override serializes, no UI. New Addresses root tab: mileage kind CUSTOM_N + two ints; dedicated binder. i18n via kcs2m_i18n_* only.

---

## Definition of Ready (DoR)

- [ ] MK-01 MarkerRules setters and kind settings host exist
- [ ] HighwayAggregateSettings / Addresses settings shell available
- [ ] RefsLibrary 09 UX locked

---

## Acceptance Criteria / Definition of Done (DoD)

- [x] SIP ADR highway block exposes mileage enable + interval (half steps, game units)
- [x] Road Grouping tool options parity for same fields
- [x] Per-aggregate unit override serializes with no UI
- [x] Addresses root tab edits mileage kind CUSTOM_N + two ints via dedicated binder
- [x] Writes dirty reconcile consumers
- [x] i18n via kcs2m_i18n_* only (no hand-edit locale CSV)
- [x] Frontend build succeeds for changed VUIO package

---

## Implementation Notes

1. Do not extend AdrHighwayRoutesSystem for kind settings
2. Reuse AdrRoadAddressNumbering unit helpers
3. HighwayAggregateSettings SIP+tool: mileageMarkersEnabled + interval half-steps
4. Addresses root tab aggregateMarkers + AggregateMarkerKindSettingsCmp
5. SelectInfoPanelService + AggregateMarkerKindService binders
6. i18n via kcs2m_i18n_master_append
7. Build verify OK

---

## Risk Assessment

| Risk | Likelihood | Mitigation |
|------|-----------|------------|
| Interval unit conversion mismatches mileage cards | low | Reuse existing ADR helpers |

---

## Related Tasks

### Depends on

- [0099] MK-01-Components-kind-settings-host-aggregate-lifecycle

### Is dependent for



## Other Notes

Size M. Can parallel MK-02…MK-06 after MK-01.
