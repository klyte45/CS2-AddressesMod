# [0102] MK-04-Spawn-despawn-pose-Attached-Secondary-Owner-CUSTOM-N

**Developed by:** 

## Reference

RefsLibrary/2026101320_aggregate-owned-highway-markers/11-mileage-markers-sprint-roadmap.md MK-04; 08-spawn-secondary-and-sip.md; 10-we-facing-and-density.md

## User Story

> Acting as **a Cities: Skylines 2 mod developer**, I want **reconciler spawn and pose generated markers from the highway marker prefab with Secondary and Owner**, so that I **mileage markers appear in-world with correct facing and WE-ready stamps**.

---

## Background

Create from K45_ADR_HighwayMarker archetype. PrefabRef, Transform with per-role facing, Attached edge+t, Secondary+Owner(member edge), ADRNameAggregateOwnedMarker, buffer append. Stamp ADRHighwayMarkerData CUSTOM_N+ints; refresh WE/PSL. Do not use edge SubObject as SoT.

---

## Definition of Ready (DoR)

- [ ] MK-03 desired slots algorithm works
- [ ] RefsLibrary 08 spawn recipe locked
- [ ] Kind settings host readable for CUSTOM_N

---

## Acceptance Criteria / Definition of Done (DoD)

- [ ] Missing slots spawn entities from K45_ADR_HighwayMarker archetype
- [ ] Extras destroyed; moves update Attached and Transform
- [ ] Secondary + Owner(member edge) + owned-marker on each generated entity
- [ ] ADRHighwayMarkerData Initialized with CUSTOM_N and two ints from kind settings; WE/PSL refreshed
- [ ] Transform facing per lateral role; one-way non-driven Y+180
- [ ] Edge SubObject not used as source of truth
- [ ] Markers visible in world when mileage enabled on a highway ADR aggregate
- [ ] Compile succeeds after build verify or user build

---

## Implementation Notes

1. Same CUSTOM_N for all roles
2. Reuse placeable prefab; no second prefab in v1

---

## Risk Assessment

| Risk | Likelihood | Mitigation |
|------|-----------|------------|
| WE does not bind on procedural create | medium | Follow 08 recipe; PrefabRef+Transform+PSL refresh |

---

## Related Tasks

### Depends on

- [0100] MK-02
- [0099] MK-01
- [0101] MK-03-Mileage-generator-chain-distance-lateral-roles
### Is dependent for

---

## Other Notes

Size L. Depends on MK-03 slots; set depends after MK-03 id known — will patch.
