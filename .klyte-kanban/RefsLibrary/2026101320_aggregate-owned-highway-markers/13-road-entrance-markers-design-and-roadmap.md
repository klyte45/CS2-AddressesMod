# Aggregate-owned road entrance markers — single-sprint roadmap & Kanban catalog

*Added: 2026-11-23 · Foundation: [02](02-ownership-and-nonselect.md)–[04](04-coexistence-and-we.md) · Mileage delivered: [11](11-mileage-markers-sprint-roadmap.md) · Dogfood: [12](12-sprint-017-dogfood-notes.md) · Non-goals: [01](01-non-goals.md)*

> **Model presets (count, index, SIP Model 1/2/3):** superseded for **future** work by [14-named-model-presets-up-to-20.md](14-named-model-presets-up-to-20.md). **EN-02** generator rules below remain authoritative.

## Goal

Ship **opt-in generated road entrance (highway ID / reassurance sign) markers** on ADR name-aggregates that have a highway route: register `AdrAggregateMarkerKind.RoadEntrance` on the existing reconcile stack, place signs **300 m** down-chain from junctions where **non-member** networks meet the aggregate (mileage-aware anchor, crossing suppression), **three** global model presets with per-highway **Model 1/2/3** dropdown — **all in one coding sprint** (EN-01…EN-07).

Suggested player use: **Reassurance Signs / highway identifier** props (BelzontWE optional via slot `KindDefaults`; no locked formula in this epic).

This catalog is for a **future** coding sprint. Create Kanban board tasks via MCP **only when explicitly requested**.

## Prerequisites

| Depends on | Why |
|------------|-----|
| Sprint 017 MK-01…MK-09 (**delivered**) | Kind enum, buffer, reconcile, `KindDefaults`, spawn, SIP gates, Addresses mileage tab |
| Highway reattach (HW-*) | `ADRNameAggregateHighwayData` + route **registry id** for crossing rules |
| ADR membership + maintenance | Member walk, node incidence, dirty remap |
| Mileage generator (optional overlap) | Anchor when mileage posts exist in `[J, J+300]` |

Do **not** redesign ownership or buffer semantics; second generator only.

## Scope

| In | Out |
|----|-----|
| `RoadEntrance` generator (junction detect + 300 m + suppression) | Exit ramp numbers / full interchange signage |
| Rules: `roadEntranceEnabled`, `roadEntranceModelSlot` (0–2) | Per-instance picker / hide |
| Kind settings: **3×** full `KindDefaults` per `RoadEntrance` | Prescribed WE CUSTOM_N layouts for this epic |
| Slot id includes **junction node entity** + drive-side lateral | Retiring manual markers |
| SIP + Road Grouping: enable + model dropdown | Numeric citywide density caps |
| Addresses tab: three RoadEntrance preset rows | Rail / shield generators |
| Default city assets (below) + **-90° Y** on all three slots | Editing generated markers in RoadMark SIP |
| Reconcile destroys `RoadEntrance` only when disabled / highway cleared | |

## Locked product rules

| Topic | Rule |
|-------|------|
| Kind | `AdrAggregateMarkerKind.RoadEntrance` (enum byte **1**; rename from reserved `Exit`, no save bump) |
| Gate | `HasHighwayRoute` **and** `roadEntranceEnabled` |
| Incoming | **Any non-member** edge incident at a node that also has a **member** edge |
| Multi-incoming same node | **One** marker (dedup) |
| Junction chain **`J`** | Oriented aggregate chain meters at attachment node |
| Placement **`A`** | If generated mileage chain m ∈ `[J, J+300]`: `A = min_m + 300`; else `A = J + 300`; clamp to chain length |
| Lateral | **Drive-side shoulder** — RHT → `Right`, LHT → `Left` (`AdrAggregateMarkerPoseUtil` / composition X) |
| Same highway | Same **`highwayDataId` / route registry id** on `ADRNameAggregateHighwayData` (other ADR aggregate, same id → **not** a crossing) |
| Crossing | Node where a network **not** on same route id meets the aggregate (**incoming or outgoing**) |
| Suppression scan | `[J, max(A, J+300) + 300]` along chain **and** suppress if another attachment in `(J, J+300]` **or** within **300 m after `A`** downstream |
| Placement lanes | **Discard** slot if segment at **`A`** has **no** road lane in the chain travel direction the sign **faces** (same axis as drive-side shoulder / `EdgeAllowsTravel`) |
| Slot identity | Stable id includes **junction node Entity** + kind + drive-side `lateralRole`; pose at chain **`A`** |
| Models | Per-highway `roadEntranceModelSlot` picks global preset **0/1/2**; SIP labels **Model 1 / 2 / 3** (i18n) |
| Default presets | Slot 0: `MotorwaySign01 Placeholder`; 1: `EU_MotorwaySign01`; 2: `NA_MotorwaySign01` — `useCustomAsset`, `rotationOffset.y = -90` |
| WE | **Out of scope** — players configure each slot; smoke spawn only in EN-06 |

