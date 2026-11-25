# Named marker model presets — up to 20 per kind

*Added: 2026-11-24 · Supersedes model-count / index rules in [09](09-settings-units-and-addresses-tab.md), [11](11-mileage-markers-sprint-roadmap.md) MK-07 kind tab, [13](13-road-entrance-markers-design-and-roadmap.md) EN-01/04/05 · Foundation unchanged: [02](02-ownership-and-nonselect.md)–[04](04-coexistence-and-we.md), [03](03-generator-framework-and-mileage.md) generators*

## Goal

Evolve city-wide **kind settings** and per-highway **model selection** so each `AdrAggregateMarkerKind` can maintain **1–20 named presets** (stable `Hash128` + display name + existing `KindDefaults` payload). Highways link to a preset by **id**, not array index. Regional **Marking styles** uses **foldable sections per kind**; highway SIP shows **model dropdown rows only when that kind is enabled**.

**Delivery status:** **Shipped** in product (2026-11). MM-01…MM-08 map to `AggregateMarkerModelPreset`, `AdrAggregateMarkerKindSettingsSystem` **serialize v3**, `ADRNameAggregateMarkerRules` **v2** (`mileageModelId` / `roadEntranceModelId`), regional `AggregateMarkerKindCatalogCmp`, highway model dropdowns in `HighwayAggregateSettings.tsx`. Kanban history optional — board tasks only when explicitly requested.

## Prerequisites

| Depends on | Why |
|------------|-----|
| MK-01…MK-09 + EN delivery (shipped) | Reconcile, `KindDefaults`, `ADRNameAggregateMarkerRules`, regional marking tab |
| This design pack | Locked rules below |

Do **not** change generator geometry, slot ids, or ownership ([03](03-generator-framework-and-mileage.md), [13](13-road-entrance-markers-design-and-roadmap.md) algorithm sections).

## Scope

| In | Out |
|----|-----|
| Unified per-kind preset list (1–20), name (≤30), `Hash128` id | Changing mileage / road-entrance placement algorithms |
| `mileageModelId` + `roadEntranceModelId` on aggregate rules | Per-instance picker / hide |
| Migration from v1 index + single mileage defaults | Retiring manual placeable markers |
| Regional UI: collapsed kind sections, add/remove, copy/paste `KindDefaults` | `navigator.clipboard` (use backend binder) |
| SIP/tool: conditional model rows; dropdown labels = preset **names** | Numeric citywide density caps |
| New-city factory: **1 preset/kind**, both **MotorwaySign01 Placeholder**, **Y = -90°** | WE formula locks for entrance signs |

---

## Locked product rules

### Preset record — `AggregateMarkerModelPreset` (name TBD at implement)

| Field | Rule |
|-------|------|
| `id` | `Colossal.Hash128`, assigned on create, **immutable** until preset deleted |
| `displayName` | Player string, max **30** chars after trim; UTF-8; shown in highway dropdowns |
| `defaults` | Existing `KindDefaults` (`useCustomAsset`, WE layout, offsets, etc.) — unchanged shape |

### Catalog — per `AdrAggregateMarkerKind`

| Topic | Rule |
|-------|------|
| Count | **1–20** presets per kind (compact list; not fixed 20 with empty slots) |
| Storage (save) | Serialized **array/list** per kind in `AdrAggregateMarkerKindSettingsSystem` (version bump) |
| Index (runtime) | Rebuild `Dictionary<Hash128, int>` after deserialize — **not** saved |
| **New city / `SetDefaults`** | **One** Mileage + **one** RoadEntrance preset; **same factory payload:** `useCustomAsset = true`, prefab **`MotorwaySign01 Placeholder`**, type `AdrAggregateMarkerPrefabUtil.HighwayMarkerPrefabType`, **`rotationOffset.y = -90`** |
| Factory **names** | **Per-kind i18n** (e.g. default mileage marker / default reassurance sign); editable after |
| **Add preset** | New `Hash128`, factory seed above, default name from per-kind i18n (optional numeric suffix); disabled at 20 |
| **Remove preset** | Disabled at 1; highways with removed id → **clear id** on next validation |
| **Rename** | Binder `renamePreset(kind, id, name)`; clamp 30 chars |

