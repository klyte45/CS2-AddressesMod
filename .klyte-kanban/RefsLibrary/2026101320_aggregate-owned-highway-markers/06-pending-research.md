# Pending research (complement this pack)

*Pack: [00-README](00-README.md) · Aggregated from **Research gap** callouts in [02](02-ownership-and-nonselect.md)–[05](05-change-map-and-mk-catalog.md)*

This batch intentionally used **shallow** depth. Items below must be researched (or spiked during early MK tasks) before or alongside the future coding sprint. Prefer kcs2m backend MCP for Game.dll and in-repo reads for ADR/VUIO — do not invent APIs.

| ID | Topic | Why needed | Raised in | Suggested next step | Blocks |
|----|-------|------------|-----------|---------------------|--------|
| PR-01 | Shoulder / median lane detection on net edge prefabs | Primary lateral pose for mileage markers | [03](03-generator-framework-and-mileage.md) | `kcs2m_backend_search` for median/shoulder / `LaneFlags` / composition; sample highway vs street prefabs; write API table | MK-03 |
| PR-02 | Half-width + 1 m fallback reliability | Fallback when no median/shoulder | [03](03-generator-framework-and-mileage.md) | Find canonical edge/prefab half-width; test one-way / asymmetric / elevated | MK-03 |
| PR-03 | Spawn archetype vs placeable `K45_ADR_HighwayMarker` | Procedural create must get WE + attach right | [04](04-coexistence-and-we.md) | Trace object-tool apply component list; compare `SecondaryObjectSystem` create; minimum spawn recipe | MK-04 |
| PR-04 | Kind settings entity persistence pattern | Where per-kind WE layout/ints/prefab live across saves | [03](03-generator-framework-and-mileage.md) | Audit `HighwayData` registry / `AdrModData` / similar hosts; pick one pattern | MK-01, MK-07 |
| PR-05 | Secondary / Owner / default-tool raycast parity | Prefab-belonging road prop behavior | [02](02-ownership-and-nonselect.md) | `kcs2m_backend_search` Secondary + raycast filters; compare vanilla road sub-prop components | MK-04, MK-05 |
| PR-06 | ADR SIP `RoadMark` classification path | Gate generated markers out of marker SIP | [02](02-ownership-and-nonselect.md) | In-repo read `AdrSelectionInfoPanelSystem`; grep `RoadMark` / `ADRHighwayMarkerData` | MK-05 |
| PR-07 | Game distance unit (km/mi) APIs | Interval UI + override math | [03](03-generator-framework-and-mileage.md) | Grep in-repo mile/km helpers; kcs2m game settings if missing | MK-07 |
| PR-08 | Dual/lateral WE facing | Left/right/median may need rotation or param variants | [03](03-generator-framework-and-mileage.md) | Inspect placeable marker orientation vs `Attached`; WE default layout assumptions | MK-03, MK-04 |
| PR-09 | Addresses settings tab shell for per-kind defaults | MK-07 UX host | [04](04-coexistence-and-we.md) | Scan `k45_adr_vuio` settings tabs; highway register as template; binder surface choice | MK-07 |
| PR-10 | WE performance / density limits | Opt-in still can spawn many markers on long routes | [04](04-coexistence-and-we.md) | Coordinate BelzontWE roadmap; dense-interval smoke after spawn works | MK-09 |

## How to use

1. Run research items (or document findings in new numbered notes under this folder, e.g. `07-…`).
2. Update the raising design doc when a gap is closed (replace callout with verified facts).
3. Check off or strike rows here as done.
4. Start MK coding when PR-01…PR-05 are sufficiently closed for a confident MK-03–MK-05 spike (PR-06…PR-10 may parallelize).

## Out of scope for this list

- Product implementation itself (see [05](05-change-map-and-mk-catalog.md))
- Non-goals from [01](01-non-goals.md) (those are deliberate non-work, not research TODOs)
- Unrelated aggregation-pack backlog not tied to aggregate-owned markers
