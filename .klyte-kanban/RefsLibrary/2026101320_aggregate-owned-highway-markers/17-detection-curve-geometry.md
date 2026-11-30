# Detection — curve geometry (A-1a/b … A-5a/b)

*Registry: [16](16-ctb-warning-sign-registry.md) · Overview: [15](15-warning-sign-detection-overview.md) · PR-WS-01: [22](22-warning-sign-research-index.md)*

## Goal

Detect **sharp curve (A-1a/b)**, **gentle curve (A-2a/b)**, **winding road (A-3a/b)**, **sharp S-curve (A-4a/b)**, and **S-curve (A-5a/b)** on the oriented aggregate chain using Bezier / `EdgeGeometry` heading samples. Emit **`CtbWarningSignCode`** per MBST mapping ([16](16-ctb-warning-sign-registry.md)).

Implementation: **`AdrTrafficSignCurveUtil`** — per-edge **curve episodes**, **chain grouping**, then **chain resolution** (not per-edge composite heuristics).

## Prerequisites

| Piece | Use |
|-------|-----|
| `Game.Net.Curve` | `m_Length`, curve data on edge entity |
| `Colossal.Mathematics.MathUtils` | `Tangent` along Bezier |
| Chain orientation | [`AdrTrafficSignMemberSegment`](../../../BelzontAdr/Utils/TrafficSignDetection/AdrTrafficSignDetectionTypes.cs) `IsReversedOnChain` |

## Out of scope

Spiral transition design, clothoid fit, superelevation, advisory speed computation, A-3 distance supplemental panel (noted below — v1 metadata only).

---

## Algorithm

### 1. Sample heading along member edge

For edge `E` with length `L`:

1. Step `Δs` = clamp(`sampleStepMeters`, 5, L/4) — default **15 m**.
2. For `s = 0 … L`: map `s` → `t`, `θ(s) = atan2(MathUtils.Tangent(…).xz)`.
3. Unwrap `θ`.

### 2. Curve episodes (per edge)

Finite-difference curvature `κ(s) = Δθ / Δs`.

| State | Rule |
|-------|------|
| Enter curve | `\|κ\| ≥ κ_enter` (default **1/450 rad/m**) |
| Exit curve | `\|κ\| < κ_exit` (default **1/600 rad/m**) for **2** consecutive samples |

Per episode:

| Metric | Definition |
|--------|------------|
| **R** | `1 / max(\|κ\|)` over the episode |
| **α** | Central deflection: `\|θ(end) − θ(start)\|` in degrees |
| **Turn** | Sign of net `Δθ` along **chain** travel (`t` flipped when `IsReversedOnChain` during sampling): `Δθ > 0` → **a** (left), `Δθ < 0` → **b** (right). **Flip** left/right when signable **one-way** traffic opposes +chain (`!TrafficFlowsWithIncreasingChain`). |

### 3. Single-curve classification (CONTRAN / MBST Vol. II)

| Result | Condition |
|--------|-----------|
| **Ignore** | `R ≥ 450 m` **or** `α < 4.5°` (30% of former 15°) |
| **A-1a / A-1b** (sharp) | `60 m < R < 120 m` and `α > 13.5°` (30% of 45°), **or** `R ≤ 60 m` and `α > 9°` (30% of 30°) |
| **A-2a / A-2b** (standard) | `120 m ≤ R < 450 m` and `α ≤ 45°`, **or** `60 m ≤ R < 120 m` and `9° ≤ α ≤ 13.5°` |

### 3b. Same-side coalesce (one physical curve)

After per-edge episodes are sorted, merge consecutive episodes that are the **same** turn:

| Rule | Detail |
|------|--------|
| Direction | Same `TurnLeft` (still one **A-*a** or **A-*b** family) |
| Tangent | `StartChain[next] − EndChain[prev] < curveChainTangentMaxMeters` |
| Class | Both legs signable (A-1 or A-2 per episode); combined `R = min(R_i)`, `α = Σ α_i` → one A-1/A-2 bucket |

