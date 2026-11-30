**End time:** 2026-11-25 00:23 -0300
**Start time:** 2026-11-25 00:23 -0300
# [0116] WS-07-Dirty-wiring-acceptance-dogfood-checklist

**Developed by:** Composer 2.5 <auto@kwyt.com.br>
## Reference

RefsLibrary/2026101320_aggregate-owned-highway-markers/24-warning-sign-sprint-roadmap.md WS-07; 15-warning-sign-detection-overview.md; 17-detection-curve-geometry.md; 18-detection-intersection-topology.md; 19-detection-profile-elevation.md; 20-detection-proximity-crossnet.md

## User Story

> Acting as **a Cities: Skylines 2 mod developer**, I want **dirty-source wiring and doc 17–20 acceptance rows exercised on real highway aggregates**, so that I **warning signs refresh coherently after binding/geometry edits and detector families are dogfood-validated before epic close**.

---

## Background

Sprint D (doc 24): closing task after WS-04 and WS-06. Expand dirty invalidation for CTB map, catalog, member geometry, composition/elevation, proximity window per doc 15. Run superficial dogfood matrix per detector family; document tuning backlog; bump detectorRevision when constants change.

---

## Definition of Ready (DoR)

- [ ] [x] WS-03 delivered — [0113] generator
- [ ] [x] WS-04 + WS-06 backlog ready — [0114]/[0115]
- [ ] [x] WS-02 delivered — [0110] detector utils
- [ ] [x] PR-WS closed — doc 23

---

## Acceptance Criteria / Definition of Done (DoD)

- [x] Dirty sources: CTB map, catalog, member geometry, composition/elevation, proximity window invalidate WarningSign per doc 15
- [x] Dogfood: one smoke per detector family 17–20 on real aggregate
- [x] Precedence spot-check (e.g. A-12 vs A-6); spacing clamp on short chain
- [x] Rail/tram nodes emit A-39/A-40/A-16 vs A-6 family where applicable
- [x] Document known false positives / tuning backlog in task or RefsLibrary note
- [x] Bump detectorRevision when detection constants change
- [x] kcs2m_build_verify succeeds after changes
- [x] Epic product acceptance checklist in doc 24 exercised

---

## Implementation Notes

1. Wire dirty hooks in aggregate marker rules + geometry systems consistent with mileage/entrance
2. Reuse dev logging from WS-02 where helpful
3. detectorRevision on ADRTrafficSignMarkerData when tunables change
4. Do not change detector algorithms beyond wiring/tuning constants
5. Coordinate with WS-04 reconcile refresh paths

---

## Risk Assessment

| Risk | Likelihood | Mitigation |
|------|-----------|------------|
| Incomplete dirty coverage leaves stale signs | medium | Cross-check doc 15 dirty table; manual test matrix in DoD |
| Dogfood finds large tuning backlog | medium | Log backlog; defer non-blockers to Later in doc 24 |

---

## Related Tasks

### Depends on



### Is dependent for


