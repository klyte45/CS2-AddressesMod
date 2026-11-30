import {
    AggregateMarkerKindDefaults,
    AggregateMarkerKindService,
    AggregateMarkerModelPresetSummary,
    AdrAggregateMarkerKind,
    replaceArgs,
} from "adr";
import { LocElementType, VanillaComponentResolver, VanillaWidgets } from "@klyte45/vuio-commons";
import { LocElement } from "cs2/bindings";
import { DropdownItem } from "cs2/bindings";
import { ConfirmationDialog, Portal, Scrollable } from "cs2/ui";
import { useCallback, useEffect, useMemo, useState } from "react";
import { HwPropsPresetsIoFooter } from "./HwPropsPresetsIoFooter";
import { translate } from "utility/translate";
import { KindDefaultsSettingsCard } from "./KindDefaultsSettingsCard";
import { WarningSignCatalogSection } from "./WarningSignCatalogSection";
import styles from "./aggregateMarkerKindSettings.module.scss";
import { FocusDisabled } from "cs2/input";

const catalogFoldExpanded: Record<number, boolean> = {};
const getFoldExpanded = (kind: number) => catalogFoldExpanded[kind] ?? false;
const setFoldExpanded = (kind: number, expanded: boolean) => {
    catalogFoldExpanded[kind] = expanded;
};

const KIND_SECTIONS: { kind: AdrAggregateMarkerKind; titleKey: string }[] = [
    { kind: 0, titleKey: "aggregateMarkerSettings.mileageKindSection" },
    { kind: 1, titleKey: "aggregateMarkerSettings.roadEntranceKindSection" },
];

const clampPresetName = (name: string) => name.trim().slice(0, 30);

