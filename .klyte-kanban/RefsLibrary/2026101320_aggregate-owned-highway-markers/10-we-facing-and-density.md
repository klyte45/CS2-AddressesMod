# WE facing and density (PR-08 / PR-10)

*Pack: [00-README](00-README.md) · Closes gaps in [03](03-generator-framework-and-mileage.md) and [04](04-coexistence-and-we.md) · Lateral roles: [07](07-lane-pose-and-width-apis.md)*

## Summary

Facing is **`Transform` rotation per lateral role** — not WE layout params. Default generated layout is **`CUSTOM_N` from kind settings**. WE Pseudo-Static Layouts (PSL) already shipped; v1 stays opt-in with **smoke-only** density acceptance (no numeric cap in docs).

## PR-08 — Dual / lateral facing

| Source | Behavior |
|--------|----------|
| `Attached` | Parent edge + curve t only — **no facing** |
| `Transform.m_Rotation` | Object forward; reconciler must set per role |
| Prefab mesh | Local Y ≈ −90° on placeable |
| WE default | Base/pylons `offsetRotation` **Y = 270°** relative to object |

Layout file: [`K45_ADR_HighwayMarker.wedefault.xml`](../../../BelzontAdr/WriteEverywhere/.Resources/layouts/PrefabDefaults/K45_ADR_HighwayMarker.wedefault.xml).

`ADRHighwayMarkerData.displayInformation` / `numericCustomParam1|2` are **layout/UI slots**, not left/right facing.

### Locked facing rules

- Per-role **Transform** only (Left / Right / MedianLeft / MedianRight).
- One-way: non-driven shoulder gets **Y +180°** ([07](07-lane-pose-and-width-apis.md)).
- MedianLeft / MedianRight: each faces its carriageway; **2 m** lateral separation.
- Kind defaults apply the **same** CUSTOM_N + ints to every role — **no** per-lateral layout variants in v1.

### Default layout stamp

Generated markers use **`CUSTOM_N` from per-kind settings** (same family as manual markers). **No** ORIGINAL / `GetHighwaySummary` dependency in v1 (current wedefault may lack ORIGINAL text nodes — do not block on that).

## PR-10 — Performance / density

| Source | Finding |
|--------|---------|
| BelzontWE changelog | **Pseudo-Static Layouts (PSL)** shipped — freeze after eval; refresh via update groups |
| Marker layout | Update group for road-marker params; ADR refreshes on Created/Updated + param writes |
| Product | `mileageEnabled` default **false**; default interval **1000 m** |
| Hard cap | **None** documented |

### Locked acceptance

- MK-09: **opt-in + interval smoke** after spawn works.
- **No numeric** markers/km or citywide max in pack docs until dogfood warrants it.
- Prefer layouts that freeze via PSL; refresh only when highway/params change.

## Status

**PR-08 / PR-10 closed** for MK-03/MK-04/MK-09 design.
