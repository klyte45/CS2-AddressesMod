# Exits and interchanges in Addresses & Names

## What the player marks

One junction represents a place. Its name, optional note and ramp membership are shared by all the roads that meet there. A route has its own reference distance and exit number at that place. A divided highway can have a group per carriageway and still show one number. Two different highways can show different numbers for the same interchange.

In the supplied valley example, use the red circles as the limits on the through roads. Pick both sides of each divided highway separately when they are separate A&N groups. The red lines are the expected connecting roads. Follow the actual connections through the loops, underpasses and tunnel approaches. A crossing in the screenshot alone supplies no evidence of a connection. The screenshot does not expose the game's network IDs, group membership, distances or lane directions.

## From a road to a junction

1. Group the through roads with Road Grouping. Assign at least one group to a highway in the Addresses panel. Leave the connecting roads outside A&N groups.
2. Open **Road Grouping → Exits & interchanges → Mark exit or interchange** with no active road selection. The same action appears in a registered highway's settings. Normal fork, join, drag and pin gestures are suspended. A highlighted node shows the current snap target.
3. Click the first and last nodes on one group. The range includes every node in between. Click the same node twice for a single attachment. Repeat on another group, including any grouped cross street, then add other carriageways. Either endpoint can be a shared node. The second click resolves the common group. If both endpoints share more than one group, click on the intended approach segment close to the node to break the tie.
4. Inspect through ranges in green and prospective ramps in yellow. **Range preview** shows the selected approach intervals, number of distinct nodes, ramp segment count and any blocking issue. Use × to remove a specific range. For an existing marking, **Apply changes** returns to the selected information panel with the updated counts. **Discard changes**, Escape or switching tools leaves the saved ranges intact.
5. Enter a name, optionally annotate it and confirm. The mod rechecks the preview against live entities. A changed ramp set needs another review. Only the saved ramps lose their street-name labels. The map gets a single clickable junction name.

### Correcting individual ramp segments

Finish selecting at least two ranges, then hold **Ctrl** and point at the pavement between nodes. The hover preview switches from a node to a single road segment. These gestures apply while marking or editing junctions.

| Gesture | Effect |
| --- | --- |
| Ctrl + left-click | Add the clicked ungrouped road segment, including an ordinary road omitted by the highway filter. |
| Ctrl + right-click | Remove the clicked ramp segment. Adjacent segments keep their membership. |
| Right-click or **Undo** | Cancel a pending endpoint, undo the last segment edit since the last range change, or drop the last range. |

Repeated clicks in the same direction leave the segment unchanged. Grouped roads and additions claimed by another junction are protected. Ctrl-click never changes the road group itself. Each selected range must still have a ramp contact. If the automatic search found no path, manually added segments must provide a connection between groups. Review the yellow roads before saving, since an explicit addition can extend the marking beyond the automatic paths.

The preview recalculates the count and first contacts after each change. Changing a range recomputes the automatic set and reapplies the individual choices. Only saving changes ramp ownership, road labels and numbering. Reopening a saved marking restores its manual choices.

## Which roads count

Resolve the endpoints against the same oriented chains as the mod's mileage markers. Both endpoints must be on one continuous chain. Refuse a disconnected or ambiguous range. At least two different road groups must participate. At least one must resolve to a live highway registry entry. One registered route gives the marking the type **Exit**. Two or more distinct registered routes give it the type **Interchange**. A grouped local street participates in selection without acquiring an exit number.

Ranges may share nodes. They may never claim the same through segment twice, even in opposite click orders. A shared node counts once in the overall total and once on each approach, with that approach's own mileage. A path from a shared node to another physical node can belong to different groups. A loop back to the same node never qualifies. Sharing a node alone does not create a ramp.

### T-shaped interchanges

The last visible section before a highway splits can end one segment short of the actual fork. If a registered range has no ungrouped road connection, check the next node on each side. Extend only to a unique chain endpoint exactly one segment away with one grouped road in the same group and at least two ungrouped highway-rule branches. Never cross another group, skip an intermediate node or choose between two possible forks.

