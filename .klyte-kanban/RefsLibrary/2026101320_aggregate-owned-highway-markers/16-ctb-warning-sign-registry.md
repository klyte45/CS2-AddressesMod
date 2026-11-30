# CTB Série A warning sign registry — codes, spacing, advisory

*Pack: [15](15-warning-sign-detection-overview.md) · Detectors: [17](17-detection-curve-geometry.md) (curves), [26](26-a-6-a-15-raw-rules.md) (all other v1 plates) · WE: [21](21-warning-sign-we-integration.md) · Sprint catalog: [24](24-warning-sign-sprint-roadmap.md)*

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

**v1 single-plate ids (no letter):** A-6, A-8, A-9, A-12, A-14, **A-15**, A-16, A-22, A-25, **A-39**, A-40.

**v1 multi-plate ids (CTB letters):** A-1, A-2, **A-3**, **A-4**, A-5, **A-7**, **A-10**, **A-11**, A-13, A-20, A-21, A-32, A-42.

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
| A-4a | `A4a_CurvaAcentuadaSEsquerda` | 18 | Curva acentuada em “S” à esquerda | Reverse sharp curve left | W1-3L | [17](17-detection-curve-geometry.md) |
| A-4b | `A4b_CurvaAcentuadaSDireita` | 19 | Curva acentuada em “S” à direita | Reverse sharp curve right | W1-3R | [17](17-detection-curve-geometry.md) |
| A-5a | `A5a_SCurvaEsquerda` | 15 | S-curva à esquerda | Reverse curve left | W1-3L | [17](17-detection-curve-geometry.md) |
| A-5b | `A5b_SCurvaDireita` | 16 | S-curva à direita | Reverse curve right | W1-3R | [17](17-detection-curve-geometry.md) |
| A-6a | `A6a_CruzamentoVias` | 20 | Cruzamento de vias | Crossroads | W2-1 | [26](26-a-6-a-15-raw-rules.md) Case 3 |
| A-6b | `A6b_CruzamentoComplexo` | 21 | Cruzamento complexo de vias | Complex crossroads | W2-1 | [26](26-a-6-a-15-raw-rules.md) Case 4 |
| A-7a | `A7a_ViaLateralEsquerda` | 22 | Via lateral à esquerda | Side road left | W2-3L | [26](26-a-6-a-15-raw-rules.md) |
| A-7b | `A7b_ViaLateralDireita` | 23 | Via lateral à direita | Side road right | W2-3R | [26](26-a-6-a-15-raw-rules.md) |
| A-8 | `A8_IntersecaoT` | 24 | Interseção em “T” | T-junction | W2-2 | [26](26-a-6-a-15-raw-rules.md) |
| A-9 | `A9_BifurcacaoY` | 25 | Bifurcação em “Y” | Y junction | W2-4 | [26](26-a-6-a-15-raw-rules.md) |
| A-10a | `A10a_EntroncamentoObliquoEsquerda` | 26 | Entroncamento oblíquo à esquerda | One-way acute join left ([26](26-a-6-a-15-raw-rules.md) Step B) | W2-3L | [26](26-a-6-a-15-raw-rules.md) |
| A-10b | `A10b_EntroncamentoObliquoDireita` | 27 | Entroncamento oblíquo à direita | One-way acute join right (Step B) | W2-3R | [26](26-a-6-a-15-raw-rules.md) |
| A-11a | `A11a_JuncoesSucessivasEsquerdaPrimeiro` | 28 | Junções sucessivas contrárias, primeira à esquerda | Staggered junctions L-first | W2-3L | [26](26-a-6-a-15-raw-rules.md) |
| A-11b | `A11b_JuncoesSucessivasDireitaPrimeiro` | 29 | Junções sucessivas contrárias, primeira à direita | Staggered junctions R-first | W2-3R | [26](26-a-6-a-15-raw-rules.md) |
| A-12 | `A12_Rotatoria` | 30 | Rotatória | Roundabout | W2-6 | [26](26-a-6-a-15-raw-rules.md) |
| A-13a | `A13a_ConfluenciaEsquerda` | 31 | Confluência / ramp — left read | Straight + oblique side left ([26](26-a-6-a-15-raw-rules.md) D.9) | W4-1L | [26](26-a-6-a-15-raw-rules.md) |
| A-13b | `A13b_ConfluenciaDireita` | 32 | Confluência / ramp — right read | Straight + oblique side right (D.9) | W4-1R | [26](26-a-6-a-15-raw-rules.md) |
| A-14 | `A14_Semaforo` | 33 | Semáforo à frente | Traffic signals ahead | W3-3 | [26](26-a-6-a-15-raw-rules.md) |
| A-15 | `A15_ParadaObrigatoriaAdiante` | 34 | Parada obrigatória à frente | Stop sign ahead | W3-2 | [26](26-a-6-a-15-raw-rules.md) |
| A-20a | `A20a_DecliveAcentuado` | 40 | Declive acentuado | Steep downgrade | W7-1 | [26](26-a-6-a-15-raw-rules.md) |
| A-20b | `A20b_AcliveAcentuado` | 41 | Aclive acentuado | Steep upgrade | W7-1 | [26](26-a-6-a-15-raw-rules.md) |
| A-21a | `A21a_EstreitamentoCentro` | 42 | Estreitamento ao centro | Narrows both | W5-1 | [26](26-a-6-a-15-raw-rules.md) |
| A-21b | `A21b_EstreitamentoEsquerda` | 43 | Estreitamento à esquerda | Narrows left | W5-1L | [26](26-a-6-a-15-raw-rules.md) |
| A-21c | `A21c_EstreitamentoDireita` | 44 | Estreitamento à direita | Narrows right | W5-1R | [26](26-a-6-a-15-raw-rules.md) |
| A-21d | `A21d_AlargamentoEsquerda` | 47 | Alargamento à esquerda | Widens left | — | [26](26-a-6-a-15-raw-rules.md) |
| A-21e | `A21e_AlargamentoDireita` | 48 | Alargamento à direita | Widens right | — | [26](26-a-6-a-15-raw-rules.md) |
| A-22 | `A22_Ponte` | 45 | Ponte estreita | Narrow bridge | W5-2 | [26](26-a-6-a-15-raw-rules.md) |
| A-25 | `A25_MaoDuplaAdiante` | 46 | Mão dupla adiante | Two-way traffic | W6-3 | [26](26-a-6-a-15-raw-rules.md) |
| A-32a | `A32a_TransitoPedestres` | 50 | Trânsito de pedestres | Pedestrian area | W11-2 | [26](26-a-6-a-15-raw-rules.md) |
| A-32b | `A32b_PassagemPedestres` | 51 | Passagem sinalizada pedestres | Marked crosswalk | W11-2 | [26](26-a-6-a-15-raw-rules.md) |
| A-39 | `A39_FerroviaSemBarreira` | 60 | Cruzamento sem barreira | Unguarded crossing | W10-1 | [26](26-a-6-a-15-raw-rules.md) |
| A-40 | `A40_FerroviaComBarreira` | 61 | Cruzamento com barreira | Guarded crossing | W10-3 | [26](26-a-6-a-15-raw-rules.md) |
| A-16 | `A16_BondeVLT` | 62 | Bonde / VLT | Tram crossing | W10-5 | [26](26-a-6-a-15-raw-rules.md) |
| A-42a | `A42a_InicioPistaDupla` | 70 | Início de pista dupla | Opposite-flow separation start | W6-1 | [26](26-a-6-a-15-raw-rules.md) |
| A-42b | `A42b_FimPistaDupla` | 71 | Fim de pista dupla | Opposite-flow separation end | W6-2 | [26](26-a-6-a-15-raw-rules.md) |
| A-42c | `A42c_PistaDividida` | 72 | Pista dividida | Same-direction flow split start | W6-1 | [26](26-a-6-a-15-raw-rules.md) |
| A-42d | `A42d_FimPistaDividida` | 74 | Fim de pista dividida | Same-direction flow split end (Case 1a lane table) | W6-2 | [26](26-a-6-a-15-raw-rules.md) |

