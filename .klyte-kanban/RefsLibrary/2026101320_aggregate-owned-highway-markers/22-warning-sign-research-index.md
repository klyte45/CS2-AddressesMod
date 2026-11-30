# Warning sign detection — pending research (PR-WS)

*Pack: [15](15-warning-sign-detection-overview.md) · Parent index: [06](06-pending-research.md) · Findings: [23](23-warning-sign-verified-backend-apis.md)*

Research for **WS-01…WS-07** closes gaps before locking implement constants. **kcs2m only** — no raw Managed tree browsing per repo rules.

| ID | Topic | Status | Finding note | Blocks |
|----|-------|--------|--------------|--------|
| PR-WS-01 | Curve curvature / Bezier sampling APIs | **Closed** | [23](23-warning-sign-verified-backend-apis.md) § PR-WS-01 — `Curve` + `MathUtils.Tangent` FD; `CalculateCurviness` ref-only | WS-02, WS-03 |
| PR-WS-02 | Roundabout vs intersection angle noise | **Closed** | [23](23-warning-sign-verified-backend-apis.md) § PR-WS-02 — `Roundabout`, `NodeGeometry.m_Offset` | WS-03 |
| PR-WS-03 | Train crossing `Gate` / level-crossing components | **Closed** | [23](23-warning-sign-verified-backend-apis.md) § PR-WS-03 — `Gate` → A-40; LC w/o `Gate` → A-39 | WS-03 |
| PR-WS-04 | Crosswalk ECS discovery | **Closed** | [23](23-warning-sign-verified-backend-apis.md) § PR-WS-04 — `CompositionFlags.Crosswalk`; v1 **A-32b** only | WS-03 |
| PR-WS-05 | Speed class + `TrafficLights` coupling | **Closed** | [23](23-warning-sign-verified-backend-apis.md) § PR-WS-05 — `CarLane.m_SpeedLimit` m/s; 70 kph = 19.44 m/s | WS-03 |
| PR-WS-06 | School / education building query | **Closed** | [23](23-warning-sign-verified-backend-apis.md) § PR-WS-06 — `Game.Buildings.School` | WS-03 |
| PR-WS-07 | Speed → scale factor for global advisory default | **Closed** | [23](23-warning-sign-verified-backend-apis.md) § PR-WS-07 — `speedRef` / `speedDesignMax` locked in [16](16-ctb-warning-sign-registry.md) | WS-03 |
| PR-WS-08 | Lane / track allowed vehicle types per segment | **Closed** | [23](23-warning-sign-verified-backend-apis.md) § PR-WS-08 — `LaneFlags.Road`, `TrackData.m_TrackType` | WS-03 |

---

## kcs2m call recipes

### PR-WS-01

```text
kcs2m_backend_search pattern="struct Curve" dlls=["Game.dll"]
kcs2m_backend_context dll=Game.dll file=Game/Net/Curve.cs line=<hit>
kcs2m_backend_search pattern="Tangent" dlls=["Colossal.Mathematics.dll","Game.dll"] head_limit=20
```

### PR-WS-02

```text
kcs2m_backend_search pattern="Roundabout|NodeGeometry" dlls=["Game.dll"]
```

### PR-WS-03

```text
kcs2m_backend_search pattern="struct Gate|LevelCrossing" dlls=["Game.dll"]
kcs2m_backend_context dll=Game.dll file=Game/Net/Gate.cs (if present)
```

### PR-WS-08

```text
kcs2m_backend_search pattern="LaneFlags|TrackTypes" dlls=["Game.dll"]
kcs2m_backend_context dll=Game.dll file=Game/Net/LaneFlags.cs (or lane / track type hit)
```

Validate: road member has car lanes; train edge has train trafic; tram edge has tram — pair with [`AdrNetKindUtil`](../../../BelzontAdr/Utils/AdrNetKind.cs).

### PR-WS-04

```text
kcs2m_backend_search pattern="Crosswalk|Pedestrian" dlls=["Game.dll"]
```

### PR-WS-05

```text
kcs2m_backend_search pattern="TrafficLights|SpeedLimit" dlls=["Game.dll"]
kcs2m_backend_context on NetCompositionData speed fields
```

### PR-WS-06

```text
kcs2m_backend_search pattern="School" dlls=["Game.dll"]
```

### PR-WS-07

```text
kcs2m_backend_search pattern="m_MaxSpeed|Speed" dlls=["Game.dll"] pathFilter=Net
```

---

## How to use

1. ~~Run recipes during WS-07~~ — **done** ([23](23-warning-sign-verified-backend-apis.md)).
2. Rows above **Closed** with citations.
3. Facts mirrored in [17](17-detection-curve-geometry.md) (curves), [26](26-a-6-a-15-raw-rules.md) (non-curve; Case 2 uses `GetAngleToPoint` azimuths), [16](16-ctb-warning-sign-registry.md).
4. WS-03 detector tuning unblocked.

---

## Acceptance (doc)

- [x] All PR-WS rows listed
- [x] Recipes present
- [x] Linked from [06](06-pending-research.md)