The extra through segment stays green and protected. Keep the exact picked endpoints and node count. Show the actual connection mileage after an arrow in the range row and use it when computing the exit's mileage and label position. Selecting the fork explicitly also works.

Start from every node in the selected ranges and walk incident road edges in either direction. Only permanent road edges with no A&N membership are candidates. A vanilla aggregate is normal for an ungrouped road. Encountering a grouped road ends the walk at that node. An unselected grouped node cannot serve as a destination. Neither proximity nor the direction of vehicle travel determines connectivity.

Keep the union of simple paths between different selected groups. A shortest-path search would drop longer flyovers. A flood fill alone would take side streets and dangling loops. Collapse selected boundary nodes to a virtual vertex, retaining the group of each incidence, and split the graph into vertex-biconnected blocks. A block incident to the virtual vertex qualifies if its incidences span different groups. Handle direct edges between selected nodes separately. Track edges by identity so parallel links survive. The search takes linear time and space in the candidate graph.

Every range must touch the result. Reject an empty result or a ramp already owned by another junction. A street grid can contain genuine alternate paths, so review the yellow preview before saving.

### Large ungrouped street networks

The ordinary search accepts up to 1,024 candidate segments, including mixed road types. On reaching a 1,025th segment, discard the entire walk and retry from **all** selected nodes. In this second pass an ungrouped edge must have `RoadFlags.UseHighwayRules` on its prefab's `RoadData` before the search can cross it. The selected groups can still include a local street. The same boundary and path tests apply, including longer alternate flyovers. Choosing ranges in a different order cannot change the eligible edges.

When a selected highway ends at a fork, including a fork inferred above, the highway-only retry also stops at unselected intersections with at least two non-highway road segments. On S-5/S-2 this keeps the two curves and excludes the straight roads that meet at a surface intersection. An explicitly selected cross street is still a valid destination.

The preview explains when only highway-rule ramps are highlighted. Check the yellow paths before saving. The second pass also has a 1,024-segment limit to bound work and recursion. If it overflows, has no path, or fails to serve a range, saving stays blocked. Narrow the ranges or group surrounding through streets to isolate the desired ramps. The mod never uses a truncated search as the result. Saving rechecks both the filter and the preview membership. Loading a marking checks only its confirmed segments.

## Mileage and numbering

1. Reuse `AdrAggregateOrientedChainUtil` and `AdrRoadAddressNumbering`. Orient each chain from the end nearer its reference point. At each selected node, add the chain's continuous offset and the lengths of preceding curves. Apply the group's authored baseline and reverse-counting sign. Retain raw signed metres for comparisons.
2. Intersect each selected range with endpoints of the accepted ramp edges. Take the **lowest mileage at an actual connection** across every range belonging to the same registry ID. A wider selection cannot move the mileage unless it includes another ramp. Route direction and click order do not decide which connection comes first.
3. Sort each highway independently by that reference value, breaking exact ties by saved junction ID. Recalculate after an insertion, deletion, route change, membership edit or mileage change. A saved name and note survive renumbering. A junction awaiting repair stays accessible and is excluded from numbering until repaired.
4. **Sequential** is the default for every highway, including in older cities. Assign ordinal numbers 1, 2, 3, … in increasing mileage order, counting each junction once on a route. The city saves only explicit **By distance** overrides. That mode uses the junction's distance in the city's active unit, rounded to one decimal with ties to even. Equal rounded values receive A, B, …, Z, AA in unrounded mileage order. Changing display units changes distance-based identifiers. Sequential identifiers are independent of display units.
5. Divide by 1,000 for kilometres or 1,609.344 for miles. Show mileage to one decimal. A tie at 12.25 km displays as 12.2 km and a tie at 12.35 km as 12.4 km. The game stores single-precision metres. Compare the half-tenth in the same precision before rounding to avoid nudging a value such as 1.25 mi upward.

