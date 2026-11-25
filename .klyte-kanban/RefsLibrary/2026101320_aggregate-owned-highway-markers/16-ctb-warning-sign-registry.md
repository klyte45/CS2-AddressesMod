# CTB Série A warning sign registry — codes, spacing, advisory

*Pack: [15](15-warning-sign-detection-overview.md) · Detectors: [17](17-detection-curve-geometry.md)–[20](20-detection-proximity-crossnet.md) · WE: [21](21-warning-sign-we-integration.md) · Sprint catalog: [24](24-warning-sign-sprint-roadmap.md)*

## Goal

Define the `CtbWarningSignCode` enum (canonical CTB Série A baseline), `TrafficSignGroup`, anchor kinds, **precedence** (semantic duplicates only), **advisory placement**, and **100 m redistribution** along the oriented aggregate chain.

CTB is a **geometric/heuristic baseline** (Vienna / MUTCD columns are reference only — not legal certification).

## Types (implement sketch)

### `TrafficSignGroup` : byte

| Value | v1 use |
|-------|--------|
| `None` | Manual markers / unset |
| `Warning` | Série A — `CtbWarningSignCode` valid |
| (reserved) | Future regulatory, info, temporary |

### `TrafficSignAnchorKind` : byte

| Value | Meaning |
|-------|---------|
| `Node` | `conditionAnchor` is junction `Entity` |
| `EdgeCurve` | Member `Edge` + normalized `curvePos` at condition |
| `ChainMeter` | Condition at float chain meter (debug / internal) |

### `ADRTrafficSignMarkerData` (locked name)

| Field | Notes |
|-------|--------|
| `group` | `TrafficSignGroup` |
| `signCode` | `CtbWarningSignCode` when `group == Warning` |
| `distanceToConditionMeters` | Along travel direction: **placed sign → condition start** (hazard entry / detected anchor; recomputed after redistribution) |
| `distanceToConditionEndMeters` | Along same direction: **placed sign → condition end** (hazard exit). **Point** conditions: **equal** to `distanceToConditionMeters` (extent length 0) |
| `anchorKind` | `TrafficSignAnchorKind` — anchors **start** of condition |
| `conditionAnchor` | `Entity` (node or edge per kind) — **start** |
| `detectorRevision` | Bump when tuning tables change (optional PSL invalidate) |
| `reserved` | Bytes for future B/C codes without new component |

#### Condition extent (start vs end)

Some detectors describe a **segment** along the chain (winding spans, merged curves, long grades), not a single point.

| Stage | Start | End |
|-------|-------|-----|
| Detector | `conditionChainMeter` (entry) | `conditionEndChainMeter` when span; else **same as start** |
| Advisory / spacing | Ideal sign offset from **start** (unchanged) | End does not move the sign — only metadata |
| After reconcile | `distanceToConditionMeters` | `distanceToConditionEndMeters` measured along chain geometry from **placed** sign |

```text
conditionExtentMeters = conditionEndChainMeter - conditionChainMeter   (≥ 0, oriented chain)
distanceToConditionEndMeters - distanceToConditionMeters ≈ conditionExtentMeters
   (modulo path-length vs chord; use chain walk for both distances at stamp time)
```

**Consumers:** BelzontWE supplemental text (“for the next **{extent}** m”), repeat-warning logic, debug overlays — optional at implement.

---

## `CtbWarningSignCode` inventory (v1 scope)

### Naming rule (locked)