### Clipboard (KindDefaults only)

| Topic | Rule |
|-------|------|
| Scope | One **city-scoped** clipboard slot in kind-settings system: `KindDefaults.UIData` |
| Copy | From any preset row; does **not** copy id or display name |
| Paste | Into any preset row, **any kind**; overwrites `defaults` only; dirty reconcile |
| API | Backend binders only — **no** `navigator.clipboard` (cohtml) |

### Per-highway — `ADRNameAggregateMarkerRules` v2

| Field | Rule |
|-------|------|
| Keep | `mileageEnabled`, `mileageIntervalMeters`, `mileageIntervalUnitOverride`, `roadEntranceEnabled` |
| Remove | `roadEntranceModelSlot` (`byte`) |
| Add | `mileageModelId`, `roadEntranceModelId` (`Hash128`) |
| Zero id | Unset |
| Validation (deserialize, SIP read, reconcile pre-spawn) | Non-zero id ∉ catalog → **clear id** |
| Enabled + invalid/missing id | **Keep enable flag**; **generate nothing** for that kind; **no** SIP warning; **no** auto-disable |
| New aggregate / post-migration | Default each model id to **first preset** in catalog order for that kind |
| Spawn resolve | `GetDefaultsForAggregateSpawn` → lookup preset by kind + rules id; missing → no defaults apply (aligns with silent no spawn) |

### Highway SIP + Road Grouping ([`HighwayAggregateSettings.tsx`](../../../_Frontends/UI/k45_adr_vuio/src/components/HighwayAggregateSettings.tsx))

| Topic | Rule |
|-------|------|
| Mileage interval | Keep current enable + interval dropdown behavior |
| Mileage **model** | **Separate** row; dropdown options = `{ value: id.ToString(), label: displayName }`; visible **only when `mileageEnabled`** |
| Road entrance enable | Unfuse from model list (dedicated enable control; align with mileage interval pattern) |
| Road entrance **model** | Same dropdown shape; visible **only when `roadEntranceEnabled`** |
| Cohtml | Prefer keep-mounted rows + deferred SIP reload where existing comments require |

### Regional — Marking styles subtab ([`RegionEditor.tsx`](../../../_Frontends/UI/k45_adr_vuio/src/settings/tabs/region/RegionEditor.tsx))

| Topic | Rule |
|-------|------|
| Layout | **One foldable block per kind** (Mileage, Road entrance / reassurance, …) |
| Fold | Session cache keyed by kind — pattern like [`AddressesInfoOptionsComponent`](../../../_Frontends/UI/k45_adr_vuio/src/components/AddressesInfoOptionsComponent.tsx); default **collapsed** |
| Body | For each preset: name field + [`KindDefaultsSettingsCard`](../../../_Frontends/UI/k45_adr_vuio/src/settings/tabs/aggregateMarkers/KindDefaultsSettingsCard.tsx) + copy/paste actions |
| Actions | Add (factory), remove (min 1), rename, copy/paste |

### i18n (implement time)

Section titles, add/remove/rename, per-kind factory preset names, copy/paste labels — **not** player preset names in dropdowns. Full locale coverage via `kcs2m_i18n_*`.

---

## Data flow

```text
City save: AdrAggregateMarkerKindSettingsSystem
  └─ per kind: List<AggregateMarkerModelPreset>  (1..20)
       └─ id, displayName, KindDefaults

Aggregate: ADRNameAggregateMarkerRules
  └─ mileageEnabled + mileageModelId
  └─ roadEntranceEnabled + roadEntranceModelId

Reconcile spawn: rules id → catalog lookup → ApplyKindDefaults(marker, defaults)
```

