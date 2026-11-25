# Non-goals (discussed only)

*Pack: [00-README](00-README.md) · Update this file only when new non-goals are **explicitly agreed** in planning — not a dumping ground for every deferred idea from other packs.*

These are **product / epic** non-goals for the future mileage-markers coding wave. They do not expand the scope of this docs pack.

---

## 1. Generators beyond Mileage + RoadEntrance + WarningSign

**Out:** Exit **numbers** / full ramp signage, rail **signal** automation (distinct from **warning** signs at crossings), shields-as-generators, city-wide sign scan **without** aggregate host, and other kinds not in the marker pack roadmaps.

**Why:** Mileage + road entrance proved ownership + reconcile; **WarningSign** extends the same stack per [15](15-warning-sign-detection-overview.md) without redesigning buffers.

**In (documented):** **Mileage**, **RoadEntrance** ([13](13-road-entrance-markers-design-and-roadmap.md)), **`WarningSign`** ([15](15-warning-sign-detection-overview.md)–[22](22-warning-sign-research-index.md)). Further `AdrAggregateMarkerKind` values remain reserved for registry hooks only.

**Still out for WarningSign epic:** legal CTB compliance claims, third-party WE asset pack specs, non-highway aggregates, per-instance sign hide/picker.

---

## 2. Retiring player-placed markers

**Out:** Removing or disabling the placeable `K45_ADR_HighwayMarker` object tool, marker SIP (`RoadMark`), or forcing players onto generated-only markers.

**Why:** Manual markers remain the path for “something special *here*” and custom WE layouts. Generated markers are additive.

**In:** Coexistence matrix — see [04-coexistence-and-we.md](04-coexistence-and-we.md).

---

## 3. Per-instance picker / hide tool for generated markers

**Out:** Any world tool, Road Grouping pick mode, or SIP surface that selects a generated marker instance in v1 (including “hide this mileage post”).

**Why:** For mileage, the only credible per-click action is hide. That still costs raycast-through-Secondary, highlight, panel, exclusion persistence across reconcile/remap, and unhide UX — high complexity for little gain when aggregate enable/interval already controls density. A hide-shaped picker is also likely the **wrong** UX for future exits (ramp link, exit number, template).

**In (data only):** Stable **slot** ids on buffer / owned-marker; versioned room for hidden/excluded slots on rules (or sibling buffer) — **unimplemented** in v1 UI/reconcile. Revisit when a kind needs real per-instance authorship or dogfood demands hide. Prefer extending Road Grouping / aggregate SIP later over a brand-new standalone tool.

---

## 4. SIP / object-tool editing of generated markers

**Out:** Treating generated instances as editable `RoadMark` entities (pylon/display SIP, object-tool move/delete as authorship).

**Why:** Generated markers are aggregate-owned props; player controls are aggregate rules (enable + interval) and global per-kind defaults (Addresses settings tab). Default-tool click should behave like prefab-belonging road props, not free-standing markers.

**In:** Gate `AdrEntityType.RoadMark` / marker SIP when `ADRNameAggregateOwnedMarker` is present; reconciler owns pose/lifecycle.

---

## Explicitly not listed here

Items from the aggregation pack that were **not** discussed as non-goals for this feature (e.g. highway shields on world name labels, pre-reattach save migration) stay out of this file unless separately agreed.
