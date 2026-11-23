# Sprint 017 dogfood notes (MK-09)

*Sprint: ADR aggregate mileage markers · Board MK-09 **0107***

## Code-complete (build verified)

- Components, reconcile, mileage generator, spawn (Secondary+Owner+Attached), SIP RoadMark gate, WE owned resolve, SIP/tool enable+interval, Addresses kind tab, i18n master append.
- Dirty: membership `EnsureNameDirty` → marker dirty; highway/marker-rules SIP setters; maintenance remap; kind-settings `IsDirty` pass in reconcile.
- `kcs2m_build_verify` Debug OK after MK-01…MK-07.

## In-game residual (human playtest — not blocking board close of MK-09 code DoD)

- Enable mileage on a highway ADR aggregate; confirm posts at 0 + intervals.
- Two-way+median → up to 4 laterals; one-way / fallback → Left+Right.
- WE CUSTOM_N text; manuals still RoadMark; generated not.
- Disable mileage / clear highway → generated removed only.
- Dense-interval smoke (no hard density fail gate).
- Optional: DefaultTool mesh-hit feel on Secondary markers.

Record findings here when dogfooded in-game.
