# [0103] MK-05-Non-select-SIP-object-tool-gates

**Developed by:** 

## Reference

RefsLibrary/2026101320_aggregate-owned-highway-markers/11-mileage-markers-sprint-roadmap.md MK-05; 08-spawn-secondary-and-sip.md; 01-non-goals.md

## User Story

> Acting as **a Cities: Skylines 2 player**, I want **generated mileage markers to not open RoadMark marker options when clicked**, so that I **I edit aggregate rules instead of treating procedural props as placeable markers**.

---

## Background

Gate AdrSelectionInfoPanelSystem GetEntityOptions: RoadMark only if ADRHighwayMarkerData and not ADRNameAggregateOwnedMarker. No picker/hide UI. DefaultTool residual mesh hit is MK-09 smoke only.

---

## Definition of Ready (DoR)

- [ ] MK-04 owned-marker present on generated entities
- [ ] RefsLibrary 08 SIP gate snippet locked

---

## Acceptance Criteria / Definition of Done (DoD)

- [ ] GetEntityOptions adds RoadMark only when ADRHighwayMarkerData present AND ADRNameAggregateOwnedMarker absent
- [ ] Manual placeable markers still get RoadMark
- [ ] No generated-marker picker or hide UI shipped
- [ ] Object tool does not treat generated as player-authored placeables
- [ ] Compile succeeds after build verify or user build

---

## Implementation Notes

1. One-condition gate in AdrSelectionInfoPanelSystem
2. No Harmony invent for DefaultTool

---

## Risk Assessment

| Risk | Likelihood | Mitigation |
|------|-----------|------------|
| DefaultTool still highlights mesh | medium | Accept for v1; note in MK-09 smoke |

---

## Related Tasks

### Depends on

- [0102] MK-04-Spawn-despawn-pose-Attached-Secondary-Owner-CUSTOM-N

### Is dependent for



## Other Notes

Size M.