| Rule                               | Detail                                                                                                                    |
| ---------------------------------- | ------------------------------------------------------------------------------------------------------------------------- |
| **Detector** `signCode`            | `CtbWarningSignCode` int per row below — detectors/spawn/slots use **enum only**, not plate strings                       |
| **Follow CTB plate id (detector)** | Map geometry → correct enum row (e.g. **A-1a** → `10`; **A-6** → `20`, not a fake `A-6a`) — **do not invent** CTB letters |
| **Multi-plate families**           | When CTB lists **a** and **b** (e.g. **A-1a**, **A-1b**), emit the matching enum row — `A-1` **alone is invalid**         |
| **Single-plate families**          | When CTB has **one** plate per number, one enum row with **no** synthetic `a` — e.g. **A-6**, **A-8**, **A-9**, **A-12**  |
| **Flat enum**                      | One row per distinct CTB plate in scope (column **Int**)                                                                  |
| **Detector output**                | Set `signCode` = enum int (left sharp → `A1a` / **10**; cruzamento → **A-6** / **20**; rotatória → **A-12** / **30**)     |
| **Family (docs only)**             | “A-1 family” = `{A-1a, A-1b}` — not an enum value                                                                         |

**Preset cap:** `N` = **row count below**; catalog max `3 × N` ([15](15-warning-sign-detection-overview.md)).

**v1 single-plate ids (no letter):** A-6, A-8, A-9, A-12, A-14, A-16, A-22, A-25, **A-39**, A-40.

**v1 multi-plate ids (CTB letters):** A-1, A-2, **A-3**, A-5, **A-7**, A-13, A-20, A-21, A-32, A-33, A-42.

**Do not invent variants:** e.g. CTB has **A-6** (one *cruzamento de vias* plate), not **A-6a/b**; **A-8** / **A-9** are single plates (*interseção em T* / *bifurcação em Y*), not left–right suffixes.

**CTB source:** MBST Vol. II — Resolução CONTRAN 973/2022 (advertência). Plate ids below were cross-checked against that index; do **not** collapse multi-plate families to bare `A-{n}`.