## Recommended epic / sprint

| Field | Value |
|-------|--------|
| Epic label | **ADR aggregate road entrance markers** |
| Epic slug | `adr-road-ent` (≤15 chars for board) |
| Sprint plan | **Single sprint** — EN-01…EN-07 |
| Effort band | One sprint; **EN-02** is the L spike (junction scan + suppression + mileage anchor) |
| Board IDs | **Unassigned** until user requests Kanban create |

## Task catalog

| Order | ID | Title | Size | Depends | Outcome |
|-------|-----|-------|------|---------|---------|
| 1 | EN-01 | Enum rename + rules fields + 3-slot kind settings + slot junction encoding | S | MK done | Types serialize; RoadEntrance defaults |
| 2 | EN-02 | Road entrance generator (attachments, anchor, suppression) | **L** | EN-01 | Desired slots match algorithm |
| 3 | EN-03 | Reconcile: register generator; spawn with selected slot preset | M | EN-02 | Props in world |
| 4 | EN-04 | SIP + Road Grouping: enable + Model 1/2/3 dropdown | M | EN-01 | Player opt-in |
| 5 | EN-05 | Addresses tab: three RoadEntrance preset rows | M | EN-01 | Global templates editable |
| 6 | EN-06 | Spawn smoke: default assets + offsets | S | EN-03 | In-world props visible |
| 7 | EN-07 | Dirty wiring + acceptance checklist | S | EN-03…EN-06 | Dogfood green |

```text
MK foundation (delivered)
    │
    ▼
EN-01 ──► EN-02 ──► EN-03 ──► EN-06
    │                    │
    │                    └──► EN-07
    ├──► EN-04
    └──► EN-05
```

---

### EN-01 — Types + rules + 3-slot settings + slot encoding

**Outcome:** `RoadEntrance` kind, rules fields, triple `KindDefaults`, stable slot carries junction node.

- Rename `Exit` → `RoadEntrance` in `AdrAggregateMarkerKind` (byte 1 unchanged).
- Extend `ADRNameAggregateMarkerRules`: `roadEntranceEnabled` (default **false**), `roadEntranceModelSlot` (default **0**, clamp 0–2); bump rules `CURRENT_VERSION` if needed for new fields only (not for enum rename).
- Extend `AdrAggregateMarkerSlot` (versioned): **`junctionNode`** `Entity` (or packed id) for `RoadEntrance`; `targetChainMeters` = placement **`A`** for pose; mileage slots keep junction `Entity.Null`.
- Kind settings host: `RoadEntrance` → **array[3]** of `KindDefaults`; city defaults per locked asset names + **-90° Y** rotation offset.
- `CreateDefault(RoadEntrance)` seeds three custom-asset presets.
- Reconcile: when applying defaults for `RoadEntrance`, use `rules.roadEntranceModelSlot` index.

### EN-02 — Road entrance generator

**Outcome:** `CollectDesiredSlots` implements locked algorithm.

1. Gate on highway + `roadEntranceEnabled`.
2. Build `node → incident edges`; member edge set from `ADRNameAggregateElement`.
3. For each node with ≥1 member + ≥1 non-member edge → attachment; **one** slot per node after dedup.
4. Compute **`J`**, mileage list (from mileage generator logic or scan interval posts in range), **`A`**.
5. Resolve **own `highwayDataId`** for crossing checks; at each node in scan window, test other-route / non-member attachments (incoming **or** outgoing).
6. Apply suppression rules; skip if `A` invalid.
7. Map `A` → `(edge, curvePos)`; skip if that segment lacks lanes in the faced travel direction.
8. Lateral = drive-side role at that edge.
9. Emit `AdrAggregateMarkerDesiredSlot` with slot `(RoadEntrance, A, lateral, junctionNode)`.

