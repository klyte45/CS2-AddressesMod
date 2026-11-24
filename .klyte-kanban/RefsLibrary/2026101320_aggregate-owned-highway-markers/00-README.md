# Aggregate-owned highway mileage markers — design pack

*Drafted: 2026-10-13 · Research complemented: 2026-11-23 · Prerequisite pack: [2026090907_custom-road-name-aggregation](../2026090907_custom-road-name-aggregation/00-README.md) ([20](../2026090907_custom-road-name-aggregation/20-highway-reattach-on-adr-aggregates.md)–[21](../2026090907_custom-road-name-aggregation/21-highway-reattach-roadmap.md))*

Reference pack for **procedural ADR markers owned by highway A&N name-aggregates**. Product scope: **mileage markers** (delivered Sprint 017) and **road entrance markers** ([13](13-road-entrance-markers-design-and-roadmap.md)) on the same kind/generator foundation. **Named model presets (up to 20/kind)** are specified in [14](14-named-model-presets-up-to-20.md) (future MM sprint). Manual placeable highway markers **coexist**.

This pack is **documentation only**. It does **not** ship C# / VUIO / prefab / WE product code. Design docs plus verified Game/ADR/WE research notes ([07](07-lane-pose-and-width-apis.md)–[10](10-we-facing-and-density.md)) close the original PR-* gaps ([06](06-pending-research.md)). Product coding follows the **single-sprint** catalog in [11-mileage-markers-sprint-roadmap.md](11-mileage-markers-sprint-roadmap.md) (change map skeleton: [05](05-change-map-and-mk-catalog.md)); **kind preset catalog v2** in [14](14-named-model-presets-up-to-20.md). Kanban board items only when explicitly requested.

## Scope

| In scope (this pack) | Out of scope (this pack) |
|----------------------|--------------------------|
| Locked product decisions + architecture | Implementing MK-* product code |
| Non-goals already discussed in planning | Padding non-goals from unrelated aggregation backlog |
| Ownership / generator / coexistence / WE design | Live in-game prefab sampling (optional dogfood) |
| Change map + single-sprint MK-01…MK-09 catalog ([11](11-mileage-markers-sprint-roadmap.md)) | Creating Kanban board tasks / sprint via MCP |
| Verified research notes closing PR-01…PR-10 | Editing `i18n.csv` / shipping UI strings |

## Confirmed decisions

| Decision | Choice |
|----------|--------|
| Delivery of this pack | **Docs only**; MK coding = future sprint |
| Research depth | Initial shallow draft; **PR-01…PR-10 closed** in [07](07-lane-pose-and-width-apis.md)–[10](10-we-facing-and-density.md) |
| Generators | **Mileage** (shipped); **RoadEntrance** ([13](13-road-entrance-markers-design-and-roadmap.md)); foundation kind-pluggable |
| Manual markers | **Coexist** (object tool + marker SIP unchanged) |
| Host | ADR name-aggregate only — never vanilla `Aggregate` |
| Ownership | Sibling buffer + owned-marker component; spatial via `Attached`; `Owner` → **member edge** |
| Non-select | `Secondary` + `Owner(edge)`; SIP skips `RoadMark` when owned-marker present |
| Per-instance picker / hide | **Not in v1**; stable slot ids + exclusion hooks only — see [01](01-non-goals.md) |
| Mileage enable | Opt-in on aggregate (`mileageEnabled` default **false**) |
| Chain start slot | **Always** place marker at distance 0 + interval multiples |
| Interval UI (v1) | Integer or **half** steps; edit in **global game** km/mi; store meters |
| Per-aggregate km/mi override | Serialize on rules; used in reconcile; **no v1 UI** |
| Lateral pose | Roles **Left** / **Right** (`LeftLimit`/`RightLimit`, else half-width + 1 m); **MedianLeft** / **MedianRight** on two-way+median (**2 m** apart); one-way = shoulders only — [07](07-lane-pose-and-width-apis.md) |
| Kind defaults (shipped v1) | `IDefaultSerializable` host + `KindDefaults`; mileage single row; road entrance **3** slots — [09](09-settings-units-and-addresses-tab.md) |
| Kind presets (planned v2) | **1–20 named presets/kind**, `Hash128` link on aggregate rules — [14](14-named-model-presets-up-to-20.md) |
| WE | Required for useful display; CUSTOM_N from kind settings; resolve prefer owned-aggregate link — [10](10-we-facing-and-density.md) |

## Research depth

Original draft preferred decisions over exhaustive Game.dll investigation and flagged gaps in [06](06-pending-research.md). A follow-up research pass (kcs2m + in-repo) wrote [07](07-lane-pose-and-width-apis.md)–[10](10-we-facing-and-density.md) and replaced design-doc callouts with verified facts. Residual items (DefaultTool mesh hit smoke, live prefab sampling) are optional MK spikes, not open PR blockers.

## Reading order

1. [00-README.md](00-README.md) — this file (scope + locked decisions)
2. [01-non-goals.md](01-non-goals.md) — discussed non-goals only
3. [02-ownership-and-nonselect.md](02-ownership-and-nonselect.md) — buffers, Secondary + Owner, lifecycle, SIP
4. [03-generator-framework-and-mileage.md](03-generator-framework-and-mileage.md) — kinds, reconcile, mileage algorithm, lateral/units
5. [04-coexistence-and-we.md](04-coexistence-and-we.md) — manual vs generated; WE resolve; UX surfaces
6. [05-change-map-and-mk-catalog.md](05-change-map-and-mk-catalog.md) — file-level change map (skeleton)
7. [06-pending-research.md](06-pending-research.md) — PR-* status index (closed → research notes)
8. [07-lane-pose-and-width-apis.md](07-lane-pose-and-width-apis.md) — PR-01/02
9. [08-spawn-secondary-and-sip.md](08-spawn-secondary-and-sip.md) — PR-03/05/06
10. [09-settings-units-and-addresses-tab.md](09-settings-units-and-addresses-tab.md) — PR-04/07/09
11. [10-we-facing-and-density.md](10-we-facing-and-density.md) — PR-08/10
12. [11-mileage-markers-sprint-roadmap.md](11-mileage-markers-sprint-roadmap.md) — **single-sprint** MK-01…MK-09 detailed catalog
13. [13-road-entrance-markers-design-and-roadmap.md](13-road-entrance-markers-design-and-roadmap.md) — **road entrance** EN-01…EN-07 catalog
14. [14-named-model-presets-up-to-20.md](14-named-model-presets-up-to-20.md) — **named presets** MM-01…MM-08 catalog (supersedes index/slot model UX)

## Success criteria (this pack)

- [x] Folder exists under `.klyte-kanban/RefsLibrary/2026101320_aggregate-owned-highway-markers/`
- [x] README states docs-only
- [x] Non-goals doc limited to discussed points
- [x] Ownership, generators/mileage, coexistence/WE, change map + MK catalog written
- [x] Pending-research index + verified notes [07](07-lane-pose-and-width-apis.md)–[10](10-we-facing-and-density.md) close PR-01…PR-10
- [x] Single-sprint roadmap with detailed MK tasks ([11](11-mileage-markers-sprint-roadmap.md))
- [x] Named preset catalog doc ([14](14-named-model-presets-up-to-20.md))
- [ ] Product MK-* / MM-* code / board tasks — **explicitly not this pack**

## Related packs

- [2026090907_custom-road-name-aggregation](../2026090907_custom-road-name-aggregation/00-README.md) — ADR name-aggregates, highway reattach, membership lifecycle