**Gap-connected group:** all episodes linked by tangent gaps `< curveChainTangentMaxMeters`.

1. **Collapse** consecutive same-turn raw episodes into **legs** (one merged A-1/A-2 metric per leg).
2. If legs **fully alternate** (L-R-L…): try **dominant two-leg S** before A-3 — (a) outer-envelope S when interior legs negligible; (b) exactly **2** legs; (c) **L-R** first pair with remaining legs all negligible (κ exit wiggle often adds a same-side tail). Else **≥3** material alternating → A-3 (+ local A-1 where sharp). **A-4** when either leg is sharp; **A-5** when both legs are signable and neither is sharp-only mismatch (mixed sharp/standard → A-4).
3. If all legs **same** turn → one A-1/A-2 for the group.
4. **Mixed** patterns → scan legs for alternating runs (≥3 → A-3, pair → A-4/A-5); leftover same-turn runs → one A-1/A-2 each.

This yields A-4/A-5 for e.g. **L-L then R** inside one gap group (collapsed to **L|R**), instead of separate left and right singles.

### 4. CurveChain grouping (along chain)

Sort all **eligible** episodes (A-1 or A-2) by `StartChain` (post-coalesce list).

Group consecutive episodes into one **chain** when the straight tangent along the chain is **&lt; 140 m** (`curveChainTangentMaxMeters`):

```text
tangentGapMeters = episode[i+1].StartChain − episode[i].EndChain
```

`EndChain` is the **last in-curve** chain meter (last sample with `|κ| ≥ κ_enter` before exit hysteresis). `StartChain` is the **first in-curve** meter of the next episode. Cross-member gaps include the remainder of the upstream edge, any intermediate edges, and the approach on the downstream edge.

**Lane / composition splits:** when curved legs touch member segment ends and at least one joint along the connector has a **lane-count change** (same threshold as A-21 profile), subtract intermediate member lengths and end/start tails from the raw gap so one physical bend is not broken by CS2 edge re-segmentation.

**Left/right suffix (`a` / `b`)** for composite plates (**A-3**, **A-4**, **A-5**) = direction of the **first** curve in the chain.

### 5. Chain resolution

| Chain shape | Emit |
|-------------|------|
| **1 curve** | **A-1** or **A-2** at episode entry (span = episode) |
| **2 curves**, **alternating** left/right | **A-4a/b** if *at least one* curve is A-1; else **A-5a/b** if *both* are A-2; span = first entry → last exit |
| **≥ 3 curves**, **all alternating** | **A-3a/b** at **chain start** (span = full chain). **Suppress** all **A-1** and **A-2** on the **first leg along travel** (A-3 replaces them). **Keep** supplemental **A-1** before each **later** sharp curve; placement floor = **previous leg `EndChain`** (not upstream of prior curve end, even when that is closer than advisory) |
| **≥ 2 curves**, **not** all alternating | Fall back: emit **A-1 / A-2** per episode (no composite) |

**Alternating:** each adjacent pair has opposite `TurnLeft`.

**A-3 supplemental (Later):** if chain length **&gt; 500 m**, optional distance panel — constant `windingChainSupplementalMinMeters` only; generator not wired in v1.

### 6. Condition anchor + extent

| Field | Value |
|-------|--------|
| `anchorKind` | `EdgeCurve` |
| `conditionAnchor` | Member edge at **condition start** |
| `curvePos` | Normalized **t** at chain entry on that edge |
| `conditionChainMeter` | Chain meter at **traffic entry** (low chain when flow is +chain; high chain when one-way opposes +chain) |
| `conditionEndChainMeter` | Chain meter at **traffic exit** (composite/winding spans; reversed with entry when flow opposes +chain) |

### 7. Sign travel direction

Detection classifies **a/b** using headings along the **chain walk**, flipping turn sense on **one-way** segments where allowed travel is **opposite** +chain (start/end node via `EdgeAllowsTravel`). **Two-way** members emit **two** raw passes per condition (`AlongChain` and `AgainstChain`): opposite shoulder, reversed condition entry/exit, and mirrored a/b on the against pass (episode headings are not double-flipped on two-way).