**Example.** On A-4, the player selects a range beginning at 11.0 km. Its first ramp touches at 12.48 km. The opposite carriageway's first connection is at 12.61 km. The A-4 reference is 12.48 km, displayed as 12.5 km. Six earlier junctions make this exit 7 in sequential mode. B-1 uses its own reference, 8.31 km. An earlier B-1 junction at 8.29 km rounds to the same tenth, so distance mode assigns this junction 8.3B.

## Management surfaces

- **Map** — Centre the name over the actual attachment nodes, 12 m above the highest contact. Draw the text with the base game's district font, material, visibility mask, and overlay camera rules. No park content or simulated district is needed. The UI receives only transparent click targets projected from the text's line bounds. Hovering outlines the active ramps. Leaving the label, hiding it, selecting it or entering the picker releases the highlight.
- **Size and zoom** — Use 70% of the district name size. The ramp network's horizontal bounding box supplies the area for the game's small-district adjustment. Stop increasing world size at a camera distance of 1,470 m. Fade in from 70 to 140 m and out from 4,200 to 4,550 m. Mouse targets follow the same scaling and disappear at the edges of the fade.
- **Visibility** — The global **Show junction names outside this tool** checkbox appears in Road Grouping before and after selecting a road. It defaults to on and is stored in mod settings. Turning it off limits names to Road Grouping. Photo mode, hidden district names and range picking still suppress names and mouse targets.
- **Highlight ownership** — In `ModificationEnd` before `RequiredBatchesSystem`, add `Highlighted` and `BatchesUpdated` to missing ramp edges as the vanilla road tool does. Only remove highlights added by this junction. Hand off any edges now included in the game's temporary road aggregate to its normal cleanup. Recheck tags while hovering because vanilla cleanup can also finish after the pointer enters the junction label. The range picker continues to use its own green and yellow preview.
- **Selected information** — Click the floating name to select a marked ramp. A tool that supplies a ramp as the selected entity uses the same lookup. In standard map view the pavement itself may be unselectable. The existing Addresses & Names section opens an **Exit or interchange** foldout. Each highway has its own **Exit number** and **Mileage** rows. These rows are the only place exit numbers appear. Edit the shared name and note, change ranges or remove the marking here.
- **Highway** — Show the same saved record under each participating highway in the registry and the selected group's highway settings. Sort name-only rows by that highway's reference mileage. The numbering selector affects only that route. Choose a row to edit the name, note or ranges, or choose **Show details** to inspect the number in selected information. Removal requires confirmation because the marking is shared.
- **Road Grouping** — Open an existing record for range editing, including recovery after road reconstruction. Keep the previous marking intact until the edit is confirmed.

Example with fictional values

```text
Map                      A-4 · Exits & interchanges
  Valley Junction          [Sequential] [By distance]
                           Quarry Road           ›
                           Valley Junction       ›

Selected information → Addresses & Names → Exit or interchange
  Interchange                         16 ramp segments
  A-4
    Exit number                                      7
    Mileage                                    12.5 km
  B-1
    Exit number                                   8.3B
    Mileage                                     8.3 km
  Name           [Valley Junction                    ]
  Note           [Southbound access                  ]
  [Save]  [Edit ranges]  [Remove]  [Cancel]
```

## State and compatibility

The versioned city record stores the name, note, stable ID, last map anchor, group and endpoint entities, confirmed automatic paths and route numbering preferences. Version 1 adds two entity lists per junction for manual inclusions and exclusions. Version 0 records load with both lists empty. Colossal entity serialization handles references on load. Cities without junction data start empty. Drafts, undo history, projected coordinates, numbers and the ramp lookup are transient. Use a separate save slot if you want to return to a build with the older reader.

The mod rebuilds the transient `ADRJunctionRamp` components after loading. The vanilla-aggregate label placement job skips marked edges and temporary previews of those edges. Existing road naming, address ordering, arrows, marker props and lane types remain intact. Removing the marking restores normal label placement.

Membership, registry and geometry changes invalidate the derived data. The road maintenance system forwards the game's replacement links for previously approved ramps. Once per second the mod also checks the selected nodes, group assignments, highway registrations and ramp references, including references that were missing on the last pass. This lets an undo restore a marking without reopening its panel.

