# Addresses & Names Mod for Cities Skylines 2
## _Name it all as you wish_

Successor to the CS1 **Addresses & Names** mod. Customize how the game generates names (people, pets, roads, districts, stations) and build **A&N (Addresses & Names) groups** — parallel name aggregates that share one road name and one house-number sequence across many network segments.

Community name lists live in the [Addresses Files repository](https://github.com/klyte45/AddressesFiles) (CS1 and CS2).

**File compatibility (CS1 → CS2):**
- **Surnames:** remove placeholder tokens such as `{0}` from surname files before use in CS2.
- **Road qualifier files** from CS1 are not compatible with CS2.

## Requirements & optional mods

- **Universal Mod Menu** — Mod settings in the vanilla **Mods** menu (Extra UI Screens not required).
- **[Write Everywhere](https://mods.paradoxplaza.com/mods/92908/Windows)** (optional) — **Dynamic** route numbers, mileage, street plates, and sign metadata on markers. **Not required** for highway markers—they work as normal **props** (mod defaults or your custom placeable assets). WE is for labels baked into the prop via WE layouts. Also provides PSL formulas and **street address number ranges** on buildings when installed.

Enable the **Road Grouping** tool and its hotkey under mod options when you want to edit A&N membership in the world.

---

## Naming & generation (core)

- Override generation with custom name files (subfolders under the mod names folder are supported).
- Targets: male/female cims, surnames (optional `female;male` per line for gendered surnames), dogs, roads (global and per district), districts.
- Up to **five given names** and **five surnames** per person (very long names may be truncated by the game).
- **Surname order** option (e.g. family-name-first).
- **Road qualifier rules** editor — limited rule set today; more customization may come later.
- **Public transport stations** can take names from district and road context.
- **In-game filename viewer** with per-word weights (duplicate lines increase weight).
- **Neighbor cities** editor in region settings — land/water/air links and map placement for outside-connection naming.
- Edit names of clickable objects in the map editor; changes save with the map.
- Selected-info panel: change name **sources** (stations) and **seeds** (roads, districts).

---

## A&N road groups & Road Grouping tool

ADR uses its **own name-aggregate system** (vanilla aggregation is left intact for unassociated segments).

- **Road Grouping tool:** fork vanilla chains into A&N groups; join/split with click, endpoint drag, and fixed pin; overlays show membership and number ranges.
- Per-group options: custom name, naming seed, **highway route data** (when applicable).
- **Multi-kind groups:** roads, pathways, train/tram/subway, waterways, taxiways. Street and highway may share one **road** group; mixing incompatible network kinds is blocked with clear feedback. Non-road groups use kind-colored name labels.
- Per-edge controls: `preventPropagation`, optional **number override** (gap-fill between propagating endpoints).
- **Citywide convert / remove** on **Roads & Districts** settings — convert selected kinds to A&N aggregations or strip A&N data (optionally keeping highway groups).

### House numbers & units

- A&N groups control **house-number sequencing** on member edges.
- **Imperial (US) addressing:** distances use **milli-miles** (miles ÷ 1000), aligned with metric meter-style stepping — not yards. Road Grouping mileage UI uses normalized mile formatting.

---

## Road name labels & highways

- While the mod is loaded, **road name labels** are drawn by A&N (one-way arrows stay vanilla). Click a label to select the A&N group when the segment belongs to one. Sizing and automatic spacing live under **General** settings.
- **Highway registry** in region settings; assign **route, direction, and chain mileage** on an **A&N road group** from the Addresses selected-info panel or Road Grouping options.
- Segments on a group with a highway route prefer the **authored registry name** over vanilla names where the game resolves labels.
- Highway labels show a **yellow route-code** line (`prefix-suffix`); **direction is omitted on two-way** segments.

---

## Exits and interchanges

Open **Road Grouping → Exits & interchanges → Mark exit or interchange**. Click the first and last nodes of each through-road range. Select at least two A&N road groups, including one registered highway. Grouped local roads are allowed. Leave the ramps ungrouped.

Ranges can share a node. Select each approach from its own road and avoid repeating a through segment. If a highway forks one segment beyond the last selected node, the preview can include the fork automatically. An arrow shows the connection mileage. The last grouped segment stays green.

If the search reaches more than 1,024 segments it retries using roads with highway rules. At a terminal fork this retry stops before an unselected surface intersection. To adjust the preview, **Ctrl + left-click** an ungrouped road to add one segment, or **Ctrl + right-click** a ramp to remove one segment. Plain right-click undoes an edit. Save to keep the changes.

Check the green through roads and yellow connecting ramps. Enter a name and optional note, then save. The marking hides the ramp name labels and preserves the underlying roads. Hover over the junction name on the map to outline its active ramps. Click the name to see each highway's exit number and mileage in the Addresses & Names section. Each highway defaults to sequential numbering (1, 2, 3, …) in mileage order. To use distance-based numbers for a highway, choose **By distance** under **Exits & interchanges**.

Junction names use the base game's district lettering at a smaller size. They fade at street level and at citywide zoom, and disappear in photo mode. To see them only while Road Grouping is open, turn off **Show junction names outside this tool** in the Road Grouping panel. This setting applies to all cities. Names stay hidden while you pick ranges.

See the [junction design and test cases](../docs/junctions.md) for range selection, numbering and repairing a marking after road edits.

## Highway markers — manual and aggregate-owned

### Placeable road marker

Object-tool **`K45_ADR_HighwayMarker`** prop for custom placement—or use **any placeable asset** you assign in aggregate marker presets. Markers are fully usable **without Write Everywhere** as static props; with WE installed, route, direction, and mileage for formulas come from the **owning A&N road group** (not per-marker authorship). Two integer **CUSTOM** parameters are available for WE module designers — see [CS2-ADR-WE-road-marker-metadata](https://github.com/klyte45/CS2-ADR-WE-road-marker-metadata).

### Opt-in generated markers (highway A&N groups with a route)

All generated markers are **owned by the aggregate**, reconciled when membership or rules change, and **do not** open as editable `RoadMark` in the selection panel. Manual markers **coexist** and are never removed by the reconciler.

- **Mileage markers** — Posts at chain **0** and every configured interval along the oriented member chain; shoulder / median lateral roles (up to four posts on divided two-ways). Configure in the highway aggregate panel, Road Grouping, and **Addresses → aggregate marker defaults**.
- **Road entrance markers** — Reassurance / highway-ID style signs **300 m** down-chain from junctions where a **non-member** road meets the aggregate (drive-side shoulder; mileage-aware anchoring). Configure per-aggregate model (off / presets) and global preset cards.
- **Automated warning signs** — Procedural **advance warning** placement along the aggregate chain: junction and curve detection, spacing and precedence, per-sign-type preset bindings. Configure via regional **Setup with first** / **Remove all** / **Advanced**, and per-highway binding UI.

**Automated warning signs (detail):** Signs are chosen and placed from your highway layout—curves, merges, intersections, and similar hazards—with upstream spacing handled for you. In settings you can show **reference labels** in familiar families (**MUTCD**, **Vienna Convention** text, **MBST plate**, and others) so each sign type is easy to match to the warning plates on your chosen assets. Internally, every warning type is keyed by its **MBST-style code** (the mod’s stable category id); when you pick another reference family for display, labels may **still include that MBST code** so similar plates from different standards do not get confused in the UI. Detection and spacing in-game **use the MBST sign catalog as a reference**, not a line-by-line copy of Brazil’s **Manual Brasileiro de Sinalização de Trânsito** (MBST — *Brazilian Traffic Signaling Manual*); many rules are inspired by it, but distances and logic are adapted for CS2 networks and gameplay. The catalog also includes **extra warning types** that appear in **MUTCD** or the **Vienna Convention** but have **no MBST equivalent**, so you can bind assets for those standards too. **The mod does not claim regulatory compliance in any country** — placement is a gameplay aid; always verify real-world signage against your local code.

**Named model presets (up to 20 per marker kind):** mileage and road entrance use preset ids on the aggregate; global defaults support mod props or **custom placeable assets** (offsets, rotation). Optional WE **`CUSTOM_N`** layouts apply only when Write Everywhere is installed.

**Props vs Write Everywhere:** Generated and manual highway markers **spawn and stay placed without WE** using bundled or custom prefabs (mileage posts, reassurance signs, warning plates). Install Write Everywhere when you want **live text** on those props (route shield, chain mileage, sign advance distances, etc.); the mod registers formulae and refreshes them from the **owning aggregate**. Street **building address ranges** on edges are a separate WE integration and also optional.

> **Planned:** the same aggregate-owned marker pattern is intended for **railways** once a suitable highway-style registry workflow exists for rail groups.

---

## Roadmap (planned)

- **Highway shields** on world labels, richer label recipes — researched; product strategy still open.
- **Full ramp signage** remains future work. Exit numbers appear in the selected junction's information panel.
- **Rail auto-signaling** — out of scope for automated warning signs; rail mileage markers depend on rail registry work.
- **CS1 parity & polish** — many legacy features remain before a **1.0** target (qualifier editor depth, configurability, etc.).
- **Denser procedural markers** — tied partly to WE performance / staticization for large cities.

See [changelog.md](changelog.md) for release notes.

---

## Stability

The mod is under **active development** (pre-1.0). Saves are widely used, but treat breaking changes and bugs as possible — especially after game or mod updates.

## Support

Installation, known issues, and discussion: [Paradox forum thread](https://forum.paradoxplaza.com/forum/threads/addresses-names-mod-for-cs2.1651551/).

Source: [CS2-AddressesMod on GitHub](https://github.com/klyte45/CS2-AddressesMod).
