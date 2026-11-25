# Warning sign detection — pending research (PR-WS)

*Pack: [15](15-warning-sign-detection-overview.md) · Parent index: [06](06-pending-research.md)*

Research for **WS-01…WS-07** (product **not started**; **MM delivered**) closes gaps before locking implement constants. Use **kcs2m** only — no raw Managed tree browsing per repo rules.

| ID | Topic | Status | Finding note | Blocks |
|----|-------|--------|--------------|--------|
| PR-WS-01 | Curve curvature / Bezier sampling APIs | **Open** | [17](17-detection-curve-geometry.md) — `MathUtils.Tangent` FD vs native | WS-02, WS-03 |
| PR-WS-02 | Roundabout vs intersection angle noise | **Open** | [18](18-detection-intersection-topology.md) — `Roundabout`, `NodeGeometry` | WS-03 |
| PR-WS-03 | Train crossing `Gate` / level-crossing components | **Open** | [20](20-detection-proximity-crossnet.md) — **A-40** only (no A-39 in CS2) | WS-03 |
| PR-WS-04 | Crosswalk ECS discovery | **Open** | [20](20-detection-proximity-crossnet.md) — **A-32a/b** split | WS-03 |
| PR-WS-05 | Speed class + `TrafficLights` coupling | **Open** | [20](20-detection-proximity-crossnet.md) — A-14 threshold | WS-03 |
| PR-WS-06 | School / education building query | **Open** | [20](20-detection-proximity-crossnet.md) — **A-33a/b** | WS-03 |
| PR-WS-07 | Speed → scale factor for global advisory default | **Open** | [16](16-ctb-warning-sign-registry.md) — `speedScale` source | WS-03 |
| PR-WS-08 | Lane / track allowed vehicle types per segment | **Open** | [20](20-detection-proximity-crossnet.md) — **A-40**, **A-16** crossing pairs | WS-03 |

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
kcs2m_backend_search pattern="struct Gate|LevelCrossing|Train" dlls=["Game.dll"]
kcs2m_backend_context dll=Game.dll file=Game/Net/Gate.cs (if present)
```

### PR-WS-08

```text
kcs2m_backend_search pattern="LaneFlags|TrackTypes|VehicleFlags" dlls=["Game.dll"]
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

1. Run recipes during **WS-07** (or early WS-02 spike).
2. Append **Closed** row + file:line citation to this table.
3. Mirror closed facts into 17–20 constant tables.
4. Do not block **doc pack** completion on closure — coding sprint blocks on WS-03 until 01/03/04/05/06 at minimum.

---

## Acceptance (doc)

- [ ] All PR-WS rows listed
- [ ] Recipes present
- [ ] Linked from [06](06-pending-research.md)