| Change | Result |
| --- | --- |
| A branch disappears but each range still has a connection | Count and mark only surviving paths. Recalculate the map position, first contacts and route numbers. Keep confirmed references so a restored branch can be recognized. |
| A selected range can no longer be resolved or has no ramp contact | Keep the record, name, note and last map position for repair. Show zero active ramps, restore road labels, and exclude the junction from numbering. |
| One of two highway registrations disappears | Treat its surviving road groups as local approaches. Keep the other highway's number and mileage and display the marking as an exit. |
| The last registered route disappears | Flag the junction for repair. Clear its active ramp tags, numbers and mileage until a route is assigned again. |
| A road is rebuilt without a known replacement link | Use **Edit ranges** to review the new paths. The mod never adds an unrelated nearby road based on proximity. |

Use the citywide Road Grouping list to repair a record when its highway or selection host no longer exists. Selecting new endpoints and applying the edit replaces the old set of confirmed ramps.

## Automated checks

Run `pwsh -NoProfile -File tests/Run-JunctionTests.ps1` from the repository root. This compiles the production graph and numbering code with no game dependency. It compares all 32,768 undirected simple graphs on six nodes with a separate exhaustive path enumerator, first with a single owner per boundary node and again with two shared nodes. A 19-node selection tests the exact search limit, mixed roads, highway-only recovery, reversed selection and a second overflow. Additional cases cover adjacent forks, the S-5/S-2 surface detour, shared nodes and returning loops, parallel ramps, disconnected approaches, a multi-level valley layout, carriageway deduplication, route-specific ordering, signed distances, metric and imperial ties, and suffixes after Z.

After installing the frontend dependencies, run `node tests/JunctionUI.cjs`. This renders the React components with mocked game bindings. It verifies the display toggle, per-line pointer targets, routing a click to vanilla selection, highway filtering, updated node and ramp counts, repair warnings, removal of stale numbers and mileage, annotation and blocked save on a conflicting ramp.

## Acceptance checks in Cities II

1. In a test copy of the pictured layout, verify the coloured ranges remain on the through roads and all intended independent ramps highlight. Check that a bridge over a road without a node, a dead-end spur and a loop with a single attachment are excluded. Cancel and verify labels do not change.
2. Save a named interchange. Check both carriageways, both highway panels, the on-map label and the note. Rename from the map and verify both panels. Confirm road names outside the marking, one-way arrows and addresses remain.
3. Add a grouped local-road exit earlier on one route. Check ordering and numbering on that route and the unchanged number on the other. Test reverse counting, a mileage baseline, same-distance ties and a unit change.
4. Save, reload, switch to a different city and return. Verify route settings and annotations stay with their city. Rebuild one ramp, repair its range, then remove the shared record. Check the original name labels return.
5. Repeat in a crowded view, at different zoom levels, with the UI hidden, with and without Write Everywhere, and with stacks of roads at different elevations. Check that normal Road Grouping gestures work after exiting the tool.
6. At S-5/S-2 select the four S-5 nodes spanning 4.7–4.8 km and the two S-2 nodes immediately before the fork. Expect six picked nodes, two eight-segment curves and S-2 mileage of 2.9 km. Compare the native outline of one curve before marking with both curves on name hover. Check that the straight approaches to the surface junction remain clear.
7. At S-4/S-2 include both S-4 carriageways up to their common node and the connecting range on S-2. Reverse the order of both clicks and ranges. Check for an identical set of ramps and one fewer node in the overall count than the sum of the approach counts. Repeat one through segment to check that saving is blocked. Undo and verify the original preview returns.
8. Compare a junction and a district in the same view. Zoom from street level to the full map and back. Check that the smaller junction name fades at both ends, stays aligned with its ramps and only responds to the pointer while visible. Enter Photo Mode and return to the map.
9. Turn off **Show junction names outside this tool**. Select a road, leave Road Grouping and reopen it. The names should disappear on exit and return when the panel opens. Re-enable the option and verify the names remain on the map after closing the tool.
