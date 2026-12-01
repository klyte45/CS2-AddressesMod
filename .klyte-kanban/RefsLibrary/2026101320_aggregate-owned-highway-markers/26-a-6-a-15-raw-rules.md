# Intersection & Priority Warning Rules (original rules from `CTB A-6` to `A-15` / `Vienna A, 17–21` & `B, 2`, expanded)

Considering a node as central point of connection of many segments, always considering the flow is coming from 180º azimuth relative to that node and the other two varies as below scenarios.

## Case 0: Node & edge features

### Case 0a: Direct flags

- Node has TrafficSign flag = A-14
- Node has Roundabout flag = A-12
- Incoming edge has a Stop sign flag = A-15 (300m before)
- Incoming edge has a crosswalk flag = A-32b (100m before)

### Implementation (Case 0a)

| Plate | Code |
|-------|------|
| A-12 / A-14 | `TryEmitCase0aFlags` at walk junction nodes — `Roundabout`, `TrafficLights` |
| A-15 | Stop lane on approach (`CarLaneFlags.Stop`); advisory **300 m** (`StopAheadAdvisoryMeters`) |
| A-32b | `CollectCrosswalksAtAggregateNodes` — **any** incident member edge (2, 3, …) at the node with `Crosswalk` on `Composition.m_*Node` → `NetCompositionData`; one emit per member approach + signable travel; **100 m** (`CrosswalkAdvisoryMeters`) |

### Case 0b: Dead-end node

When the current segment doesn't connect to any other segment with the same kind at the node, emit **A-45** at the **start of the member segment** immediately **after the last qualifying crossing** on the approach: **marked crosswalk** on node composition (Case 0a) **and** **≥3 connected legs** of the **aggregate net kind** (road, train, …). T‑junction crosswalks (two road legs) do **not** anchor placement. If there is no qualifying crossing on the approach, place at the **oriented chain start** of the walk. **Skip** nodes with `Game.Net.OutsideConnection` (map border / highway exit — not a cul-de-sac). **AgainstChain** approaches the oriented-low terminus: last crossing = first qualifying joint when scanning from the dead end upstream. **No fixed advisory distance** — only **min sign spacing** in post-process (do **not** clamp A-45 into advisory windows). Condition chain meter stays at the **dead-end node**; `PlacementMinChainMeter` carries the crossing placement target.

## Case 1: 2 segments resolution (all same kind)

### Case 1a: Lane count change

Considering Current Edge the one before the node and the Next Edge the one coming next, and according also to Appendix II methodology, every scenario is shown below for the values at `m_Connected*Count` (End for current, Start for next):

| Current Edge LeftLimit | Current Edge RightLimit | Current Edge other lanes | Next Edge LeftLimit | Next Edge RightLimit | Next Edge other lanes | Code  |
| ---------------------- | ----------------------- | ------------------------ | ------------------- | -------------------- | --------------------- | ----- |
| 0                      | 0                       | ≥ 1                      | *                   | *                    | *                     | A-21a |
| 0                      | ≥ 1                     | *                      | *                   | *                    | *                     | A-21b |
| ≥ 1                    | 0                       | *                      | *                   | *                    | *                     | A-21c |
| *                      | *                       | *                        | 0                   | ≥ 1                  |*                  | A-21d |
| *                      | *                       | *                        | ≥ 1                 | 0                    | *                   | A-21e |
| *                      | *                       | *                        | 0                   | 0                  | ≥ 1                    | A-21f |
| ≥ 1                    | ≥ 1                        | 0                     | *                   | *                    | *                     | A-42c |
| *                      | *                       | *                        | ≥ 1                 | ≥ 1                     | 0                  | A-42d |

`*` = Not important

### Implementation (Case 1a + chain travel)