Spike: node→**`J`** when node is interior vs endpoint of oriented walk — reuse chain walk + segment ends.

### EN-03 — Reconcile integration

**Outcome:** Register `AdrAggregateMarkerRoadEntranceGenerator`; spawn/despawn/move like mileage.

- Disable `roadEntranceEnabled` or clear highway → destroy **`RoadEntrance`** buffer entries only.
- `ApplyKindDefaults`: `GetRoadEntrancePreset(rules.roadEntranceModelSlot)`.
- Match buffer by full stable slot including **junction node**.

### EN-04 — SIP + Road Grouping UX

**Outcome:** Beside mileage block in [`HighwayAggregateSettings`](../../../_Frontends/UI/k45_adr_vuio/src/components/HighwayAggregateSettings.tsx):

- Checkbox `roadEntranceEnabled`.
- Dropdown enabled when on: **Model 1 / 2 / 3** → `roadEntranceModelSlot`.
- DTO + setters in `AdrSelectionInfoPanelSystem`; dirty marker reconcile on write.
- i18n via **`kcs2m_i18n_*`** only.

### EN-05 — Addresses kind tab

**Outcome:** Three editable rows for `RoadEntrance` presets (same binder pattern as mileage: custom asset, offsets, optional CUSTOM_N).

### EN-06 — Spawn smoke

**Outcome:** New city gets three default motorway sign assets at a test attachment; props pose on drive-side shoulder at **`A`**. Optional WE only if player configured slot.

### EN-07 — Dirty wiring + acceptance

**Outcome:** Checklist below green.

- Same dirty sources as MK-08; road-entrance rules fields included in SIP setters.
- Dogfood notes file optional: `14-sprint-…-dogfood-notes.md` when sprint runs.

---

## Algorithm reference

```text
For each attachment node N with member edge M:
  J = chain meters at N (oriented)
  Mm = { mileage chain meters m | m in [J, J+300] and mileageEnabled }
  A = (Mm empty ? J : min(Mm)) + 300
  if A > chainLength: skip
  if suppressed(N, J, A, ownRouteId): skip
  if placementEdgeAtA lacks lanes in faced travel direction: skip
  lateral = driveSideShoulder(edge at A)
  emit slot(RoadEntrance, junctionNode=N, targetChainMeters=A, lateral)
```

**Crossing / suppression (per attachment):**

- Let `W = [J, max(A, J+300) + 300]`.
- Suppress if ∃ attachment node N' ≠ N in `(J, J+300]` on same aggregate walk.
- Suppress if ∃ attachment node in `(A, A+300]` downstream.
- Suppress if ∃ node in `W` where an edge with **different route id** (or non-member carrying different highway identity) meets the aggregate — **member-only same-route forks OK**.

---

## Acceptance checklist

- [ ] Highway aggregate + **road entrance enabled** + model slot → sign at **`A`** for each qualifying junction (non-member meet)
- [ ] Mileage in `[J,J+300]` pushes anchor per **nearest + 300 m** rule
- [ ] Multiple incomings at one node → **one** sign
- [ ] Drive-side lateral (RHT/LHT)
- [ ] No reassurance sign when placement segment at **`A`** has no lane in the direction the sign faces
- [ ] Suppression: no sign when another-route attachment in locked windows
- [ ] Same route id on different ADR aggregate at node does **not** spuriously suppress
- [ ] Model 1/2/3 selects correct global preset
- [ ] Default assets: MotorwaySign01 Placeholder, EU_MotorwaySign01, NA_MotorwaySign01; **-90° Y**
- [ ] Generated entrances **not** `RoadMark`; manuals unchanged
- [ ] Disable road entrance or clear highway removes **`RoadEntrance`** generated only
- [ ] Mileage markers unaffected when road entrance toggled
- [ ] Slot stable across reconcile (junction node in slot id)
- [ ] i18n via `kcs2m_i18n_*` only
- [ ] All EN-01…EN-07 in **same** sprint

## Later (not this epic)

- **Named presets up to 20/kind** — [14](14-named-model-presets-up-to-20.md) (MM sprint)
- Exit numbers / ramp-specific signage
- Per-instance picker / hide ([01](01-non-goals.md))
- Locked WE layouts for entrance signs
- Rail / shield generators
- Numeric density caps