# v0.5.0r8 (27-DEC-26)

- Fixed compatibility issue with any mod that may delay the ending of the mod loading process.

## FROM v0.5.0r4 (27-DEC-26)
- **Mileage markers** (and placement along the same rules) now respect **position offsets** from your aggregate marker defaults, not only rotation.
- Fixed a **crash** when flipping a road’s travel direction quickly while many highway markers are on that network.
- Fixed slowdown while drawing roads
- **Mileage posts**, **road entrance signs**, and other shoulder-based highway markers should sit on the **correct side** again, including on **two-way** roads when a segment’s start/end is inverted relative to its neighbors.
- **Chain mileage** on highway groups that have **more than one chain** should follow the right orientation along each part of the group.
- The neighbor-city list in **regional settings** no longer extends past the bottom of the panel.
- **Automated warning signs** near junctions should pick the intended sign type more reliably when several hazards are close together.

## FROM v0.5.0r3  (06-DEC-26)

- Added more formulas to help when creating reassurance signs and mileage markers layouts on WE
- Making labels of highways do not show the direction if the segment is two-way

# v0.5.0r2  (03-DEC-26)

- Performance fixes

# v0.5.0r0 (02-DEC-26)

## New features

### Aggregate-owned mileage markers (highway ADR groups)

- Opt-in **mileage markers** along ADR name-aggregates that have a highway route: posts at **chain distance 0** and every configured interval along the aggregate chain.
- Placement respects road layout: shoulder roles **Left / Right**, and on two-way roads with a median up to **MedianLeft / MedianRight** (up to four posts per chain station on medians; one-way roads use shoulders only).
- Enable and set interval from the **highway aggregate panel** (selection info) and from **Road Grouping** tool options for the selected aggregate.
- Per-city **Addresses → aggregate marker defaults** tab: edit the mileage marker **Write Everywhere CUSTOM_N** layout (two integer fields) and choose between the mod’s default marker prop or a **custom placeable asset** (prefab picker, position/rotation offsets).
- When **Write Everywhere** is installed, generated posts resolve route and mileage text from the **owning aggregate** (not per-marker authorship). Kind defaults can drive CUSTOM_N for mod markers or custom assets.
- New internal stack: marker rules and buffers on aggregates, reconcile system, mileage generator, spawn via `K45_ADR_HighwayMarker` archetype (Secondary + Owner + Attached). Generated markers keep `Attached` for WE but are **excluded from vanilla AttachPositionSystem** so procedural poses are not re-snapped to placeable rules.
- Same proposal is planned to be applied to Railways in a future update, when railway register get available.

### Aggregate-owned road entrance markers (reassurance / highway ID signs)

- Opt-in **road entrance markers** on highway ADR aggregates: reassurance-style signs placed **300 m** down-chain from junctions where a **non-member** road meets the aggregate (drive-side shoulder; RHT → right, LHT → left).
- **Mileage-aware anchoring** when mileage posts exist in the junction window; **crossing suppression** avoids duplicate signs when another attachment falls in the scan range.
- Slots **discarded** when the target segment has no travel lane in the sign’s facing direction.
- Per-aggregate **Model 1 / 2 / 3** choice (or off) in the highway panel and Road Grouping; three global presets editable under Addresses (default assets: placeholder / EU / NA motorway sign props with −90° Y rotation; custom asset per slot supported).
- Product copy moved from “welcome sign” to **road entrance marker** in UI strings (rebranding pass).
- Shares the same reconcile, ownership, SIP non-select, and custom-asset machinery as mileage markers.

### Write Everywhere — PSL formulas and refresh

- Registers ADR **parameter sheet (PSL)** update groups when Write Everywhere is present (graceful no-op on older WE).
- **Highway route naming** group: formula hooks for road-marker parameters and highway-aware naming consumers.
- **Street address number ranges** for street plates moved behind WE **BuildingAddress** overridables (`AdrStreetAddressWEFn`), with edge range data maintained by `AdrEdgeAddressRangeSystem` / invalidation on aggregate membership changes.
- Marker parameter and membership changes trigger targeted PSL **refresh** for affected edges and entities.

### UI and frontend

- New **aggregate marker kind defaults** UI (mileage + three road-entrance preset cards): custom asset toggle, search, CUSTOM_N editor, rotation/offset fields; focus handling fixes in dense forms.
- **Highway aggregate settings** expanded: mileage enable/interval dropdown, road entrance enable/model dropdown, mileage override display fixes (km/mi not passed through game Length incorrectly).
- **Road Grouping** number cards updated for imperial milli-mile display and mileage-related fields.
- **vuio-commons** submodule bump (shared VUIO widgets/bindings).
- WE-related **markers settings** tab routing fix.

## Behavior changes

- **US units (imperial) addressing** — House numbers and highway chain distances no longer use yards. Distances use **milli-miles** (miles ÷ 1000), aligned with metric meter-style stepping. Road Grouping mileage cards and close-view span text use normalized mile formatting (including dense cards at one decimal mile).
- **Highway names in the game** — Roads linked to an ADR aggregate with a highway route prefer the **authored highway registry name** over vanilla segment names when the game resolves `GetName` / rendered road labels (unchanged manual placeable markers).
- **Generated vs manual highway markers** — Procedural aggregate-owned markers are **not** treated as player-placed RoadMark objects in the selection panel; manually placed highway markers keep full RoadMark options.

## Bug fixes

- Fixed regional map, it doesn't freezes the game anymore while loading
- Minor region editor stylesheet alignment (vuio commons path).
- Many bugs supressed by the changes from topics above.