Generation (**not** mileage / aggregate numbering):

| Road | Slots |
|------|--------|
| **One-way** | Single sign — travel direction **AlongChain** or **AgainstChain** whichever matches lane flow at the condition edge (`PlacementEdgeSupportsChainTravel`). Advisory upstream uses `condition − advisory` when travel increases chain meter, else `condition + advisory`. |
| **Two-way** | **Two detector passes** → one raw row per travel direction (`SignKey` includes `Travel`). Generator places **one** shoulder per raw (`EdgeCurve` only). Spacing redistribution applies the same way for **AlongChain** and **AgainstChain** rows (`TravelDirection` match). |

Lateral pose uses `GetDriveSideShoulderForChainTravel` (same as road-entrance markers).

**Advisory anchor:** always **condition start** (`conditionChainMeter` at curve entry), never curve exit. Upstream offset = `start − advisory` when travel increases chain meter, else `start + advisory`; `FinalizePlacedChainMeter` clamps so the sign never sits at or past hazard start in chain coordinates. **Oriented** chain meters already include `isInverseAggregate` (walk / `TryMapChainDistanceToEdge`); advisory must **not** re-apply inverse — `AlongChain` always increases meters, `AgainstChain` always decreases (`AdrTrafficSignPlacementFlowUtil.ChainMetersIncreaseWithTravelAtEdge`).

### 8. Post-process boundary

`AdrTrafficSignPostProcessUtil` **does not** drop or supersede **A-1 … A-5** against junction, profile, proximity, or other curve plates. Precedence applies only to **exact** duplicates (same code + anchor + travel + condition chain dm on `EdgeCurve`). Spacing redistribution may push ideal meters upstream; it must not remove curve candidates except the documented chain-too-short last resort in [16](16-ctb-warning-sign-registry.md).

---

## Tunable constants

| Constant | Default | Role |
|----------|---------|------|
| `sampleStepMeters` | 15 | Heading sample |
| `minCurveLengthMeters` | 25 | Skip tiny member edges |
| `alphaIgnoreDeg` | 4.5 | No sign below this deflection (30% of 15°) |
| `radiusNoSignMinMeters` | 450 | Ignore gentle radius |
| `radiusGentleMaxMeters` | 120 | A-1 / A-2 band boundary |
| `radiusA1MaxMeters` | 60 | Short-radius A-1 band |
| `alphaA1MinDeg` | 13.5 | Sharp mid-radius (30% of 45°) |
| `alphaA1MinAtShortRadiusDeg` | 9 | Sharp at R ≤ 60 m (30% of 30°) |
| `alphaA2MidBandMinDeg` | 9 | A-2 at 60–120 m (30% of 30°) |
| `alphaA2LongRadiusMaxDeg` | 45 | A-2 at 120–450 m (upper bound) |
| `curveChainTangentMaxMeters` | 140 | Max straight gap to chain curves |
| `windingChainSupplementalMinMeters` | 500 | Doc hook for A-3 supplemental |
| `kappaCurveEnterRadPerMeter` | 1/450 | Episode enter |
| `kappaCurveExitRadPerMeter` | 1/600 | Episode exit (hysteresis) |

---

## ECS / dirty

Re-run edge detectors when aggregate maintenance dirties member `Curve` / `EdgeGeometry`.

---

## Verified APIs (PR-WS-01) — **Closed**

See [23](23-warning-sign-verified-backend-apis.md) § PR-WS-01 — arc-length Bezier samples; `MathUtils.Curvature` not used.

---

## Acceptance (doc)

- [x] PR-WS-01 closed
- [x] A-1a/b … **A-5a/b** + **A-4a/b** mapped; ids match [16](16-ctb-warning-sign-registry.md)
- [x] Episode + chain + anchor fields specified
- [x] Constants table present
- [x] Lateral v1 rule stated

## Later

MedianLeft/MedianRight duplicate signs on divided highways  
Dual carriageway opposite-direction curves  
A-3 distance supplemental at generator