const KindCatalogSection = ({
    kind,
    titleKey,
    catalogReloadToken,
}: {
    kind: AdrAggregateMarkerKind;
    titleKey: string;
    catalogReloadToken: number;
}) => {
    const VR = VanillaComponentResolver.instance;
    const VW = VanillaWidgets.instance;
    const StringDD = VW?.DropdownField<string>();
    const StringInput = VW?.StringInputField;

    const [presets, setPresets] = useState<AggregateMarkerModelPresetSummary[]>([]);
    const [selectedPresetId, setSelectedPresetId] = useState("");
    const [displayName, setDisplayName] = useState("");
    const [clipboardReady, setClipboardReady] = useState(false);
    const [expanded, setExpanded] = useState(() => getFoldExpanded(kind));
    const [removeConfirmOpen, setRemoveConfirmOpen] = useState(false);

    const selectedPreset = useMemo(
        () => presets.find((p) => p.id === selectedPresetId) ?? presets[0],
        [presets, selectedPresetId],
    );

    const presetDropdownItems: DropdownItem<string>[] = useMemo(
        () =>
            presets.map((preset) => ({
                value: preset.id,
                displayName: { __Type: LocElementType.String, value: preset.displayName } as LocElement,
            })),
        [presets],
    );

    const refresh = useCallback(async () => {
        const list = await AggregateMarkerKindService.listPresets(kind);
        setPresets(list);
        setClipboardReady(await AggregateMarkerKindService.getClipboardHasPayload());
        setSelectedPresetId((current) => {
            if (list.some((p) => p.id === current)) {
                return current;
            }
            return list[0]?.id ?? "";
        });
    }, [kind]);

    useEffect(() => {
        void refresh();
    }, [refresh, catalogReloadToken]);

    useEffect(() => {
        setDisplayName(selectedPreset?.displayName ?? "");
    }, [selectedPreset?.id, selectedPreset?.displayName]);

    const commitDisplayName = useCallback(async () => {
        if (!selectedPreset) {
            return;
        }
        const value = clampPresetName(displayName);
        if (!value || value === selectedPreset.displayName) {
            setDisplayName(selectedPreset.displayName);
            return;
        }
        await AggregateMarkerKindService.renamePreset(kind, selectedPreset.id, value);
        await refresh();
    }, [selectedPreset, displayName, kind, refresh]);

    const onAdd = async () => {
        const added = await AggregateMarkerKindService.addPreset(kind);
        if (added?.id) {
            setSelectedPresetId(added.id);
        }
        await refresh();
    };

    const load = useCallback(async () => {
        if (!selectedPreset) {
            throw new Error("No preset selected");
        }
        const preset = await AggregateMarkerKindService.getPreset(kind, selectedPreset.id);
        return preset.defaults;
    }, [kind, selectedPreset]);

    const save = useCallback(
        async (data: AggregateMarkerKindDefaults, options?: { silent?: boolean }) => {
            if (!selectedPreset) {
                return;
            }
            const value = clampPresetName(displayName);
            if (value !== selectedPreset.displayName) {
                await AggregateMarkerKindService.renamePreset(kind, selectedPreset.id, value);
            }
            await AggregateMarkerKindService.setPreset(kind, selectedPreset.id, value, data);
            if (!options?.silent) {
                await refresh();
            }
        },
        [kind, selectedPreset, displayName, refresh],
    );

    const onCopy = async () => {
        if (!selectedPreset) {
            return;
        }
        const preset = await AggregateMarkerKindService.getPreset(kind, selectedPreset.id);
        await AggregateMarkerKindService.copyKindDefaultsToClipboard(preset.defaults);
        setClipboardReady(true);
    };

    const onPaste = async () => {
        if (!selectedPreset) {
            return;
        }
        await AggregateMarkerKindService.pasteKindDefaultsFromClipboard(kind, selectedPreset.id);
        await refresh();
    };

    const onRemoveConfirmed = async () => {
        if (!selectedPreset) {
            return;
        }
        setRemoveConfirmOpen(false);
        await AggregateMarkerKindService.removePreset(kind, selectedPreset.id);
        await refresh();
    };

    if (!VR || !StringDD || !StringInput) {
        return <></>;
    }

    const canAdd = presets.length < 20;
    const canRemove = presets.length > 1;
    const removeConfirmName = selectedPreset?.displayName ?? "";

    return (
        <>
            <VR.InfoSectionFoldout
                disableFocus={true}
                header={translate(titleKey)}
                initialExpanded={expanded}
                onToggleExpanded={(next) => {
                    setExpanded(next);
                    setFoldExpanded(kind, next);
                }}
            >
                <FocusDisabled>
                    <div className={`${styles.card} k45_btnHost`}>
                        <div className={styles.cardBody}>
                            <VR.InfoRow
                                disableFocus
                                left={<>{translate("aggregateMarkerSettings.activePreset")}</>}
                                right={
                                    <div className={styles.presetSelectRow}>
                                        <StringDD
                                            className={styles.presetSelectDropdown}
                                            items={presetDropdownItems}
                                            value={selectedPreset?.id ?? ""}
                                            disabled={presets.length === 0}
                                            onChange={(id) => setSelectedPresetId(id)}
                                        />
                                        <button
                                            type="button"
                                            className="positiveBtn"
                                            disabled={!canAdd}
                                            onClick={() => { void onAdd(); }}
                                        >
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
                                }
                            />
                            <VR.InfoRow
                                disableFocus
                                left={<>{translate("aggregateMarkerSettings.presetName")}</>}
                                right={
                                    <StringInput
                                        className={VW.editorItemModule?.input}
                                        value={displayName}
                                        maxLength={30}
                                        disabled={!selectedPreset}
                                        onChange={(v) => setDisplayName(v.slice(0, 30))}
                                        onChangeEnd={() => { void commitDisplayName(); }}
                                    />
                                }
                            />
                            {selectedPreset ? (
                                <KindDefaultsSettingsCard
                                    embedded
                                    cardTitle=""
                                    reloadKey={`${kind}-${selectedPreset.id}`}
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

export const AggregateMarkerKindCatalogCmp = () => {
    const [catalogReloadToken, setCatalogReloadToken] = useState(0);

    return (
        <FocusDisabled>
            <div className={styles.k45_outerKindCatalog}>
                <Scrollable>
                    <div className={`${styles.cardGrid} k45_btnHost`}>
                        {KIND_SECTIONS.map((section) => (
                            <KindCatalogSection
                                key={section.kind}
                                kind={section.kind}
                                titleKey={section.titleKey}
                                catalogReloadToken={catalogReloadToken}
                            />
                        ))}
                        <WarningSignCatalogSection catalogReloadToken={catalogReloadToken} />
                    </div>
                </Scrollable>
                <HwPropsPresetsIoFooter onCatalogChanged={() => setCatalogReloadToken((t) => t + 1)} />
            </div>
        </FocusDisabled>
    );
};