```mermaid
flowchart LR
  subgraph citySave [City save]
    Catalog[KindModelCatalog per kind]
    Catalog --> Preset1["Hash128 + name + KindDefaults"]
    Catalog --> PresetN["up to 20"]
  end
  subgraph aggregate [Highway aggregate]
    Rules[MarkerRules enabled + model ids]
  end
  Rules -->|resolve| Catalog
  Catalog --> Reconcile[Spawn / refresh markers]
```

---

## Serialization and migration

### Version bumps

| Host | From | To |
|------|------|-----|
| `AdrAggregateMarkerKindSettingsSystem` | `CURRENT_VERSION = 2` (dict + roadEntrance[3]) | **3** — per-kind preset lists |
| `ADRNameAggregateMarkerRules` | `CURRENT_VERSION = 1` | **2** — model ids |

### New cities

Exactly **1** Mileage + **1** RoadEntrance preset; factory MotorwaySign01 Placeholder, **-90° Y**; per-kind i18n names.

### Existing saves

| Source | Target |
|--------|--------|
| `m_defaults[Mileage]` | **One** preset, new `Hash128`, per-kind i18n name; **payload = saved mileage `KindDefaults` unchanged** |
| `m_roadEntrancePresets[0..2]` | Up to **three** presets with new ids; names localized **Model 1…3** until player edits; **payload = each slot’s saved data** (EU/NA preserved) |
| `roadEntranceModelSlot` on aggregates | Map index → migrated preset id at that index (clamp if fewer presets) |
| Mileage aggregates | Set `mileageModelId` → migrated mileage preset id |
| Rules without road entrance fields | Defaults as today + model ids → first preset per kind after migration |

### Binder surface (sketch)

Prefix stays `aggregateMarkerKind.` unless renamed at implement.

| Method | Role |
|--------|------|
| `listPresets(kind)` | Summary: id, displayName (for SIP dropdowns + regional list) |
| `getPreset(kind, id)` | Full `KindDefaults.UIData` + name |
| `setPreset(kind, id, name?, defaults?)` | Patch; marks dirty |
| `addPreset(kind)` | Factory seed + new id |
| `removePreset(kind, id)` | Refuse if count=1; clear highway refs |
| `renamePreset(kind, id, name)` | Max 30 |
| `copyKindDefaultsToClipboard(defaults)` | City clipboard |
| `pasteKindDefaultsFromClipboard(kind, id)` | Apply clipboard to preset |
| `getClipboardHasPayload()` | UI enable paste |

Legacy binders (`getMileageDefaults`, `getRoadEntrancePreset(slotIndex)`, …) removed; frontend uses `listPresets` / per-id binders.

---

## Epic / sprint (historical)

| Field | Value |
|-------|--------|
| Epic label | **ADR marker named presets** |
| Epic slug | `adr-mdl-preset` (≤15 chars) |
| Status | **Delivered** |
| Effort band | Single sprint; **MM-05** was the L spike |

---

## Task catalog

| Order | ID | Title | Size | Depends | Outcome |
|-------|-----|-------|------|---------|---------|
| 1 | MM-01 | Types: `MarkerModelPreset`, unified per-kind catalog, serialize v3, runtime guid index | M | — | City save 1–20 presets per kind |
| 2 | MM-02 | Rules v2: `mileageModelId` / `roadEntranceModelId`, validation, migration from slot byte | M | MM-01 | Aggregates load/save ids |
| 3 | MM-03 | Reconcile + `GetDefaultsForAggregateSpawn` by Hash128; silent no spawn if id missing | S | MM-02 | Spawn uses named preset |
| 4 | MM-04 | Binders: list/get/set/add/remove/rename + clipboard + SIP DTO summaries | M | MM-01 | Frontend API complete |
| 5 | MM-05 | Regional UI: session-collapsed kind sections, preset list, name 30, add/remove, copy/paste | L | MM-04 | Marking styles |
| 6 | MM-06 | Highway SIP/tool: split enable vs model rows; dynamic name dropdowns | M | MM-04 | Per-highway model pick |
| 7 | MM-07 | i18n (factory names, UI chrome) + `kcs2m_build_verify` | M | MM-05–06 | Compile + locales |
| 8 | MM-08 | Dogfood + acceptance checklist below | S | MM-03–07 | Green |

