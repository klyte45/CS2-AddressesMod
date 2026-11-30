import {
    AggregateMarkerKindDefaults,
    AggregateMarkerKindService,
    AggregateMarkerModelPresetSummary,
    AdrAggregateMarkerKind,
    TrafficSignReferenceSystem,
    WarningSignCatalogCodeOption,
    replaceArgs,
} from "adr";
import { LocElementType, VanillaComponentResolver, VanillaWidgets } from "@klyte45/vuio-commons";
import { DropdownItem, LocElement } from "cs2/bindings";
import { ConfirmationDialog, Portal, Scrollable } from "cs2/ui";
import { FocusDisabled } from "cs2/input";
import { useCallback, useEffect, useMemo, useState } from "react";
import { translate } from "utility/translate";
import { KindDefaultsSettingsCard } from "./KindDefaultsSettingsCard";
import styles from "./aggregateMarkerKindSettings.module.scss";
import {
    composePresetStoredName,
    maxSuffixLength,
    parsePresetStoredName,
} from "./warningSignPresetName";
import { compareReferenceLabels } from "./warningSignSort";

const WARNING_SIGN_KIND: AdrAggregateMarkerKind = 2;
const WARNING_SIGN_MAX_PRESETS = 141;

const catalogFoldExpanded: Record<number, boolean> = {};
const getFoldExpanded = (kind: number) => catalogFoldExpanded[kind] ?? false;
const setFoldExpanded = (kind: number, expanded: boolean) => {
    catalogFoldExpanded[kind] = expanded;
};

const REFERENCE_SYSTEM_ITEMS: DropdownItem<number>[] = [
    {
        value: TrafficSignReferenceSystem.Mbst,
        displayName: { __Type: LocElementType.String, value: translate("warningSign.referenceSystem.mbst") } as LocElement,
    },
    {
        value: TrafficSignReferenceSystem.Mutcd,
        displayName: { __Type: LocElementType.String, value: translate("warningSign.referenceSystem.mutcd") } as LocElement,
    },
    {
        value: TrafficSignReferenceSystem.Vienna,
        displayName: { __Type: LocElementType.String, value: translate("warningSign.referenceSystem.vienna") } as LocElement,
    },
];

function presetDropdownLabel(preset: AggregateMarkerModelPresetSummary): string {
    if (preset.formattedDisplayName && preset.formattedDisplayName.length > 0) {
        return preset.formattedDisplayName;
    }
    return preset.displayName;
}

function resolveSignCode(parsed: number, catalogCodes: WarningSignCatalogCodeOption[]): number {
    if (parsed > 0 && catalogCodes.some((c) => c.signCode === parsed)) {
        return parsed;
    }
    return catalogCodes[0]?.signCode ?? parsed;
}

function signCodeDropdownLabel(row: WarningSignCatalogCodeOption): string {
    const reference = row.referenceLabel.length > 0 ? row.referenceLabel : `[${row.signCode}]`;
    if (!row.glossaryKey) {
        return reference;
    }
    const glossary = translate(row.glossaryKey);
    if (!glossary || glossary === row.glossaryKey) {
        return reference;
    }
    return `${reference} — ${glossary}`;
}

