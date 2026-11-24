# Lane pose and width APIs (PR-01 / PR-02)

*Pack: [00-README](00-README.md) · Closes gaps raised in [03](03-generator-framework-and-mileage.md) · Product lateral roles locked via research pass*

## Summary

Game.dll has **no `Shoulder` lane/area flag**. Product “shoulder” maps to **`LaneFlags.LeftLimit` / `RightLimit`** on `NetCompositionLane` (with `LaneFlags.Road`). Median uses **`NetAreaFlags.Median`** on composition areas. Fallback half-width comes from **`NetCompositionData.m_Width`** via edge **`Composition.m_Edge`** (already used in ADR).

Lateral instances use stable roles: **`Left`**, **`Right`**, **`MedianLeft`**, **`MedianRight`** (up to **4** per chain-meter slot on two-way + median).

## Verified Game APIs

| Concern | Type / field | Notes |
|---------|--------------|-------|
| Composition handle on edge | `Game.Net.Composition` → `m_Edge`, `m_StartNode`, `m_EndNode` | Prefab composition entity holds buffers + width |
| Full width | `Game.Prefabs.NetCompositionData.m_Width` | ADR already reads this in [`AdrNameSystemOverrides`](../../../BelzontAdr/Overrides/AdrNameSystemOverrides.cs) and label placement jobs |
| Asymmetry | `NetCompositionData.m_MiddleOffset`, `m_WidthOffset` | Use when centering offsets |
| Elevated / tunnel | `CompositionFlags.General.Elevated` / `Tunnel` on `m_Flags` | Same width source still applies |
| Lane list | `DynamicBuffer<NetCompositionLane>` on composition | `m_Position`, `m_Flags` (`LaneFlags`), `m_Carriageway` |
| Outer / “shoulder” | `LaneFlags.Road` **and** `LaneFlags.LeftLimit` / `RightLimit` | Propagates to runtime `CarLaneFlags`; `LaneSystem` sets limit from outermost indices; `SecondaryObjectSystem` branches on those flags for roadside props |
| Carriageway strip | `DynamicBuffer<NetCompositionCarriageway>` | `m_Position`, `m_Width`, `m_Flags` — optional helper for twoway groups |
| Median strip | `DynamicBuffer<NetCompositionArea>` + `NetAreaFlags.Median` | Also `NetSectionFlags.Median`, `SubObjectFlags.OnMedian`, `CompositionFlags.General.WideMedian` |
| Twoway signal | `LaneFlags.Twoway` and/or invert groups across carriageways | Drive MedianLeft/MedianRight branch |

**Not present:** any `Shoulder` enum on net lanes/areas (gamepad “Shoulder” bindings only).

## Product lateral roles

| Role | Pose source | Facing |
|------|-------------|--------|
| **Left** | `SnapSegmentAreas` on buildable non-median, lowest `m_Position.x` | Invert → Left/Right of area tangent; **two-way always +180° Y**; one-way may +180° by drive side |
| **Right** | Same, highest `m_Position.x` | Same |
| **MedianLeft** | Halfway center→left border (`Position.x − Width/4`) | Opposite of game median (`−Right(tangent)`) |
| **MedianRight** | Halfway center→right border (`Position.x + Width/4`) | Game median default (`Right(tangent)`) — no blanket 180° |

Owned markers **keep** `Attached` (WE siblings). `AdrAttachPositionOverrides` excludes `ADRNameAggregateOwnedMarker` from `AttachPositionSystem`; pose comes from `AdrAggregateMarkerPoseUtil` snap.

### Instance counts per chain-meter slot

| Cross-section | Emit | Notes |
|---------------|------|-------|
| No usable limit lanes, no median | **Left**, **Right** | Fallback: `±(m_Width * 0.5f + 1f)` from centerline |
| Limits, **one-way** | **Left**, **Right** only | **No** MedianLeft/MedianRight. Any median treatment **aligns with shoulder** lines. Side without lanes in default travel direction → **Transform Y +180°** (only when **every** chain member is one-way; a one-way **link inside a two-way highway aggregate** uses **two-way shoulder facing** + `CheckSegmentReversion` so mileage markers match the rest of the chain) |
| Limits, **two-way**, no median | **Left**, **Right** | |
| Limits, **two-way**, **+ median** | **Left**, **Right**, **MedianLeft**, **MedianRight** | **4**; median pair halfway from center toward each strip border |

Stable slot composite includes **`lateralRole`** (`Left` / `Right` / `MedianLeft` / `MedianRight`, or packed index 0..3). See [03](03-generator-framework-and-mileage.md).

## Half-width fallback recipe (PR-02)

```text
composition = edge.Composition.m_Edge
width = NetCompositionData[composition].m_Width
offset = width * 0.5f + 1f
Left  → −offset (or left of m_MiddleOffset)
Right → +offset
```

Reliable for one-way, asymmetric, and elevated/tunnel nets **as long as** the edge has a valid `Composition` + `NetCompositionData` (same path ADR uses for road-prefix width). Optional dogfood: sample highway vs street prefabs in-game; not required to lock the API.

## Facing (cross-ref PR-08)

Pose facing is **`Transform.m_Rotation`** per role. `Attached` stores parent edge + curve t only. WE layout relative offset Y=270 — see [10](10-we-facing-and-density.md). No per-role `displayInformation` / numeric param variants for facing.

## Residual / optional follow-ups

- Live prefab sampling (highway vs street) to sanity-check limit-lane presence on common nets.
- Exact MedianLeft/MedianRight offset from `NetCompositionArea.m_Position` / `m_SnapPosition` vs centerline — spike during MK-03.

## Status

**PR-01 / PR-02 closed** for MK-03 design (API table + product roles locked).