```text
MM-01 ──► MM-02 ──► MM-03 ──► MM-08
  │
  └──► MM-04 ──► MM-05 ──┐
              └──► MM-06 ──┴──► MM-07
```

### MM-01 — Catalog types + persistence

- Replace `m_defaults` single entry + `m_roadEntrancePresets[3]` with `Dictionary<AdrAggregateMarkerKind, List<AggregateMarkerModelPreset>>` (or parallel lists).
- `EnsureCatalog(kind)` ensures ≥1 preset (factory on empty).
- Deserialize v2 → v3 migration per table above; rebuild guid index.

### MM-02 — Aggregate rules v2

- Serialize `Hash128` mileage/road entrance model ids; drop `roadEntranceModelSlot`.
- `ValidateAndSanitizeRules(ref rules, catalog)` on read paths.
- `CreateDefault()` sets ids to first preset of each kind (after catalog ensure).

### MM-03 — Spawn path

- Update [`GetDefaultsForAggregateSpawn`](../../../BelzontAdr/Systems/AdrAggregateMarkerKindSettingsSystem.cs) for **both** kinds by id.
- Generator gates unchanged; only defaults source changes.

### MM-04 — Binders + DTO

- [`AdrSelectionInfoPanelSystem`](../../../BelzontAdr/Systems/AdrSelectionInfoPanelSystem.cs): expose model ids + `PresetSummary[]` per kind for dropdowns.
- Clipboard fields on kind-settings system (non-serialized).

### MM-05 — Regional VUIO

- Replace flat [`AggregateMarkerKindSettingsCmp`](../../../_Frontends/UI/k45_adr_vuio/src/settings/tabs/aggregateMarkers/AggregateMarkerKindSettingsCmp.tsx) + [`RoadEntrancePresetsSettingsCmp`](../../../_Frontends/UI/k45_adr_vuio/src/settings/tabs/aggregateMarkers/RoadEntrancePresetsSettingsCmp.tsx) with `AggregateMarkerKindCatalogCmp` (one collapsible section per kind).

### MM-06 — Highway UX

- Refactor [`HighwayAggregateSettings.tsx`](../../../_Frontends/UI/k45_adr_vuio/src/components/HighwayAggregateSettings.tsx): load preset list from DTO; string dropdown values; conditional model rows.

### MM-07 — i18n + build

- Master append factory name keys per kind; copy/paste/section strings; remove obsolete Model 1/2/3 **highway** dropdown keys if unused.

### MM-08 — Acceptance

- Checklist below in same sprint.

---

## File touch map (MM sprint)

See amended [05-change-map-and-mk-catalog.md](05-change-map-and-mk-catalog.md) section **F. Named presets (MM-*)**.

Primary paths:

- `BelzontAdr/Systems/AdrAggregateMarkerKindSettingsSystem.cs`
- `BelzontAdr/Components/ADRNameAggregateMarkerRules.cs`
- `BelzontAdr/Systems/AdrSelectionInfoPanelSystem.cs`
- `BelzontAdr/Systems/AdrAggregateMarkerReconcileSystem.cs`
- `_Frontends/UI/k45_adr_vuio/src/settings/tabs/aggregateMarkers/*`
- `_Frontends/UI/k45_adr_vuio/src/settings/tabs/region/RegionEditor.tsx`
- `_Frontends/UI/k45_adr_vuio/src/components/HighwayAggregateSettings.tsx`
- `_Frontends/UI/k45_adr_vuio/src/adr/index.ts`

---