| Step               | Code                                                                                                                                                                                         |
| ------------------ | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Two passes         | `TryEmitCase1JointPasses` — **AlongChain** gated on `prev` lanes; **AgainstChain** gated on `next` reverse lanes (`PlacementEdgeSupportsChainTravel`)                                        |
| Resolver           | `AdrTrafficSignDoc26Case1aLaneUtil.TryResolveCase1aPlate(..., travel)` — swaps current/next on Against; per-edge invert from `IsReversedOnChain`                                             |
| Case 1 joint emits | `TryEmitCase1JointPasses` for **1a/1b** and **A-22** — one raw row per signable travel; `Node` **anchor** at `prev.ChainEndMeters` + `ApproachMemberEdge` (same advisory contract as Case 2) |
| Shared helper      | `AdrTrafficSignChainGeometryUtil.ForEachSignableChainTravel` — also grade A-20, walk crosswalks, dead-end A-45, Case 5 road gate                                                             |

### Case 1b: Transition to two-way road

When the current segment is one-way incoming to the node and the outgoing segment is two way, emit A-25.

Shipped with Case 1a in `AdrTrafficSignDoc26Cases1LaneUtil.TryResolveCase1abPlate` (second array slot) via `AnalyzeCrossSection` one-way → two-way; same `TryEmitCase1JointPasses` gates as 1a.

### Case 1c: One-way median

When the current segment is one-way without median incoming to the node and the outgoing segment is one-way but has a median, emit A-42c.

Shipped in `TryResolveCase1abPlate` (third array slot) via composition `NetAreaFlags.Median` (not `CrossSection.HasMedian`, which zeroes one-way).

### Case 1d: Two-way median start

When the current segment is two-way without median incoming to the node and the outgoing segment is two-way with a median, emit A-42a.

Same third slot as 1c when outgoing is two-way.

### Case 1e: Two-way median end

When the current segment is two-way witht median incoming to the node and the outgoing segment is two-way without a median, emit A-42b.

Same third slot when both legs are two-way and median ends.

### Case 1f: Slope conditions

If the inclination between the common node and the end of next node is over ±6%, it shall emit a A-20 series sign ("a" for positive;"b" for negative.)
A chain of emissions between end node and start of a new steep slope on same signal is less than 200m, they shall be considered as one. 
The end of the condition is considered being the last end node of this aggregated chain. 
The chain detection algorithm shall be similar to used to detected curve chains (A-1/2 series transformed in A-3/4/5 series)

### Case 1g: Transition to narrow bridge/elevated segment

When the current segment is ground and next is elevated/bridge and the half-width of the elevated segment is smaller than the ground segment, emit A-22. By default placed 200m before the node.

### Implementation (Case 1g)

| Step | Code |
|------|------|
| Joint gate | Same as 1a — `IsDoc26Case1MemberJoint` at `TryGetJunctionBetweenSegments` |
| Ground `prev` | At chain **end**: deck offset < 6, not `Elevated`/`Tunnel` composition |
| Bridge `next` | At chain **start**: `CompositionFlags.General.Elevated` **or** deck offset ≥ 6 |
| Width | `TryGetCompositionHalfWidth` on both member edges; emit when bridge < ground |
| Travel | **AlongChain** only (approach on ground `prev`); **200 m** via `BridgeAdvisoryMeters` |

## Case 2: 3 segments resolution (all same kind)

### Case 2a: Two segments projects straight

Two of segments have its bezier control point pointing azimuth difference in range 180±10º departing node - being considered a straight. Always consider current segment coming from azimuth 180°. Consider α always being the 3rd segment exiting the common node - the one that is nearer to the current segment in azimuth degrees), when its end node point exiting the node points to azimuths below, it shall resolve into the signs:

| α range (between current and nearest azimuth from other segments) | Resolved plate |
| ----------------------------------------------------------------- | -------------- |
| (0,75]                                                            | A-10b          |
| (75,105)                                                          | A-7b           |
| [105,180)                                                         | A-13b          |
| (180,255]                                                         | A-13a          |
| (255,285)                                                         | A-7a           |
| [285,360)                                                         | A-10a          |
| both other segments are 90º±10º from current segment              | A-8            |

