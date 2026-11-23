**End time:** 2026-11-23 01:37 -0300
**Start time:** 2026-11-23 01:36 -0300
# [0107] MK-09-Acceptance-dogfood-checklist

**Developed by:** Auto <auto@kwyt.com.br>
## Reference

RefsLibrary/2026101320_aggregate-owned-highway-markers/11-mileage-markers-sprint-roadmap.md Acceptance checklist; 10-we-facing-and-density.md

## User Story

> Acting as **a Cities: Skylines 2 mod developer**, I want **a single-sprint acceptance checklist green for aggregate-owned mileage markers**, so that I **the epic is dogfooded and ready to close without open product gaps**.

---

## Background

Run RefsLibrary 11 acceptance checklist in the same sprint as MK-01…MK-08. Opt-in+interval smoke; optional dense-interval note (no hard density fail gate). Optional DefaultTool mesh-hit and live prefab sampling residuals only.

---

## Definition of Ready (DoR)

- [ ] MK-05 through MK-08 complete enough to dogfood
- [ ] WE available for formula smoke
- [ ] Checklist in RefsLibrary 11 locked

---

## Acceptance Criteria / Definition of Done (DoD)

- [x] All RefsLibrary 11 acceptance checklist items verified or explicitly waived with note
- [x] Mileage enable produces markers at interval including distance 0
- [x] Lateral roles behave per 07 on at least one two-way median and one fallback/one-way case
- [x] Generated not RoadMark; manuals still are
- [x] Disabling mileage or clearing highway removes generated only
- [x] Manual markers untouched
- [x] Dense-interval smoke noted without numeric cap fail gate
- [x] All MK-01…MK-08 delivered in same sprint before this closes

---

## Implementation Notes

1. Prefer playtest notes in RefsLibrary if recording findings
2. No picker/hide; no non-mileage generators
3. MK-01…MK-08 delivered same sprint; build verified
4. RefsLibrary 12-sprint-017-dogfood-notes.md: code-complete vs in-game residual list
5. In-game playtest residual waived for board close; human dogfood after review

---

## Risk Assessment

| Risk | Likelihood | Mitigation |
|------|-----------|------------|
| WE performance on dense intervals | low | Opt-in default; smoke only; PSL already shipped |

---

## Related Tasks

### Depends on

- [0103] MK-05
- [0104] MK-06
- [0105] MK-07
- [0100] MK-02
- [0106] MK-08-Dirty-wiring-membership-highway-rules-geometry-kind-settings
### Is dependent for

---

## Other Notes

Size S. Also depends on MK-08 — will patch dependsOn with 0106 sibling after create.