## Acceptance checklist

- [x] New city / factory add: `KindDefaults.CreateFactorySeed()` → MotorwaySign01 Placeholder, **-90° Y**
- [x] Factory **display** name via i18n `aggregateMarkerSettings.factoryPresetDefault` (shared across kinds; per-kind factory keys remain **Later**)
- [x] Each kind supports **1–20** presets; add/remove/rename; `MaxPresetsPerKind = 20`
- [x] Preset **names** ≤30 chars in highway dropdowns
- [x] Highway **mileage model** row only when mileage enabled; reassurance model when `showReassuranceSignModel`
- [x] Aggregate **Hash128** ids; `GetDefaultsForAggregateSpawn` + `IsGenerationAllowedForKind`
- [x] Invalid/deleted preset id **cleared**; silent no spawn while kind enabled
- [x] Remove preset clears referencing highway ids
- [x] Regional **foldable** kind sections (`catalogFoldExpanded` session cache)
- [x] **Copy/paste KindDefaults** (backend clipboard)
- [x] v1→v3 migration: mileage + road entrance presets + slot → `roadEntranceModelId`
- [x] Mileage / road-entrance generator geometry unchanged
- [x] i18n for catalog chrome + factory default string
- [x] MM-01…MM-08 delivered in product

## Resolved decisions (2026-11-24)

| Subject | Decision |
|---------|----------|
| Invalid model while enabled | Silent no spawn |
| Add preset | Factory MotorwaySign01, -90° Y |
| Clipboard | Backend `KindDefaults` clipboard; cross-kind paste |
| Foldable UI | Session collapse cache (SIP pattern) |
| Factory display name | Per-kind i18n |

## Later (not this epic)

- Duplicate preset as explicit action (optional; paste covers most flows)
- Preset reorder / drag (catalog order = list order only)
- Import/export preset packs between cities

---

## WarningSign kind exception ([15](15-warning-sign-detection-overview.md))

**MM prerequisite satisfied.** When **`AdrAggregateMarkerKind.WarningSign`** is implemented (WS epic):

| Doc 14 rule | WarningSign override |
|-------------|----------------------|
| **New city / `SetDefaults`:** **1** factory preset / kind (`EnsureCatalog` → `CreateFactoryPreset`, MotorwaySign01 Placeholder) | **No** factory seed — **empty** catalog at new city; **no** auto row on `EnsureCatalog(WarningSign)` ([15](15-warning-sign-detection-overview.md)) |
| **Rules fallback** `TryGetFirstPresetId` when highway model id is default | **Do not apply** — per-code `warningSignBindings` stay **disabled** until player **Setup with first** / **Advanced**; generation iff **any** bound preset |
| Max **20** presets / kind | Max **`3 × N`** where `N` = shipped `CtbWarningSignCode` rows in [16](16-ctb-warning-sign-registry.md) |
| Free `displayName` (≤30) | **`[enum int]`** prefix — e.g. `[10]` — **not** CTB strings in the saved name |
| SIP / regional list labels | Raw name | **Formatted** via `TrafficSignReferenceSystem` (CTB / MUTCD / Vienna / future) + optional suffix ([16](16-ctb-warning-sign-registry.md)) |
| One `Hash128` per kind on highway rules | **Per-code map** `CtbWarningSignCode` → preset id or disabled ([15](15-warning-sign-detection-overview.md)) |
| Regional add/remove only | **+ Setup with first**, **Remove all**, **Advanced** per-code modal + **reference system** setting |

**Factory on user Add:** when the player adds a WarningSign catalog row, **`KindDefaults.CreateFactorySeed()`** (mesh / rotation) may still apply — same as other kinds. Only **automatic** factory preset creation at city bootstrap is **off**.

Mileage and RoadEntrance **unchanged**. WS-01 depends on MM catalog infrastructure; **`EnsureCatalog`** must **not** call `CreateFactoryPreset` for `WarningSign` on empty list.