**Special case**: If A-7a and A-7b appears exactly on this sequence in less than 150m between them, so that entries are merged into a single A-11a to be placed where the A-7a should be placed. If the A-7b and A-7a swap positions, then use A-11b. If two A-7a: A-11c. If two A-7b: A-11d. Having 3 or more in sequence will generate a new A-11x sign on every combination - A-7a + A-7b + A-7a + A-7a will generate A-11a + A-11b + A-11c + `<void>` on the projected place (void means no sign on that pre-calculated place).

All segments having traffic flow **incoming** to the node shall receive the same sign a/b reversed, except on A-7x cases which the one incoming almost perpendicular shall receive the A-8 instead. Notice this rule is an **assertation rule**, shall not constrain one segment emission based on another segment emission, considering the special rule to detect the A-8 use case.

### Case 2b: All segments are well angled between them

Always set A-9 for all segments that have traffic incoming to the flow.

### Implementation (shipped — BelzontAdr)

| Step | Code |
|------|------|
| Azimuth per road leg at node | `Node.m_Position.xz` → `GetAngleToPoint(control.xz)` — start node → bezier **b**, end node → **c** ([`TryGetDoc26DepartingBezierAzimuthDegrees`](../../../BelzontAdr/Utils/TrafficSignDetection/AdrTrafficSignChainGeometryUtil.cs)) |
| Three-leg classifier | [`ResolveCase2PlateFromNodeAzimuths`](../../../BelzontAdr/Utils/TrafficSignDetection/AdrTrafficSignDoc26Util.cs) (approach + two other legs from `ConnectedEdge` order) |
| Wired from | `TryClassifyTopologyForApproach` when `CountRoadLegs == 3` |
| A-11 merge | `CoalesceStaggeredAndEmit` — paired A-7a/b within **150 m** along chain |

**Frame:** rotate azimuths so the approach sits at doc **180°** (`normalizationFactor = 540° − approachAzimuth`, mod 360°).

**2a vs 2b inside** `ResolveCase2PlateFromNodeAzimuths` (not a separate straight-pair pre-gate):

1. Both other legs nearly collinear with the approach → **A-9** (Y).
2. Approach + one other leg collinear → α table on the remaining leg (A-7 / A-10 / A-13 per signed branch angle).
3. The two other legs collinear (through road); approach is the stem → **A-8** or **A-13** by stem side (`min` outbound angle in rotated frame).
4. Otherwise → **A-9**.

Collinearity: `|angle| > 180° − θ` with tunable `Case2StraightAlignmentDeg` (**15°** default in [`AdrTrafficSignDetectorTunables`](../../../BelzontAdr/Utils/TrafficSignDetection/AdrTrafficSignDetectionTypes.cs)) — related to the spec’s 180±10° straight control wording but applied in the normalized approach frame.

**Assertion rule** (mirrored a/b on other incoming legs; A-8 on nearly perpendicular ingress): documented only — emissions are per approach pass, not cross-constrained.

## Case 3: 4 segments resolution (all same kind)

Always use A-6a (old A-6).

## Case 4: 5+ segments resoultion (all same kind)

Always use A-6b - a new code created here just for this situation (not a standard code, may be customized by player later)

## Case 5: Crossing with other kind of networks

Use these only when at least one of all other segments have same lane kind support of current lane (road/rail/tram) and at least one other have a lane kind that the current segment not, use the following:

| Current segment kind | Crossing segment kind | Resolved plate | Notes                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                             |
| -------------------- | --------------------- | -------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Road                 | Train Tracks          | A-39           | Only when the node doesn't have a SubObject that contains Game.Object.TrafficLight                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                |
| Road                 | Train Tracks          | A-40           | Only when the node does have a SubObject that contains Game.Object.TrafficLight                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                   |
| Road                 | Tram                  | A-16           | Dedicated tram tracks and/or tram-on-road SubLanes at the node. **Skip** when the approach edge itself has any tram-supporting SubLane (either flow). **A-50a/b deferred.** |
| Train Tracks         | Road or Tram          | A-39/A-40      | Same TrafficLight component rule                                                                                                                                                                                          |