| CTB plate | Enum name (suggested) | Int | PT-BR (ref.) | Vienna (ref.) | MUTCD (ref.) | Detector doc |
|-----------|------------------------|-----|--------------|---------------|--------------|--------------|
| — | `None` | 0 | — | — | — | — |
| — | `Unknown` | 1 | — | — | — | Fallback |
| A-1a | `A1a_CurvaAcentuadaEsquerda` | 10 | Curva acentuada à esquerda | Sharp curve left | W1-2L | [17](17-detection-curve-geometry.md) |
| A-1b | `A1b_CurvaAcentuadaDireita` | 11 | Curva acentuada à direita | Sharp curve right | W1-2R | [17](17-detection-curve-geometry.md) |
| A-2a | `A2a_CurvaEsquerda` | 12 | Curva à esquerda | Curve left | W1-2L | [17](17-detection-curve-geometry.md) |
| A-2b | `A2b_CurvaDireita` | 13 | Curva à direita | Curve right | W1-2R | [17](17-detection-curve-geometry.md) |
| A-3a | `A3a_PistaSinuosaEsquerda` | 14 | Pista sinuosa à esquerda | Winding road L | W1-5 | [17](17-detection-curve-geometry.md) |
| A-3b | `A3b_PistaSinuosaDireita` | 17 | Pista sinuosa à direita | Winding road R | W1-5 | [17](17-detection-curve-geometry.md) |
| A-5a | `A5a_SCurvaEsquerda` | 15 | S-curva à esquerda | Reverse curve left | W1-3L | [17](17-detection-curve-geometry.md) |
| A-5b | `A5b_SCurvaDireita` | 16 | S-curva à direita | Reverse curve right | W1-3R | [17](17-detection-curve-geometry.md) |
| A-6 | `A6_CruzamentoVias` | 20 | Cruzamento de vias | Crossroads | W2-1 | [18](18-detection-intersection-topology.md) |
| A-7a | `A7a_ViaLateralEsquerda` | 22 | Via lateral à esquerda | Side road left | W2-3L | [18](18-detection-intersection-topology.md) |
| A-7b | `A7b_ViaLateralDireita` | 23 | Via lateral à direita | Side road right | W2-3R | [18](18-detection-intersection-topology.md) |
| A-8 | `A8_IntersecaoT` | 24 | Interseção em “T” | T-junction | W2-2 | [18](18-detection-intersection-topology.md) |
| A-9 | `A9_BifurcacaoY` | 25 | Bifurcação em “Y” | Y junction | W2-4 | [18](18-detection-intersection-topology.md) |
| A-12 | `A12_Rotatoria` | 30 | Rotatória | Roundabout | W2-6 | [18](18-detection-intersection-topology.md) |
| A-13a | `A13a_ConfluenciaEsquerda` | 31 | Confluência / ramp — left read | Merge left | W4-1L | [18](18-detection-intersection-topology.md) |
| A-13b | `A13b_ConfluenciaDireita` | 32 | Confluência / ramp — right read | Merge right | W4-1R | [18](18-detection-intersection-topology.md) |
| A-14 | `A14_Semaforo` | 33 | Semáforo à frente | Traffic signals ahead | W3-3 | [20](20-detection-proximity-crossnet.md) |
| A-20a | `A20a_DecliveAcentuado` | 40 | Declive acentuado | Steep downgrade | W7-1 | [19](19-detection-profile-elevation.md) |
| A-20b | `A20b_AcliveAcentuado` | 41 | Aclive acentuado | Steep upgrade | W7-1 | [19](19-detection-profile-elevation.md) |
| A-21a | `A21a_EstreitamentoCentro` | 42 | Estreitamento ao centro | Narrows both | W5-1 | [19](19-detection-profile-elevation.md) |
| A-21b | `A21b_EstreitamentoEsquerda` | 43 | Estreitamento à esquerda | Narrows left | W5-1L | [19](19-detection-profile-elevation.md) |
| A-21c | `A21c_EstreitamentoDireita` | 44 | Estreitamento à direita | Narrows right | W5-1R | [19](19-detection-profile-elevation.md) |
| A-21d | `A21d_AlargamentoEsquerda` | 47 | Alargamento à esquerda | Widens left | — | [19](19-detection-profile-elevation.md) |
| A-21e | `A21e_AlargamentoDireita` | 48 | Alargamento à direita | Widens right | — | [19](19-detection-profile-elevation.md) |
| A-22 | `A22_Ponte` | 45 | Ponte estreita | Narrow bridge | W5-2 | [19](19-detection-profile-elevation.md) |
| A-25 | `A25_MaoDuplaAdiante` | 46 | Mão dupla adiante | Two-way traffic | W6-3 | [19](19-detection-profile-elevation.md) |
| A-32a | `A32a_TransitoPedestres` | 50 | Trânsito de pedestres | Pedestrian area | W11-2 | [20](20-detection-proximity-crossnet.md) |
| A-32b | `A32b_PassagemPedestres` | 51 | Passagem sinalizada pedestres | Marked crosswalk | W11-2 | [20](20-detection-proximity-crossnet.md) |
| A-33a | `A33a_AreaEscolar` | 52 | Área escolar | School zone | S1-1 | [20](20-detection-proximity-crossnet.md) |
| A-33b | `A33b_PassagemEscolares` | 53 | Passagem sinalizada escolares | School crossing | S1-1 | [20](20-detection-proximity-crossnet.md) |
| A-39 | `A39_FerroviaSemBarreira` | 60 | Cruzamento sem barreira | Unguarded crossing | W10-1 | [20](20-detection-proximity-crossnet.md) |
| A-40 | `A40_FerroviaComBarreira` | 61 | Cruzamento com barreira | Guarded crossing | W10-3 | [20](20-detection-proximity-crossnet.md) |
| A-16 | `A16_BondeVLT` | 62 | Bonde / VLT | Tram crossing | W10-5 | [20](20-detection-proximity-crossnet.md) |
| A-42a | `A42a_InicioPistaDupla` | 70 | Início de pista dupla | Opposite-flow separation start | W6-1 | [19](19-detection-profile-elevation.md) |
| A-42b | `A42b_FimPistaDupla` | 71 | Fim de pista dupla | Opposite-flow separation end | W6-2 | [19](19-detection-profile-elevation.md) |
| A-42c | `A42c_PistaDividida` | 72 | Pista dividida | Same-direction flow split start | W6-1 | [19](19-detection-profile-elevation.md) |

