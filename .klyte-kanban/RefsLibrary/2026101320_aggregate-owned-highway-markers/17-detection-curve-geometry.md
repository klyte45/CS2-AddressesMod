# Detection — curve geometry (A-1a/b … A-5a/b)

*Registry: [16](16-ctb-warning-sign-registry.md) · Overview: [15](15-warning-sign-detection-overview.md) · PR-WS-01: [22](22-warning-sign-research-index.md)*

## Goal

Detect **sharp curve (A-1a/b)**, **gentle curve (A-2a/b)**, **winding road (A-3a/b)**, and **S-curve (A-5a/b)** on each **member edge** using Bezier / `EdgeGeometry` sampling. Emit **`CtbWarningSignCode`** per MBST mapping ([16](16-ctb-warning-sign-registry.md)).

## Prerequisites

| Piece | Use |
|-------|-----|
| `Game.Net.Curve` | `m_Length`, curve data on edge entity |
| `Game.Net.EdgeGeometry` | World-space geometry when `Curve` insufficient |
| `Colossal.Mathematics.MathUtils` | `Tangent`, `Position` along Bezier |
| [`AdrAggregateMarkerPoseUtil`](../../../BelzontAdr/Utils/AdrAggregateMarkerPoseUtil.cs) | Reference for sampling pattern |
| Chain orientation | [`AdrAggregateMarkerChainUtil`](../../../BelzontAdr/Utils/AdrAggregateMarkerChainUtil.cs) inverse walk |

## Out of scope

Spiral transition design, clothoid fit, superelevation, advisory speed computation.

---

## Algorithm

### 1. Sample heading along member edge

For edge `E` with length `L`:

1. Choose step `Δs` = clamp(`sampleStepMeters`, 5, L/4) — default **15 m**.
2. For `s = 0 … L` in steps:
   - Map `s` → curve parameter `t`.
   - `θ(s) = atan2(tangent.xz)` in world XZ.
3. Unwrap `θ` to avoid 2π jumps.

### 2. Per-segment metrics

On each edge compute:

| Metric | Definition |
|--------|------------|
| `Δθ_max` | max abs heading change over any contiguous sub-interval of length ≥ `minCurveLengthMeters` |
| `κ(s)` | `(θ(s+Δs) - θ(s)) / Δs` (finite difference) |
| `peakCount` | local maxima of `|κ|` above `κ_wind` within sliding window `W_wind` |
| `signChanges` | count of `κ` sign flips with `|κ| > κ_s` separated by &lt; `L_sMax` |

### 3. Classification (oriented chain)

| Code | Condition (all tunable) |
|------|-------------------------|
| **A-3a / A-3b** Winding | `peakCount ≥ windingPeaksMin` (≥ **3** per CTB) within member or merged span; tangents between successive curve peaks **&lt; 120 m**; **first turn left → A-3a**, **first turn right → A-3b** (chain orientation; invert with `isReversedSegment`) |
| **A-5a / A-5b** | `signChanges ≥ 1` and two peaks; **left → A-5a**, **right → A-5b** vs chain forward (invert with `isReversedSegment`) |
| **A-1a / A-1b** | `Δθ_max ≥ θ_sharp` OR `R ≤ R_sharp`; **left → A-1a**, **right → A-1b** |
| **A-2a / A-2b** | `θ_gentle ≤ Δθ_max < θ_sharp` and not winding / S; **left/right** same rule |
| (none) | Below `θ_gentle` |

**Turn sense:** compare initial turn direction at hazard entry using `θ(s)` vs chain orientation ([16](16-ctb-warning-sign-registry.md) A-1a = esquerda, A-1b = direita).

**Radius estimate:** `R ≈ 1 / max(|κ|)`; chord fallback `R ≈ L / Δθ` for short edges.

### 4. Span merge

Adjacent member edges with **same** code and continuous curvature class merge to **one** span: **start** at first edge entry, **end** at last edge exit along chain travel. Single raw candidate per span before chain post-process.

### 5. Condition anchor + extent

| Field | Value |
|-------|--------|
| `anchorKind` | `EdgeCurve` |
| `conditionAnchor` | Member edge entity at **span start** |
| `curvePos` | Start of hazard along **chain** direction on that edge |
| `conditionChainMeter` | Chain meter at **entry** |
| `conditionEndChainMeter` | Chain meter at **exit** of merged span (winding **A-3a/b**, long **A-2**/**A-1** runs); for single-point sharp curve on one edge, **equal** to `conditionChainMeter` |

### 6. Sign travel direction

Emit candidate for **oriented chain travel** into the curve (one sign per span per direction if dual carriageway warrants — v1: **drive-side shoulder only** same as road entrance: RHT → `Right`, LHT → `Left`; document optional second lateral in Later).

---

## Tunable constants

| Constant | Suggested | Role |
|----------|-----------|------|
| `sampleStepMeters` | 15 | Heading sample |
| `minCurveLengthMeters` | 25 | Ignore noise on tiny edges |
| `θ_sharp_deg` | 45 | A-1a/b |
| `θ_gentle_deg` | 15 | A-2a/b floor |
| `R_sharp_meters` | 120 | A-1a/b alternate |
| `κ_wind` | 0.02 rad/m | Winding peak threshold |
| `windingPeaksMin` | 3 | A-3a/b (MBST minimum curve count) |
| `windingTangentMaxMeters` | 120 | Tangentes entre curvas (CTB) |
| `W_wind_meters` | 200 | Winding window |
| `L_sMax_meters` | 150 | Max peak separation for A-5a/b |

---

## ECS / dirty

Re-run edge detectors when [`AdrNameAggregateMaintenanceSystem`](../../../BelzontAdr/Systems/AdrNameAggregateMaintenanceSystem.cs) dirties aggregate for member `Curve` / `EdgeGeometry` updates.

---

## Verified APIs (PR-WS-01) — **Closed**

See [23](23-warning-sign-verified-backend-apis.md) § PR-WS-01.

| Decision | Rule |
|----------|------|
| Primary κ / heading | Arc-length samples on `Curve.m_Bezier`; `θ = atan2(MathUtils.Tangent(…, t).xz)`; FD `κ ≈ Δθ/Δs` |
| `MathUtils.Curvature` | **Not used** (Bezier4x2 only) |
| `NetUtils.CalculateCurviness` | **Reference only** — not CTB span classification |

---

## Acceptance (doc)

- [x] PR-WS-01 closed — [23](23-warning-sign-verified-backend-apis.md)
- [ ] A-1a/b … A-5a/b + **A-3a/b** mapped; ids match [16](16-ctb-warning-sign-registry.md)
- [ ] Span merge + anchor fields specified
- [ ] Constants table present
- [ ] Lateral v1 rule stated

## Later

**A-4a/b** — *curva acentuada em “S”* (two **sharp** peaks, tangent &lt; 120 m) — distinct from **A-5a/b** (*curva em “S”* with gentler peaks); add enum rows when detector splits sharp S vs regular S  
MedianLeft/MedianRight duplicate signs on divided highways  
Dual carriageway opposite-direction curves