On very mixed crossing, one of each pair current/crossing (considering different rows) can be emitted. It's the only case where more than one sign can be produced at same node

### Implementation (Case 5)

| Step | Code |
|------|------|
| Entry | `IsMixedKindJunction` — ≥2 distinct among Road/Train/Tram; **tram-on-road SubLanes count as Tram** |
| Same+foreign gate | `QualifiesCase5ForApproach` — ≥1 same-kind peer + foreign (`Train`/`Tram` kind **or** road tram-capability mismatch between legs) |
| A-39 / A-40 | Road or Train aggregate approach; **A-40** when node has a `Game.Objects.SubObject` with `Game.Objects.TrafficLight`; else **A-39** |
| A-16 | Road approach with dedicated tram and/or tram-on-road at node; **skip if approach has any tram SubLane** (either flow) (**A-50 deferred**) |
| Skip | Tram aggregates (no table row); approach edge already has tram SubLane |
| Emit | Per signable travel via topo upstream/downstream member + `ApproachMemberEdge` (multi-code OK at same node) |
| Advisory | A-16 / A-39 / A-40 → **75 m** (`MixedCrossingAdvisoryMeters`) |

# For all usages

- All roads have two passes to read the nodes, one to scan the aggregation edges 0 -> n and another backwards. Backward emitted signs shall be done only if the incoming edge have reversed lane, as well forward only if have forward lanes.
- The signs shall be projected 150m before the node except when explicit set to something else, considering the flow direction of current scan. If there are no lanes for the flow the sign should be placed, the distance may be shortened to be added in a segment that have a continuos chain of lanes arriving the target node.
- Angles, distances and other arbitrary attributes should be set as constant for future tunning needs.
- Placement minimal spacing against A-1~5 rules results shall be applied on a post process.

# Appendix I: Custom codes on this implementation

| Code | PT-BR name (MBST-like)|
|-----|------------------------|
|A-6b | Cruzamento complexo de vias|
| A-11c | Junções sucessivas à esquerda |
| A-11d | Junções sucessivas à direita |
| A-42d | Fim de pista dividida |

**NOTE:** A-6a is the old/original A-6 from MBST. A-49a/b and A-50a/b deferred (not shipped).

# Appendix II: Determine kind of road and lanes

In a segment, the presence of some components determines the main kind of that edge:

| Component struct | Kind related|
|------------------|-----------|
| `Game.Net.Road`    | Road |
| `Game.Net.TrainTrack` | Train |
| `Game.Net.TramTrack` | Tram |

## Getting actual vehicle lanes

Knowing the main kind, we can easily find the items at `Game.Net.SubLane` that refers to an actual vehicle-usable lane. The `m_pathMethod` property is the one that define combining with the Kind related of the above table:

- Roads have `m_pathMethod` containing Road
- Trains and Tram have `m_pathMethod` containing Track

Notice that `m_pathMethod` is a flag field. To confirm the actual kind of vehicle accepted on each lane, it's needed to go into the `PrefabRef` inside the `m_SubLane` entity and on that Ref look at `Game.Prefabs.TrackLaneData`, field `m_TrackTypes`. This way you can know if a road does support tram (A-16 / shared-corridor skip).

## Verifying lane connection to nodes

Some edges have more than one sublane for each full lane. To find the right lanes that connects to the start or end node, check Game.Edge.Lane component:

- `m_EdgeDelta.x` = 0: Connects to start node
- `m_EdgeDelta.y` = 1: Connects to end node

So you will see some sublanes covering whole edge but sometimes they won't.

The other two fields shows if the lanes are really being connected:

- `m_ConnectedStartCount`: If it's 0, it's a new lane
- `m_ConnectedEndCount`: If it's 0, this lane is ending on this segment

So it can tell if the lane will merge or is a split product, indicating a **lane counting change**

## How discover the lanes at rightmost or leftmost

Looking at `Game.Net.CarLane` at sublane entity, m_Flags have two flags that determine their position:

- RightLimit for right-most lane
- LeftLimit for left-most lane

If none of these flags are found, so that's a middle lane.