**Reserved:** ints `18–19`, `21`, `26–29`, `34–38`, `49`, `54–59`, `63–69`, `73–79`, `80–127` for plates not in v1 detectors (e.g. `A-4a`**/**`A-4b` — [17](17-detection-curve-geometry.md)).

---

## Net kind and vehicle gates (CS2)

| Gate | Applies to | Rule |
|------|------------|------|
| **Roads-only junction** | **A-6**, **A-7a/b**, **A-8**, **A-9**, **A-12**, **A-13a/b** ([18](18-detection-intersection-topology.md)) | Every incident **leg** used for topology at the node must be [`AdrNetKind.Road`](../../../BelzontAdr/Utils/AdrNetKind.cs) via [`IsRoadEdge`](../../../BelzontAdr/Utils/AdrNetKind.cs). If **any** incident edge is Train / Tram / Pathway / etc., **do not** emit road crossing signs — use **A-40** / **A-16** at that node instead. |
| **Car-capable member** | **A-40**, **A-16**, intersection codes on member approach | Member edge at the condition must have at least one **car / road** lane (`LaneFlags.Road` on net lanes — same filters as [`AdrAggregateMarkerPoseUtil`](../../../BelzontAdr/Utils/AdrAggregateMarkerPoseUtil.cs) / chain walk). |
| **Train on other leg** | **A-40** / **A-39** | `AdrNetKind.Train` + car-capable member; **A-40** when `HasComponent<Gate>(node)`; **A-39** when LC flags without `Gate` ([23](23-warning-sign-verified-backend-apis.md) PR-WS-03). Track leg: `TrackTypes.Train` (PR-WS-08). |
| **Tram on other leg** | **A-16** | Incident edge `AdrNetKind.Tram` (or track with **tram** type); road leg car-capable, tram leg tram-capable (PR-WS-08). |
**Two-way gate** (below) is **additional** to roads-only, not a substitute.

**Future plates:** add rows using **exact CTB ids**; never add synthetic `a` on single-plate numbers.

**i18n:** glossary keys `K45::ADR.vuio[glossary.ctbWarning.{enumName}]` at implement time.

**Two-way gate:** **A-6**, **A-7a/b**, **A-8**, **A-9** detectors run only if ∃ incident road edge with `!CrossSection.IsOneWay` ([15](15-warning-sign-detection-overview.md)).

---

## Precedence (semantic duplicates only)

Apply **after** all detectors produced raw candidates on the **full chain**. **Do not** use precedence to drop signs merely because they are closer than 100 m.

### Duplicate definition

Remove the **lower-priority** entry when **both** match:

- Same `CtbWarningSignCode`
- Same `conditionAnchor` (+ same `TrafficSignAnchorKind`)
- Same oriented **travel direction** (chain-forward vs reverse segment flag)

### Ordered precedence (higher wins — keep one)

| Rank | Code family (variants) | Rationale |
|------|------------------------|-----------|
| 1 | A-12 | Supersedes **A-6** at same node (MBST: no A-6 at rotatória) |
| 2 | A-14 | Supersedes **A-6** at signalized node when both fire |
| 3 | A-40 / A-39 / A-16 | Supersedes **A-6** (and other road-only intersection codes) at rail / tram nodes (**A-39** and **A-40** mutually exclusive per node) |
| 4 | A-13a/b | Prefer over **A-7a/b** when ramp merge heuristic matches |
| 5 | A-1a/b | Prefer over A-2a/b on same span (sharp over gentle) |
| 6 | A-3a/b | Prefer over multiple A-2a/b on merged winding span (same first-turn sense) |
| 7 | Remaining | Stable enum order as tie-break |

When two **different** variants share an anchor (e.g. A-20a + A-1b), **keep both** — spacing pass redistributes.

### Tie sort before spacing

When `idealChainMeter` equal, sort candidates by **precedence rank** (desc) then `signCode` (asc) — affects redistribution order only, not removal.

---

## Advisory placement (ideal sign position)

```text
conditionChainMeter  = chain position of hazard/feature (detector-specific)
advisoryEffective    = globalDefaultMeters × speedScale
idealChainMeterSign  = conditionChainMeter - advisoryEffective   (upstream along oriented chain)
```

### Tunable constants (defaults for doc — tune at WS implement)

| Constant | Suggested start | Notes |
|----------|-----------------|--------|
| `globalDefaultMeters` | **150** | Single global upstream offset |
| `minSignSpacingMeters` | **100** | Redistribution gap |
| `speedScaleMin` | **0.5** | Floor on scale |
| `speedScaleMax` | **1.0** | Ceiling |

### Per-code advisory overrides (sparse)

| Code | Override meters | When |
|------|-----------------|------|
| A-14 | 250 | High-speed approach to signals |
| A-39 / A-40 / A-16 | 300 | Level crossing (rail / tram) |
| A-33a / A-33b | 200 | School zone / school crossing (when building trigger used) |
| (default) | use `globalDefault × speedScale` | All others |

### Speed scale (PR-WS-07) — **Closed**

Verified: [23](23-warning-sign-verified-backend-apis.md) § PR-WS-07.

```text
speedScale = clamp(speedRef / speedDesignMax, speedScaleMin, speedScaleMax)
```

| Field | Rule |
|-------|------|
| `speedRef` | Max `CarLane.m_SpeedLimit` (runtime **m/s**) on car-capable lanes of **member approach** at condition |
| `speedDesignMax` | **EdgeCurve** anchor: max `m_SpeedLimit` on that edge’s car lanes; **Node** anchor: max across car-capable road legs at the node |
| Units | Prefab `RoadPrefab` km/h → `RoadData.m_SpeedLimit` = `/ 3.6f` at init; do **not** use sim `×0.5` iterator speeds |

Example: member approach 80 km/h (22.22 m/s), fastest leg at node 100 km/h (27.78 m/s) → `speedScale ≈ 0.8` (before clamp).

---

## Spacing redistribution (100 m, no spacing discard)

**Input:** candidates after precedence, each with `idealChainMeterSign`.

**Output:** `placedChainMeterSign` used for `AdrAggregateMarkerSlot.targetChainMeters` and pose resolve.

### Algorithm

1. Sort by `idealChainMeterSign` ascending (tie per **Tie sort** above).
2. `placed[0] = clamp(ideal[0], 0, chainLength)`.
3. For `i > 0`: `placed[i] = clamp(max(ideal[i], placed[i-1] + minSignSpacingMeters), 0, chainLength)`.
4. For each kept sign: recompute `distanceToConditionMeters` (sign → **start**) and `distanceToConditionEndMeters` (sign → **end**) along chain geometry — not necessarily equal to `advisoryEffective` / raw extent.
5. Map `placed[i]` → `(edge, curvePos)` via [`TryMapChainDistanceToEdge`](../../../BelzontAdr/Utils/AdrAggregateMarkerChainUtil.cs).

### Terminal overflow

If `placed[i]` hits `chainLength` while `ideal[i]` demanded further downstream:

1. Try **backward push**: walk earlier placed signs upstream while preserving ≥ 100 m gaps (document max iterations).
2. If still infeasible: **clamp** last sign at chain end; log/debug only in implement.
3. **Discard for spacing overflow only** as last resort when entire chain shorter than `(count × minSignSpacing)` — document in WS dogfood; prefer reducing detector density before discard.

### Interaction with lateral roles

Spacing is along **chain meter** (one dimension). Multiple laterals at **same** `placed` meter + **different** `signCode` are allowed if detectors require (rare); same code + same meter + same lateral → precedence duplicate rule.

---

## Preset name binding (`[enum int]` — stored)

WarningSign catalog `displayName` (saved, ≤30 chars) uses the `CtbWarningSignCode` **int**, not the CTB plate string.

| Rule                   | Detail                                                                                                                          |
| ---------------------- | ------------------------------------------------------------------------------------------------------------------------------- |
| Prefix                 | Must start with `[` **+ decimal enum int +** `]` — e.g. `[10]`, `[20]`, `[72]` — then optional player suffix: `[10] EU mesh`    |
| Valid int              | Must match a **shipped** row in the table above (**not** `None`/`Unknown` unless product explicitly allows placeholder presets) |
| Factory add            | Default name `[{int}]` only (per-kind i18n may append a short suffix within 30 chars)                                           |
| Setup with first       | For each implemented `signCode`, bind **first** preset whose trimmed name matches regex `^\[{signCode}\]`                       |
| Advanced / highway map | Keys = enum int / `CtbWarningSignCode`; filter presets by same `[{signCode}]` prefix                                            |
| Parse (backend)        | Regex `^\[(\d+)\]` → `CtbWarningSignCode`; suffix after `]` is cosmetic for UI only                                             |

**Stored vs shown:** UI and highway dropdowns **do not** show raw `[10]` as the primary label unless the player chose a “show enum” debug mode — see **reference display** below.

---

## Reference code display (UI only)

Regional / city setting: `TrafficSignReferenceSystem` (name TBD at implement) — which **reference column** labels each code in preset lists, Advanced modal, and optional SIP hints.

| System (v1) | Source | Example for int `10` |
|-------------|--------|----------------------|
| **CTB** (default) | Column **CTB plate** in table above | `A-1a` |
| **MUTCD** | Column **MUTCD (ref.)** | `W1-2L` |
| **Vienna** | Column **Vienna (ref.)** | `Sharp curve left` |
| (reserved) | Future columns / mods | — |

```text
FormatWarningSignPresetLabel(displayName, referenceSystem):
  (code, suffix) = parse ^\[(\d+)\](.*)$
  ref = LookupReference((CtbWarningSignCode)code, referenceSystem)  // from [16] table / i18n
  return trim(ref + suffix)   // e.g. "A-1a EU mesh" or "W1-2L EU mesh"
```

| Topic             | Rule                                                                                                                                                     |
| ----------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Backend list DTOs | Return **stored** `displayName` + optional `formattedLabel` when UI requests (or UI calls shared formatter via binder)                                   |
| WE / spawn        | **Unaffected** — `ADRTrafficSignMarkerData.signCode` remains enum int; layouts use formulae, not preset display strings                                  |
| i18n              | Glossary for UI chrome (`TrafficSignReferenceSystem` options); reference strings may stay EN abbreviations in v1 or use locale overlays per system later |

---

## Acceptance checklist (doc)

- [x] Enum table covers all v1 detectors in 17–20
- [x] Precedence vs spacing responsibilities explicit
- [x] Redistribution pseudocode matches [15](15-warning-sign-detection-overview.md)
- [x] Tunable table present
- [x] Two-way gate cited for A-6 / A-7a/b / A-8 / A-9
- [x] No synthetic a/b on **A-6**, **A-8**, **A-9** (MBST single plates)
- [x] Single-plate rows use CTB number only; multi-plate rows use CTB letters (no synthetic `a`)
- [x] Preset names use `[enum int]` prefix; reference codes (CTB/MUTCD/…) are display-only
- [x] `distanceToConditionEndMeters` defined; point vs span semantics documented

## Later

- Full CTB A-series beyond v1 list
- `TrafficSignGroup` ≠ Warning code enum
- Player-editable advisory tables in regional settings