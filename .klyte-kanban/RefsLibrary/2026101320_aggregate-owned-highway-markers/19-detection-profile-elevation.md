# Detection — profile and elevation (A-20a/b, A-21a…e, A-22, A-25, A-42a/b/c)

*Registry: [16](16-ctb-warning-sign-registry.md) · Overview: [15](15-warning-sign-detection-overview.md)*

## Goal

Detect **steep grade**, **lane narrowing**, **bridge/narrow bridge**, **two-way transition**, and **median (central reserve) start/end** along the oriented member walk using composition, elevation, and cross-section analysis.

## Prerequisites

- `Game.Net.Elevation` on member edges
- `NetCompositionLane` / `NetCompositionData` on composition edge
- [`AnalyzeCrossSection`](../../../BelzontAdr/Utils/AdrAggregateMarkerPoseUtil.cs) (`HasMedian`, `IsOneWay`)
- Elevation precedent: [`AdrNameSystemOverrides`](../../../BelzontAdr/Overrides/AdrNameSystemOverrides.cs) (`m_Elevation[0] >= 6` bridge-ish)

## Scope rule

Evaluate on **member edges only**; transitions at interior member boundaries **and** at nodes between consecutive buffer elements.

---

## A-20a / A-20b Steep grade

For each member edge (or node-to-node span):

1. Read start/end Y from `Elevation` or `EdgeGeometry` endpoints (prefer net elevation buffer).
2. `ΔX_horiz` = horizontal length from `Curve.m_Length` (or geometry).
3. `gradePercent = 100 × ΔY / ΔX_horiz`.
4. If `gradePercent ≥ gradeSteepPercent` → **A-20b** (*aclive acentuado*); if `≤ -gradeSteepPercent` → **A-20a** (*declive acentuado*) — CTB letter vs slope sign must match [16](16-ctb-warning-sign-registry.md).
5. **Anchor:** `EdgeCurve` at chain-forward entry to span; set **`conditionEndChainMeter`** at span exit when grade exceeds threshold along multiple edges (else equal to entry).

| Constant | Suggested |
|----------|-----------|
| `gradeSteepPercent` | 8 |

---

## A-21a / A-21b / A-21c Narrowing (v1)

Between consecutive member edges `Eᵢ → Eᵢ₊₁` (or composition upgrade on same entity):

1. Count **road** lanes (same filters as pose util) → `nᵢ`, `nᵢ₊₁` per side where applicable.
2. Compare `NetCompositionData.m_Width` and lateral lane loss vs chain-forward **left** / **right** shoulder.
3. If width or lanes drop by ≥ threshold → condition at **start** of `Eᵢ₊₁` and emit **`CtbWarningSignCode`**:
   - **Both sides** narrow → **A-21a**
   - **Left** narrows only → **A-21b**
   - **Right** narrows only → **A-21c**
4. **Anchor:** edge + `t=0` chain-forward.

| Constant | Suggested |
|----------|-----------|
| `laneDropMin` | 1 |
| `widthDropMinMeters` | 1.5 |

## A-21d / A-21e Widening (Later)

Same walk for `nᵢ₊₁ > nᵢ` or width gain on one side → **A-21d** (left) / **A-21e** (right). Enum rows in [16](16-ctb-warning-sign-registry.md); v1 detector may omit until lane-side widening heuristic is reliable.

---

## A-22 Bridge / narrow bridge

If `Elevation.m_Elevation[0] ≥ elevationBridgeMin` (tunable; start **6** per ADR precedent) **or** composition flags indicate elevated deck:

1. Emit at approach to span start.
2. If width below `bridgeNarrowWidthMeters` → same code (distinction optional sub-code later).

| Constant | Suggested |
|----------|-----------|
| `elevationBridgeMin` | 6 |
| `bridgeNarrowWidthMeters` | 6.0 |

---

## A-25 One-way → two-way

Walk oriented chain; at edge boundary where `IsOneWay` transitions `true → false`:

1. Emit on first **two-way** edge (condition at start).
2. **Anchor:** `EdgeCurve` / chain meter.

Inverse (two-way → one-way) is out of v1 unless CTB variant added later.

---

## A-42a / A-42b / A-42c — pista dupla vs pista dividida (MBST)

### A-42a / A-42b (*início* / *fim de pista dupla*)

**Two-way** member walk only (`!CrossSection.IsOneWay` on approach span):

1. Opposite directions **start** being separated by median / barrier → **A-42a** at transition (condition at start of divided two-way span).
2. That separation **ends** → **A-42b** at transition (condition at start of undivided two-way span).

Heuristic: `HasMedian` false→true / true→false while member remains two-way ([`AnalyzeCrossSection`](../../../BelzontAdr/Utils/AdrAggregateMarkerPoseUtil.cs)).

### A-42c (*pista dividida*)

**Same travel direction** begins to be split by median / obstacle (MBST: fluxos de **mesmo sentido**).

1. Prefer **one-way** member edges (motorway / single carriageway leg): at boundary where divided same-direction layout **starts** (`HasMedian` or composition split appears; **no** opposing-flow separation story).
2. If member is two-way, emit **A-42c** only when the transition is a **same-direction** divide (e.g. auxiliary lanes break out) — **not** when the change is solely opposite-flow separation (that stays **A-42a**).
3. **Anchor:** `EdgeCurve` at chain-forward entry to divided segment.

| Constant | Suggested |
|----------|-----------|
| `sameDirectionDivideMinLanes` | 2 |

**Coexistence:** At one chain meter, **A-42a** and **A-42c** should not both fire for the same travel direction; prefer **A-42a** when two-way opposing separation is detected, else **A-42c** on one-way divide start.

---

## ECS / dirty

Composition upgrades, elevation edits, lane reconfiguration → maintenance dirty → re-run profile detectors on affected aggregate.

---

## Acceptance (doc)

- [ ] Each code has anchor + condition chain rule
- [ ] Bridge threshold cites ADR precedent
- [ ] Member-only scope stated
- [ ] **A-42a/b** vs **A-42c** disambiguation documented

## Later

Vertical crest/sag separate codes
Tunnel portal heuristics