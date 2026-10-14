# Aggregate-owned highway mileage markers — design pack

*Drafted: 2026-10-13 · Depth: **shallow** (decisions + structure; deep Game/WE research deferred) · Prerequisite pack: [2026090907_custom-road-name-aggregation](../2026090907_custom-road-name-aggregation/00-README.md) ([20](../2026090907_custom-road-name-aggregation/20-highway-reattach-on-adr-aggregates.md)–[21](../2026090907_custom-road-name-aggregation/21-highway-reattach-roadmap.md))*

Reference pack for **procedural ADR markers owned by highway A&N name-aggregates**. v1 product scope is **mileage markers** only, on an extensible kind/generator foundation. Manual placeable highway markers **coexist**.

This pack is **documentation only**. It does **not** ship C# / VUIO / prefab / WE product code. Deep vanilla research is **not** completed in this batch — see [Research gap](#research-depth) callouts in each doc and the closing index [06-pending-research.md](06-pending-research.md). Product coding follows the MK catalog in [05-change-map-and-mk-catalog.md](05-change-map-and-mk-catalog.md) in a **future** sprint (Kanban board items only when explicitly requested).

## Scope

| In scope (this pack) | Out of scope (this pack) |
|----------------------|--------------------------|
| Locked product decisions + architecture | Implementing MK-* product code |
| Non-goals already discussed in planning | Padding non-goals from unrelated aggregation backlog |
| Ownership / generator / coexistence / WE design | Deep Game.dll lane / Secondary / spawn verification |
| Change map + MK-01…MK-09 roadmap for a future sprint | Creating Kanban board tasks / sprint via MCP |
| Pending-research index aggregating gaps | Closing those research gaps in this batch |
| Explicit **Research gap** callouts in design docs | Editing `i18n.csv` / shipping UI strings |

## Confirmed decisions

| Decision | Choice |
|----------|--------|
| Delivery of this pack | **Docs only**; MK coding = future sprint |
| Research depth | **Shallow**; gaps flagged + listed in [06](06-pending-research.md) |
| v1 generator | **Mileage only**; foundation kind-pluggable |
| Manual markers | **Coexist** (object tool + marker SIP unchanged) |
| Host | ADR name-aggregate only — never vanilla `Aggregate` |
| Ownership | Sibling buffer + owned-marker component (mirror edge membership); spatial via `Attached` |
| Non-select | Like prefab-belonging road props (`Secondary` + owned tag); not `RoadMark` SIP |
| Per-instance picker / hide | **Not in v1**; stable slot ids + exclusion hooks only — see [01](01-non-goals.md) |
| Mileage enable | Opt-in on aggregate (`mileageEnabled` default **false**) |
| Chain start slot | **Always** place marker at distance 0 + interval multiples |
| Interval UI (v1) | Integer or **half** steps; edit in **global game** km/mi; store meters |
| Per-aggregate km/mi override | Serialize on rules; used in reconcile; **no v1 UI** |
| Lateral pose | Both sides when shoulder/median detectable; median when present; else **half width + 1 m** per side |
| Kind defaults | Settings entity per `AdrAggregateMarkerKind` (WE layout N + two ints + prefab ref); Addresses **settings tab** in product v1 |
| WE | Required for useful display; resolve prefer owned-aggregate link |

## Research depth

This batch prefers **decision + architecture structure** over exhaustive Game.dll / WE investigation. When a design point needs deeper facts, docs use a **Research gap** callout (what is unknown, why it matters, suggested next step) instead of inventing unverified details. All gaps are aggregated in [06-pending-research.md](06-pending-research.md).

## Reading order

1. [00-README.md](00-README.md) — this file (scope + locked decisions)
2. [01-non-goals.md](01-non-goals.md) — discussed non-goals only
3. [02-ownership-and-nonselect.md](02-ownership-and-nonselect.md) — buffers, Secondary analogy, lifecycle
4. [03-generator-framework-and-mileage.md](03-generator-framework-and-mileage.md) — kinds, reconcile, mileage algorithm, lateral/units
5. [04-coexistence-and-we.md](04-coexistence-and-we.md) — manual vs generated; WE resolve; UX surfaces
6. [05-change-map-and-mk-catalog.md](05-change-map-and-mk-catalog.md) — file-level map + MK-01…MK-09 for future sprint
7. [06-pending-research.md](06-pending-research.md) — **closing** list of researches to complement this pack

## Success criteria (this pack)

- [x] Folder exists under `.klyte-kanban/RefsLibrary/2026101320_aggregate-owned-highway-markers/`
- [x] README states docs-only + shallow research
- [x] Non-goals doc limited to discussed points
- [x] Ownership, generators/mileage, coexistence/WE, change map + MK catalog written with gap callouts
- [x] Pending-research closing doc aggregates gaps
- [ ] Product MK-* code / board tasks — **explicitly not this pack**

## Related packs

- [2026090907_custom-road-name-aggregation](../2026090907_custom-road-name-aggregation/00-README.md) — ADR name-aggregates, highway reattach, membership lifecycle