export const WarningSignCatalogSection = ({ catalogReloadToken }: { catalogReloadToken: number }) => {
    const VR = VanillaComponentResolver.instance;
    const VW = VanillaWidgets.instance;
    const StringDD = VW?.DropdownField<string>();
    const NumberDD = VW?.DropdownField<number>();
    const StringInput = VW?.StringInputField;

    const [presets, setPresets] = useState<AggregateMarkerModelPresetSummary[]>([]);
    const [selectedPresetId, setSelectedPresetId] = useState("");
    const [presetSignCode, setPresetSignCode] = useState(0);
    const [nameSuffix, setNameSuffix] = useState("");
    const [catalogCodes, setCatalogCodes] = useState<WarningSignCatalogCodeOption[]>([]);
    const [clipboardReady, setClipboardReady] = useState(false);
    const [expanded, setExpanded] = useState(() => getFoldExpanded(WARNING_SIGN_KIND));
    const [removeConfirmOpen, setRemoveConfirmOpen] = useState(false);
    const [referenceSystem, setReferenceSystem] = useState(TrafficSignReferenceSystem.Mbst);

    const selectedPreset = useMemo(
        () => presets.find((p) => p.id === selectedPresetId) ?? presets[0],
        [presets, selectedPresetId],
    );

    const signCodeDropdownItems: DropdownItem<number>[] = useMemo(
        () =>
            [...catalogCodes]
                .sort((a, b) => compareReferenceLabels(a.referenceLabel, b.referenceLabel))
                .map((row) => ({
                    value: row.signCode,
                    displayName: {
                        __Type: LocElementType.String,
                        value: signCodeDropdownLabel(row),
                    } as LocElement,
                })),
        [catalogCodes, referenceSystem],
    );

    const presetDropdownItems: DropdownItem<string>[] = useMemo(
        () =>
            [...presets]
                .sort((a, b) =>
                    compareReferenceLabels(presetDropdownLabel(a), presetDropdownLabel(b)),
                )
                .map((preset) => ({
                    value: preset.id,
                    displayName: {
                        __Type: LocElementType.String,
                        value: presetDropdownLabel(preset),
                    } as LocElement,
                })),
        [presets],
    );

    const storedDisplayName = useMemo(
        () => (presetSignCode > 0 ? composePresetStoredName(presetSignCode, nameSuffix) : ""),
        [presetSignCode, nameSuffix],
    );

    const suffixMaxLength = useMemo(() => maxSuffixLength(presetSignCode), [presetSignCode]);

    const syncNameFromPreset = useCallback(
        (displayName: string | undefined) => {
            const parsed = parsePresetStoredName(displayName ?? "");
            const code = resolveSignCode(parsed.signCode, catalogCodes);
            setPresetSignCode(code);
            setNameSuffix(parsed.suffix.slice(0, maxSuffixLength(code)));
        },
        [catalogCodes],
    );

    const refresh = useCallback(async () => {
        const list = await AggregateMarkerKindService.listPresets(WARNING_SIGN_KIND);
        const codes = await AggregateMarkerKindService.listWarningSignCatalogCodes();
        setPresets(list);
        setCatalogCodes(codes);
        setClipboardReady(await AggregateMarkerKindService.getClipboardHasPayload());
        setReferenceSystem(await AggregateMarkerKindService.getReferenceSystem());
        setSelectedPresetId((current) => {
            if (list.some((p) => p.id === current)) {
                return current;
            }
            return list[0]?.id ?? "";
        });
    }, []);

    useEffect(() => {
        void refresh();
    }, [refresh, catalogReloadToken]);

    useEffect(() => {
        syncNameFromPreset(selectedPreset?.displayName);
    }, [selectedPreset?.id, selectedPreset?.displayName, syncNameFromPreset]);

    const commitPresetIdentity = useCallback(
        async (code: number, suffix: string) => {
            if (!selectedPreset || code <= 0) {
                return;
            }
            const value = composePresetStoredName(code, suffix);
            if (value === selectedPreset.displayName) {
                return;
            }
            await AggregateMarkerKindService.renamePreset(WARNING_SIGN_KIND, selectedPreset.id, value);
            await refresh();
        },
        [selectedPreset, refresh],
    );

    const onSignCodeChange = (code: number) => {
        const nextSuffix = nameSuffix.slice(0, maxSuffixLength(code));
        setPresetSignCode(code);
        setNameSuffix(nextSuffix);
        void commitPresetIdentity(code, nextSuffix);
    };

    const onNameSuffixChange = (v: string) => {
        setNameSuffix(v.slice(0, suffixMaxLength));
    };

    const onNameSuffixCommit = () => {
        void commitPresetIdentity(presetSignCode, nameSuffix.slice(0, suffixMaxLength));
    };

    const onAdd = async () => {
        const added = await AggregateMarkerKindService.addPreset(WARNING_SIGN_KIND);
        if (added?.id) {
            setSelectedPresetId(added.id);
        }
        await refresh();
    };

    const load = useCallback(async () => {
        if (!selectedPreset) {
            throw new Error("No preset selected");
        }
        const preset = await AggregateMarkerKindService.getPreset(WARNING_SIGN_KIND, selectedPreset.id);
        return preset.defaults;
    }, [selectedPreset]);

    const save = useCallback(
        async (data: AggregateMarkerKindDefaults, options?: { silent?: boolean }) => {
            if (!selectedPreset || presetSignCode <= 0) {
                return;
            }
            const value = composePresetStoredName(presetSignCode, nameSuffix);
            if (value !== selectedPreset.displayName) {
                await AggregateMarkerKindService.renamePreset(WARNING_SIGN_KIND, selectedPreset.id, value);
            }
            await AggregateMarkerKindService.setPreset(WARNING_SIGN_KIND, selectedPreset.id, value, data);
            if (!options?.silent) {
                await refresh();
            }
        },
        [selectedPreset, presetSignCode, nameSuffix, refresh],
    );

    const onCopy = async () => {
        if (!selectedPreset) {
            return;
        }
        const preset = await AggregateMarkerKindService.getPreset(WARNING_SIGN_KIND, selectedPreset.id);
        await AggregateMarkerKindService.copyKindDefaultsToClipboard(preset.defaults);
        setClipboardReady(true);
    };

    const onPaste = async () => {
        if (!selectedPreset) {
            return;
        }
        await AggregateMarkerKindService.pasteKindDefaultsFromClipboard(WARNING_SIGN_KIND, selectedPreset.id);
        await refresh();
    };

    const onRemoveConfirmed = async () => {
        if (!selectedPreset) {
            return;
        }
        setRemoveConfirmOpen(false);
        await AggregateMarkerKindService.removePreset(WARNING_SIGN_KIND, selectedPreset.id);
        await refresh();
    };

    const onReferenceSystem = async (system: number) => {
        await AggregateMarkerKindService.setReferenceSystem(system);
        setReferenceSystem(system);
        await refresh();
    };

    if (!VR || !StringDD || !NumberDD || !StringInput) {
        return <></>;
    }

    const canAdd = presets.length < WARNING_SIGN_MAX_PRESETS;
    const canRemove = presets.length > 0;
    const removeConfirmName = selectedPreset ? presetDropdownLabel(selectedPreset) : "";
    const canEditName = Boolean(selectedPreset) && catalogCodes.length > 0 && presetSignCode > 0;

    return (
        <>
            <VR.InfoSectionFoldout
                disableFocus={true}
                header={translate("aggregateMarkerSettings.warningSignKindSection")}
                initialExpanded={expanded}
                onToggleExpanded={(next) => {
                    setExpanded(next);
                    setFoldExpanded(WARNING_SIGN_KIND, next);
                }}
            >
                <FocusDisabled>
                    <div className={`${styles.card} k45_btnHost`}>
                        <div className={styles.cardBody}>
                            <VR.InfoRow
                                disableFocus
                                left={<>{translate("warningSign.referenceSystemLabel")}</>}
                                right={
                                    <FocusDisabled>
                                        <div>
                                            <NumberDD
                                                items={REFERENCE_SYSTEM_ITEMS}
                                                value={referenceSystem}
                                                onChange={(v) => {
                                                    void onReferenceSystem(v);
                                                }}
                                            />
                                        </div>
                                    </FocusDisabled>
                                }
                            />
                            <VR.InfoRow
                                disableFocus
                                left={<>{translate("aggregateMarkerSettings.activePreset")}</>}
                                right={
                                    <FocusDisabled>
                                        <div className={styles.presetSelectRow}>
                                            <StringDD
                                                className={styles.presetSelectDropdown}
                                                items={presetDropdownItems}
                                                value={selectedPreset?.id ?? ""}
                                                disabled={presets.length === 0}
                                                onChange={(id) => setSelectedPresetId(id)}
                                            />
                                            <button type="button" className="positiveBtn" disabled={!canAdd} onClick={() => { void onAdd(); }}>
                                                {translate("aggregateMarkerSettings.addPreset")}
                                            </button>
                                            <button
                                                type="button"
                                                className="negativeBtn"
                                                disabled={!canRemove || !selectedPreset}
                                                onClick={() => setRemoveConfirmOpen(true)}
                                            >
                                                {translate("aggregateMarkerSettings.removePreset")}
                                            </button>
                                        </div>
                                    </FocusDisabled>
                                }
                            />
                            <div className={styles.presetNameSplitRow}>
                                <VR.InfoRow
                                    disableFocus
                                    className={styles.presetNameSplitCell}
                                    left={<>{translate("warningSign.presetPlate")}</>}
                                    right={
                                        <FocusDisabled>
                                            <NumberDD
                                                className={styles.presetSignCodeDropdown}
                                                items={signCodeDropdownItems}
                                                value={presetSignCode}
                                                disabled={!canEditName}
                                                onChange={onSignCodeChange}
                                            />
                                        </FocusDisabled>
                                    }
                                />
                                <VR.InfoRow
                                    disableFocus
                                    className={styles.presetNameSplitCell}
                                    left={<>{translate("aggregateMarkerSettings.presetName")}</>}
                                    right={
                                        <FocusDisabled>
                                            <StringInput
                                                className={`${VW.editorItemModule?.input ?? ""} ${styles.presetNameSuffixField}`.trim()}
                                                value={nameSuffix}
                                                maxLength={suffixMaxLength}
                                                disabled={!canEditName}
                                                onChange={onNameSuffixChange}
                                                onChangeEnd={onNameSuffixCommit}
                                            />
                                        </FocusDisabled>
                                    }
                                />
                            </div>
                            {selectedPreset ? (
                                <KindDefaultsSettingsCard
                                    embedded
                                    cardTitle=""
                                    reloadKey={`${WARNING_SIGN_KIND}-${selectedPreset.id}-${storedDisplayName}`}
                                    load={load}
                                    save={save}
                                />
                            ) : null}
                            <div className={styles.presetClipboardActions}>
                                <button type="button" className="neutralBtn" disabled={!selectedPreset} onClick={() => { void onCopy(); }}>
                                    {translate("aggregateMarkerSettings.copyKindDefaults")}
                                </button>
                                <button
                                    type="button"
                                    className="neutralBtn"
                                    disabled={!clipboardReady || !selectedPreset}
                                    onClick={() => { void onPaste(); }}
                                >
                                    {translate("aggregateMarkerSettings.pasteKindDefaults")}
                                </button>
                            </div>
                        </div>
                    </div>
                </FocusDisabled>
            </VR.InfoSectionFoldout>
            {removeConfirmOpen && selectedPreset && (
                <Portal>
                    <ConfirmationDialog
                        title={translate("aggregateMarkerSettings.removePresetConfirmTitle")}
                        message={replaceArgs(translate("aggregateMarkerSettings.removePresetConfirmBody"), {
                            name: removeConfirmName,
                        })}
                        confirm={translate("aggregateMarkerSettings.removePresetConfirmYes")}
                        cancel={translate("aggregateMarkerSettings.removePresetConfirmNo")}
                        onConfirm={() => { void onRemoveConfirmed(); }}
                        onCancel={() => setRemoveConfirmOpen(false)}
                    />
                </Portal>
            )}
        </>
    );
};