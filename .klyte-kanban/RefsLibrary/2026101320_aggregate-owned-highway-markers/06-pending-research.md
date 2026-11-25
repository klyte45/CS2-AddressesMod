# Pending research (complement this pack)

*Pack: [00-README](00-README.md) · Research notes: [07](07-lane-pose-and-width-apis.md)–[10](10-we-facing-and-density.md)*

Original shallow draft listed PR-01…PR-10 as open. A kcs2m + in-repo research pass **closed** them into numbered notes; design docs [02](02-ownership-and-nonselect.md)–[05](05-change-map-and-mk-catalog.md) now cite verified facts instead of Research gap callouts.

| ID | Topic | Status | Finding note | Blocks |
|----|-------|--------|--------------|--------|
| PR-01 | Shoulder / median lane detection | **Closed** | [07](07-lane-pose-and-width-apis.md) — `LeftLimit`/`RightLimit` + `NetAreaFlags.Median`; roles Left/Right/MedianLeft/MedianRight | MK-03 |
| PR-02 | Half-width + 1 m fallback | **Closed** | [07](07-lane-pose-and-width-apis.md) — `NetCompositionData.m_Width` via `Composition.m_Edge` | MK-03 |
| PR-03 | Spawn archetype vs placeable | **Closed** | [08](08-spawn-secondary-and-sip.md) — reuse `K45_ADR_HighwayMarker` | MK-04 |
| PR-04 | Kind settings persistence | **Closed** | [09](09-settings-units-and-addresses-tab.md) — new `IDefaultSerializable` host; layout N + ints; prefab hard-coded | MK-01, MK-07 |
| PR-05 | Secondary / Owner / raycast | **Closed** (+ residual smoke) | [08](08-spawn-secondary-and-sip.md) — `Secondary`+`Owner(edge)`; DefaultTool may still hit mesh | MK-04, MK-05 |
| PR-06 | ADR SIP `RoadMark` path | **Closed** | [08](08-spawn-secondary-and-sip.md) — gate on owned-marker | MK-05 |
| PR-07 | Game distance unit APIs | **Closed** | [09](09-settings-units-and-addresses-tab.md) — `AdrRoadAddressNumbering` | MK-07 |
| PR-08 | Dual/lateral WE facing | **Closed** | [10](10-we-facing-and-density.md) — Transform per role; CUSTOM_N | MK-03, MK-04 |
| PR-09 | Addresses settings tab shell | **Closed** | [09](09-settings-units-and-addresses-tab.md) — new root tab + binder | MK-07 |
| PR-10 | WE performance / density | **Closed** (+ MK-09 smoke) | [10](10-we-facing-and-density.md) — PSL shipped; opt-in; no numeric cap | MK-09 |

## Residual (optional MK spikes — not open PR blockers)

- Live highway vs street prefab sampling for limit-lane / median presence.
- DefaultTool mesh-hit feel after Secondary spawn (acceptance only).
- Exact MedianLeft/MedianRight offset math from `NetCompositionArea` during MK-03.

## How to use

1. ~~Run research items~~ — done; see [07](07-lane-pose-and-width-apis.md)–[10](10-we-facing-and-density.md).
2. Design docs updated with verified facts.
3. PR rows marked **Closed** above.
4. Start MK coding when a coding sprint is explicitly requested (PR-01…PR-05 sufficient for MK-03–MK-05).

## MM preset catalog

**Delivered** in product — design [14](14-named-model-presets-up-to-20.md). **WS** is next; MM is not a blocker.

## Warning signs — PR-WS (closed)

**CTB warning sign** detection: [22-warning-sign-research-index.md](22-warning-sign-research-index.md) (PR-WS-01…**08** **Closed**). Verified APIs: [23-warning-sign-verified-backend-apis.md](23-warning-sign-verified-backend-apis.md). WS-03 detector implement may proceed.

## Out of scope for this list

- Product implementation itself (see [05](05-change-map-and-mk-catalog.md))
- Non-goals from [01](01-non-goals.md) (those are deliberate non-work, not research TODOs)
- Unrelated aggregation-pack backlog not tied to aggregate-owned markers