**Reserved:** ints `21`, `26–29`, `34–38`, `49`, `52–59`, `63–69`, `75–79`, `80–127` for plates not in v1 detectors (incl. deferred A-33a/b = 52/53).

---

## Net kind and vehicle gates (CS2)

| Gate | Applies to | Rule |
|------|------------|------|
| **Roads-only junction** | **A-6**, **A-7a/b**, **A-8**, **A-9**, **A-12**, **A-13a/b** ([26](26-a-6-a-15-raw-rules.md)) | Every incident **leg** used for topology at the node must be [`AdrNetKind.Road`](../../../BelzontAdr/Utils/AdrNetKind.cs) via [`IsRoadEdge`](../../../BelzontAdr/Utils/AdrNetKind.cs). If **any** incident edge is Train / Tram / Pathway / etc., **do not** emit road crossing signs — use **A-40** / **A-16** at that node instead. |
| **Car-capable member** | **A-40**, **A-16**, intersection codes on member approach | Member edge at the condition must have at least one **car / road** lane (`LaneFlags.Road` on net lanes — same filters as [`AdrAggregateMarkerPoseUtil`](../../../BelzontAdr/Utils/AdrAggregateMarkerPoseUtil.cs) / chain walk). |
| **Train on other leg** | **A-40** / **A-39** | `AdrNetKind.Train` + car-capable member; **A-40** when `HasComponent<Gate>(node)`; **A-39** when LC flags without `Gate` ([23](23-warning-sign-verified-backend-apis.md) PR-WS-03). Track leg: `TrackTypes.Train` (PR-WS-08). |
| **Tram on other leg** | **A-16** | Incident edge `AdrNetKind.Tram` (or track with **tram** type); road leg car-capable, tram leg tram-capable (PR-WS-08). |
**Two-way gate** (below) is **additional** to roads-only, not a substitute.

