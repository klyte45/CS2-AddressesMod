**End time:** 2026-11-24 23:33 -0300
**Start time:** 2026-11-24 23:31 -0300
# [0110] WS-02-Detector-utils-curve-junction-profile-proximity

**Developed by:** Composer 2.5 <auto@kwyt.com.br>
## Reference

RefsLibrary/2026101320_aggregate-owned-highway-markers/24-warning-sign-sprint-roadmap.md WS-02; 17-detection-curve-geometry.md; 18-detection-intersection-topology.md; 19-detection-profile-elevation.md; 20-detection-proximity-crossnet.md; 23-warning-sign-verified-backend-apis.md

## User Story

> Acting as **a Cities: Skylines 2 mod developer**, I want **stateless detector util libraries that emit raw warning-sign candidates along an oriented aggregate chain walk**, so that I **WS-03 generator and post-process can merge primitives without embedding detection algorithms in the reconcile path**.

---

## Background

Sprint B (doc 24): large spike before AdrAggregateMarkerWarningSignGenerator. No full generator yet — only AdrTrafficSignCurveUtil, AdrTrafficSignNodeUtil, AdrTrafficSignProfileUtil, AdrTrafficSignProximityUtil per docs 17–20. Reuse AdrNetKindUtil and chain/junction helpers from mileage/road-entrance stack. Constants from doc 23 where cited.

---

## Definition of Ready (DoR)

- [ ] [x] WS-01 delivered — [0108] types, slot v2, CTB map, catalog cap
- [ ] [x] MM + MK + EN milestones delivered
- [ ] [x] RefsLibrary 17–20 + 23 locked; PR-WS closed
- [ ] [x] kcs2m_build_verify green on feature/ctb-a after Sprint A

---

## Acceptance Criteria / Definition of Done (DoD)

- [x] AdrTrafficSignCurveUtil (doc 17): A-1a/b … A-5a/b; span merge; EdgeCurve anchors
- [x] AdrTrafficSignNodeUtil (doc 18): A-6, A-7a/b, A-8, A-9, A-12, A-13a/b; roads-only + two-way gates
- [x] AdrTrafficSignProfileUtil (doc 19): A-20a/b, A-21a–c, A-22, A-25, A-42a/b/c (A-21d/e optional defer)
- [x] AdrTrafficSignProximityUtil (doc 20): A-32b, A-33a/b, A-14, A-16, A-39, A-40; scan window + vehicle-type gates
- [x] Shared candidate shape: (signCode, anchor, conditionChainMeter, conditionEndChainMeter, travel context) per oriented member walk
- [x] Backend constants wired from doc 23 (speed m/s, Gate, Crosswalk, lane/track flags) where spec cites them
- [x] Util smoke via unit tests and/or dev-only logging; world entities optional
- [x] kcs2m_build_verify succeeds after changes
- [x] Do not change mileage or road-entrance algorithms

---

## Implementation Notes

1. Implement four util classes under BelzontAdr; no generator registration in this task
2. Curve util: winding/S-curve heuristics and merge spans per doc 17
3. Node util: junction topology, roundabout noise APIs from PR-WS-02 in doc 23
4. Profile util: grade, width, bridge, median detectors per doc 19
5. Proximity util: LC/tram/signals/school/crosswalk scan window per doc 20
6. Keep utils stateless; caller supplies oriented chain walk context
7. Coordinate enum codes only with CtbWarningSignCode from WS-01
8. BelzontAdr/Utils/TrafficSignDetection/: walk context, raw candidate contract, Curve/Node/Profile/Proximity utils + AdrTrafficSignDetectorUtil facade; kcs2m_build_verify green

---

## Risk Assessment

| Risk | Likelihood | Mitigation |
|------|-----------|------------|
| Util APIs churn before WS-03 merge contract | medium | Lock raw candidate tuple and document in util XML; WS-03 task consumes same shape |
| False positives on noisy junction geometry | medium | Dogfood logging + tunable constants; defer tuning backlog to WS-07 |

---

## Related Tasks

### Depends on

- [0108] WS-01-Types-component-slot-v2-rules-CTB-map-WarningSign-catalog-cap

### Is dependent for



### Is related to

- [0109] WS-05-AdrTrafficSignMarkerWEFn-PSL-groups-wedefault-smoke