**Future plates:** add rows using **exact CTB ids**; never add synthetic `a` on single-plate numbers.

**i18n:** glossary keys `K45::ADR.vuio[glossary.ctbWarning.{enumName}]` — **long plate names only** (no `A-…` code in the string). Official PT-BR titles: [25](25-ctb-serie-a-plate-names-ptbr.md). Plate ids in UI: `referenceLabel` / `CtbWarningSignReferenceUtil`.

**Two-way gate:** **A-6**, **A-7a/b**, **A-8**, **A-9** detectors run only if ∃ incident road edge with `!CrossSection.IsOneWay` ([15](15-warning-sign-detection-overview.md)).

---

## Precedence (semantic duplicates only)

Apply **after** all detectors produced raw candidates on the **full chain**. **Do not** use precedence to drop signs merely because they are closer than 100 m.

### Duplicate definition

Remove the **lower-priority** entry when **both** match:

- Same `CtbWarningSignCode`
- Same `conditionAnchor` (+ same `TrafficSignAnchorKind`)
- Same oriented **travel direction** (chain-forward vs reverse segment flag)
- **`EdgeCurve`:** same `conditionChainMeter` (rounded dm) — multiple curve hazards on one member edge stay distinct

### Ordered precedence (higher wins — keep one)

| Rank | Code family (variants) | Rationale |
|------|------------------------|-----------|
| 1 | A-12 | Supersedes **A-6** at same node (MBST: no A-6 at rotatória) |
| 2 | A-14 | Supersedes **A-6** at signalized node when both fire |
| 3 | A-40 / A-39 / A-16 | Supersedes **A-6** (and other road-only intersection codes) at rail / tram nodes (**A-39** and **A-40** mutually exclusive per node) |
| 4 | A-13a/b | Prefer over **A-7a/b** when Step D.9 merge topology matches ([26](26-a-6-a-15-raw-rules.md)); **A-10** wins earlier at Step B when one-way acute join matches |
| 5 | *(reserved)* | **A-1 … A-5** — composite / sharp vs gentle handled only in [17](17-detection-curve-geometry.md); post-process does not remove curve codes |
| 6 | Remaining | Stable enum order as tie-break |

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
| A-33a / A-33b | 200 | School zone / school crossing (deferred; not shipped) |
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

Run **separately** per `TravelDirection` (AlongChain vs AgainstChain). Do not mix the two lanes in one push — otherwise AgainstChain ideals (higher chain meters) get stacked with AlongChain and generator `min(spaced, ideal)` undoes gaps.

**AlongChain** (meters increase with travel):

1. Sort by `idealChainMeterSign` ascending (tie per **Tie sort** above).
2. `placed[0] = clamp(ideal[0], 0, chainLength)`.
3. For `i > 0`: `placed[i] = clamp(max(ideal[i], placed[i-1] + minSignSpacingMeters), 0, chainLength)`.

**AgainstChain** (meters decrease with travel):

1. Sort by `idealChainMeterSign` **descending**.
2. `placed[0] = clamp(ideal[0], 0, chainLength)`.
3. For `i > 0`: `placed[i] = clamp(min(ideal[i], placed[i-1] − minSignSpacingMeters), 0, chainLength)`.

Then recompute distance metadata with travel-aware upstream (sign → condition **start** / **end**). Map `placed[i]` → `(edge, curvePos)` via [`TryMapChainDistanceToEdge`](../../../BelzontAdr/Utils/AdrAggregateMarkerChainUtil.cs).

### Terminal overflow

If AlongChain `placed[i]` hits `chainLength` while `ideal[i]` demanded further downstream (or AgainstChain piles at `0`):

1. Try **backward push** within that travel lane while preserving ≥ 100 m gaps (document max iterations).
2. If still infeasible: **clamp** at the lane end; log/debug only in implement.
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
| i18n              | Glossary = long names per [25](25-ctb-serie-a-plate-names-ptbr.md) (no codes in translated strings); `referenceLabel` carries CTB/MUTCD/Vienna codes per `TrafficSignReferenceSystem` |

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