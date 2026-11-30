import { AggregateMarkerKindDefaults, AggregateMarkerKindService, PlaceablePrefabHit } from "adr";
import { LocElementType, VanillaComponentResolver, VanillaWidgets } from "@klyte45/vuio-commons";
import { LocElement } from "cs2/bindings";
import { MetadataMount, MetadataParamBinding, MountMetadataComponentProps } from "components/MetadataMount";
import { ObjectTyped } from "object-typed";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import AdrHighwayRoutesSystem, {
    AdrFieldData,
    AdrFields,
    AdrFieldType,
    DisplayInformation,
    LocalizationStrings,
    PylonFormat,
    PylonMaterial,
} from "service/AdrHighwayRoutesSystem";
import { translate } from "utility/translate";
import {
    normalizeDefaults,
    suggestionLabel,
    vecFromApi,
    vecToApi,
} from "./aggregateMarkerKindDefaultsUtil";
import styles from "./aggregateMarkerKindSettings.module.scss";
import { FocusDisabled } from "cs2/input";

export type KindDefaultsSettingsCardProps = {
    cardTitle: string;
    /** Bumps internal reload when identity changes (e.g. preset slot index). */
    reloadKey?: string | number;
    load: () => Promise<AggregateMarkerKindDefaults>;
    save: (data: AggregateMarkerKindDefaults, options?: { silent?: boolean }) => Promise<void>;
    /** When true, render only defaults controls (no outer card / title). */
    embedded?: boolean;
};

export const KindDefaultsSettingsCard = ({ cardTitle, reloadKey, load, save, embedded }: KindDefaultsSettingsCardProps) => {
    const VR = VanillaComponentResolver.instance;
    const VW = VanillaWidgets.instance;
    const editorModule = VW?.editorItemModule;
    const NumberDD = VW?.DropdownField<number>();
    const ToggleField = VW?.ToggleField;
    const PopupSearchField = VW?.PopupSearchField;
    const Float3InputField = VW?.Float3InputField;



    const [busy, setBusy] = useState(false);
    const [defaults, setDefaults] = useState<AggregateMarkerKindDefaults | null>(null);
    const [metadata, setMetadata] = useState<AdrFields<string> | null>();
    const [displayNameTypes, setDisplayNameTypes] = useState<string[]>([]);
    const [assetQuery, setAssetQuery] = useState("");
    const [suggestions, setSuggestions] = useState<{ value: string; favorite: boolean }[]>([]);
    const [hitsByLabel, setHitsByLabel] = useState<Record<string, PlaceablePrefabHit>>({});
    const [assetMissing, setAssetMissing] = useState(false);
    const defaultsRef = useRef<AggregateMarkerKindDefaults | null>(null);
    defaultsRef.current = defaults;
    const searchGen = useRef(0);

    const reload = useCallback(async () => {
        const data = await load();
        const normalized = normalizeDefaults(data);
        setDefaults(normalized);
        defaultsRef.current = normalized;
        if (normalized.useCustomAsset && normalized.customPrefabType && normalized.customPrefabName) {
            const hit = await AggregateMarkerKindService.resolvePlaceablePrefab(
                normalized.customPrefabType,
                normalized.customPrefabName,
            );
            if (hit) {
                setAssetQuery(suggestionLabel(hit));
                setAssetMissing(false);
            } else {
                setAssetQuery(normalized.customPrefabName);
                setAssetMissing(true);
            }
        } else {
            setAssetQuery("");
            setAssetMissing(false);
        }
    }, [load]);

    useEffect(() => {
        void reload();
    }, [reload, reloadKey]);

    useEffect(() => {
        void AdrHighwayRoutesSystem.getOptionsNamesFromMetadata().then(setDisplayNameTypes);
    }, []);

    useEffect(() => {
        if (!defaults?.displayInformation || defaults.useCustomAsset) {
            setMetadata(null);
            return;
        }
        void AdrHighwayRoutesSystem.getOptionsMetadataFromLayout(defaults.displayInformation).then((x) => {
            const data = x && JSON.parse(x);
            setMetadata(AdrHighwayRoutesSystem.validateMetadata(data));
        });
    }, [defaults?.displayInformation, defaults?.useCustomAsset, reloadKey]);

    useEffect(() => {
        if (!defaults?.useCustomAsset) {
            return;
        }

        const gen = ++searchGen.current;
        const handle = window.setTimeout(() => {
            void AggregateMarkerKindService.searchPlaceablePrefabs(assetQuery, 20).then((hits) => {
                if (gen !== searchGen.current) {
                    return;
                }
                const map: Record<string, PlaceablePrefabHit> = {};
                const next = (hits ?? []).map((hit) => {
                    const label = suggestionLabel(hit);
                    map[label] = hit;
                    return { value: label, favorite: false };
                })
                    .sort((a, b) => a.value.localeCompare(b.value, undefined, { sensitivity: "base" }));
                setHitsByLabel(map);
                setSuggestions(next);
            });
        }, 200);
        return () => window.clearTimeout(handle);
    }, [assetQuery, defaults?.useCustomAsset]);

    const persist = async (next: AggregateMarkerKindDefaults, options?: { silent?: boolean }) => {
        const normalized = normalizeDefaults(next);
        // Silent commits (slider release) must not toggle busy — disabling the control
        // blurs the numeric input and re-fires onChangeEnd.
        const blockUi = !options?.silent;
        if (blockUi) {
            setBusy(true);
        }
        try {
            await save(normalized, options);
            setDefaults(normalized);
            defaultsRef.current = normalized;
        } finally {
            if (blockUi) {
                setBusy(false);
            }
        }
    };

    const patchLocal = (partial: Partial<AggregateMarkerKindDefaults>) => {
        if (!defaultsRef.current) {
            return;
        }
        const next = normalizeDefaults({ ...defaultsRef.current, ...partial });
        defaultsRef.current = next;
        setDefaults(next);
    };

    const patch = (partial: Partial<AggregateMarkerKindDefaults>) => {
        if (!defaultsRef.current) {
            return;
        }
        void persist({ ...defaultsRef.current, ...partial });
    };

    const patchSlider = (partial: Partial<AggregateMarkerKindDefaults>) => {
        patchLocal(partial);
    };

    /** FloatSlider onChangeEnd is onDragEnd/onBlur — argument is often a FocusEvent, not the value. */
    const commitSlider = () => {
        if (!defaultsRef.current) {
            return;
        }
        void persist(defaultsRef.current, { silent: true });
    };

    const setCustomMode = (useCustomAsset: boolean) => {
        if (!defaultsRef.current) {
            return;
        }
        void persist({ ...defaultsRef.current, useCustomAsset });
        if (!useCustomAsset) {
            setAssetMissing(false);
        } else if (defaultsRef.current.customPrefabType && defaultsRef.current.customPrefabName) {
            void AggregateMarkerKindService.resolvePlaceablePrefab(
                defaultsRef.current.customPrefabType,
                defaultsRef.current.customPrefabName,
            ).then((hit) => {
                if (hit) {
                    setAssetQuery(suggestionLabel(hit));
                    setAssetMissing(false);
                } else {
                    setAssetMissing(true);
                }
            });
        }
    };

    const selectAsset = (hit: PlaceablePrefabHit) => {
        const label = suggestionLabel(hit);
        setAssetQuery(label);
        setAssetMissing(false);
        if (!defaultsRef.current) {
            return;
        }
        void persist({
            ...defaultsRef.current,
            useCustomAsset: true,
            customPrefabType: hit.type,
            customPrefabName: hit.name,
        });
    };

    const paramBindings: MetadataParamBinding[] = useMemo(() => [
        {
            get value() {
                return defaultsRef.current?.numericCustomParam1 ?? 0;
            },
            set: (v: number) => {
                if (!defaultsRef.current) {
                    return;
                }
                const next = normalizeDefaults({ ...defaultsRef.current, numericCustomParam1: v });
                defaultsRef.current = next;
                setDefaults(next);
                void save(next, { silent: true });
            },
        },
        {
            get value() {
                return defaultsRef.current?.numericCustomParam2 ?? 0;
            },
            set: (v: number) => {
                if (!defaultsRef.current) {
                    return;
                }
                const next = normalizeDefaults({ ...defaultsRef.current, numericCustomParam2: v });
                defaultsRef.current = next;
                setDefaults(next);
                void save(next, { silent: true });
            },
        },
    ], [save]);

    if (!VR || !VW || !editorModule || !NumberDD || !ToggleField || !PopupSearchField || !Float3InputField || !defaults) {
        return null;
    }

    const positionOffsetVec = vecFromApi(defaults.positionOffset);
    const rotationOffsetVec = vecFromApi(defaults.rotationOffset);

    const renderAssetMissingHint = () => {
        if (!assetMissing) {
            return null;
        }
        return (
            <div className={styles.assetHint}>
                {translate("aggregateMarkerSettings.customAssetMissing")}
            </div>
        );
    };

    const renderCustomAssetSection = () => (
        <>
            <VR.InfoRow

                left={<>{translate("aggregateMarkerSettings.customAsset")}</>}
                right={
                    <div className={styles.assetPicker}>

                        <PopupSearchField
                            value={assetQuery}
                            suggestions={suggestions}
                            onChange={(v) => {
                                const hit = hitsByLabel[v];
                                if (hit) {
                                    selectAsset(hit);
                                    return;
                                }
                                setAssetQuery(v);
                            }}
                        />

                        {renderAssetMissingHint()}
                    </div>
                }
            />
            <h4>{translate("aggregateMarkerSettings.spawnOffsets")}</h4>
            <VR.InfoRow

                left={<>{translate("aggregateMarkerSettings.positionOffset")}</>}
                right={
                    <Float3InputField
                        label=""
                        disabled={busy}
                        value={positionOffsetVec}
                        onChange={(v) => patch({ positionOffset: vecToApi(v) })}
                    />
                }
            />
            <VR.InfoRow

                left={<>{translate("aggregateMarkerSettings.rotationOffset")}</>}
                right={
                    <Float3InputField
                        label=""
                        disabled={busy}
                        value={rotationOffsetVec}
                        onChange={(v) => patch({ rotationOffset: vecToApi(v) })}
                    />
                }
            />
        </>
    );

    const renderFallbackCustomParamsSection = () => (
        <VR.InfoSection key={`fallback-params-${reloadKey ?? ""}`}>
            <></>
            <VR.InfoRow

                left={<>{translate(LocalizationStrings.customParam1)}</>}
                right={

                    <VW.IntInputStandalone
                        className={editorModule.input}
                        value={defaults.numericCustomParam1}
                        disabled={busy}
                        onChange={(v) => patch({ numericCustomParam1: Math.round(v) })}
                        style={{ maxWidth: "150rem", textAlign: "right" }}
                    />

                }
            />
            <VR.InfoRow

                left={<>{translate(LocalizationStrings.customParam2)}</>}
                right={

                    <VW.IntInputStandalone
                        className={editorModule.input}
                        value={defaults.numericCustomParam2}
                        disabled={busy}
                        onChange={(v) => patch({ numericCustomParam2: Math.round(v) })}
                        style={{ maxWidth: "150rem", textAlign: "right" }}
                    />

                }
            />
        </VR.InfoSection>
    );

    const renderCustomDisplayParamsSection = () => {
        const inCustomRange = defaults.displayInformation >= DisplayInformation.CUSTOM_1
            && defaults.displayInformation <= DisplayInformation.CUSTOM_7;
        if (!inCustomRange) {
            return null;
        }
        if (metadata) {
            return (
                <MetadataMount
                    key={`${reloadKey ?? ""}-${defaults.displayInformation}`}
                    metadata={metadata}
                    parameters={paramBindings}
                    syncRevision={`${reloadKey ?? ""}-${defaults.displayInformation}`}
                    output={mountMetadataOptionsSettings}
                />
            );
        }
        return renderFallbackCustomParamsSection();
    };

    const renderPoleSpacingRow = () => {
        if (defaults.pylonCount != 2) {
            return null;
        }
        return (
            <VR.InfoRow

                left={<>{translate(LocalizationStrings.poleSpacing)}</>}
                right={
                    <VW.FloatSlider
                        disabled={busy}
                        onChange={(x) => patchSlider({ pylonSpacing: x })}
                        onChangeEnd={() => commitSlider()}
                        value={defaults.pylonSpacing}
                        min={0.05}
                        max={3}
                        fractionDigits={2}
                    />
                }
            />
        );
    };

    // Exclude continuous slider fields — including them remounts mid-drag and cuts the gesture.
    const weEditorKey = `${reloadKey ?? ""}|${defaults.displayInformation}|${defaults.pylonCount}|${defaults.pylonFormat}|${defaults.pylonMaterial}`;

    const renderPoleDefaultsSection = () => (
        <div key={weEditorKey}>
            <h4>{translate(LocalizationStrings.poleSettings)}</h4>
            <VR.InfoRow

                left={<>{translate(LocalizationStrings.poleFormat)}</>}
                right={
                    <div>
                        <NumberDD
                            disabled={busy}
                            items={ObjectTyped.entries(PylonFormat)
                                .filter((x) => typeof x[1] == "number")
                                .map((x: [string, number]) => ({
                                    value: x[1],
                                    displayName: { __Type: LocElementType.String, value: translate("PylonFormat." + x[0]) } as LocElement,
                                }))}
                            onChange={(x) => patch({ pylonFormat: x })}
                            value={defaults.pylonFormat}
                        />
                    </div>
                }
            />
            <VR.InfoRow

                left={<>{translate(LocalizationStrings.poleMaterial)}</>}
                right={
                    <div>
                        <NumberDD
                            disabled={busy}
                            items={ObjectTyped.entries(PylonMaterial)
                                .filter((x) => typeof x[1] == "number")
                                .map((x: [string, number]) => ({
                                    value: x[1],
                                    displayName: { __Type: LocElementType.String, value: translate("PylonMaterial." + x[0]) } as LocElement,
                                }))}
                            onChange={(x) => patch({ pylonMaterial: x })}
                            value={defaults.pylonMaterial}
                        />
                    </div>
                }
            />
            <VR.InfoRow

                left={<>{translate(LocalizationStrings.poleHeight)}</>}
                right={
                    <VW.FloatSlider
                        disabled={busy}
                        onChange={(x) => patchSlider({ pylonHeight: x })}
                        onChangeEnd={() => commitSlider()}
                        value={defaults.pylonHeight}
                        min={0.25}
                        max={10}
                        fractionDigits={2}
                    />
                }
            />
            <VR.InfoRow

                left={<>{translate(LocalizationStrings.useDoublePole)}</>}
                right={
                    <VW.Checkbox
                        disabled={busy}
                        onChange={(x) => patch({ pylonCount: x ? 2 : 1 })}
                        checked={defaults.pylonCount == 2}
                    />
                }
            />
            {renderPoleSpacingRow()}

            <div style={{ height: "12rem" }} />

            <VR.InfoRow

                left={<>{translate(LocalizationStrings.displayInformation)}</>}
                right={
                    <div>
                        <NumberDD
                            disabled={busy}
                            items={displayNameTypes.map((x, i) => ({
                                value: i + 1,
                                displayName: { __Type: LocElementType.String, value: x } as LocElement,
                            }))}
                            onChange={(x) => patch({ displayInformation: x })}
                            value={defaults.displayInformation}
                        />
                    </div>
                }
            />
            {renderCustomDisplayParamsSection()}
        </div>
    );

    const renderDefaultsBody = () => {
        if (defaults.useCustomAsset) {
            return renderCustomAssetSection();
        }
        return renderPoleDefaultsSection();
    };

    const defaultsEditor = (
        <FocusDisabled>
            <ToggleField
                label={translate("aggregateMarkerSettings.useCustomAsset")}
                value={defaults.useCustomAsset}
                disabled={busy}
                onChange={setCustomMode}
            />
            {renderDefaultsBody()}
        </FocusDisabled>
    );

    if (embedded) {
        return defaultsEditor;
    }

    return (
        <div className={styles.card}>
            <header className={styles.cardTitle}>{cardTitle}</header>
            <div className={styles.cardBody}>{defaultsEditor}</div>
        </div>
    );
};

function mountMetadataOptionsSettings({
    validOptions,
    setStoredValues,
    previewStoredValues,
    storedValues,
}: MountMetadataComponentProps) {
    const VR = VanillaComponentResolver.instance;
    const VW = VanillaWidgets.instance;
    const NumberDD = VW.DropdownField<number>();
    const editorModule = VanillaWidgets.instance.editorItemModule;
    const style = { maxWidth: "200rem" };

    type AdrNumberFieldData = Extract<AdrFieldData<string>, { type: AdrFieldType.NUMBER }>;

    const renderNumericFieldControl = (
        fieldKey: string,
        fieldData: AdrNumberFieldData,
    ) => {
        const { min, max } = fieldData;
        if (typeof min === "number" && typeof max === "number") {
            return (
                <VW.IntSlider
                    value={storedValues[fieldKey]}
                    onChange={(y) => (previewStoredValues ?? setStoredValues)(fieldKey, y)}
                    onChangeEnd={() => setStoredValues(fieldKey, storedValues[fieldKey])}
                    min={min}
                    max={max}
                />
            );
        }
        return (
            <VW.IntInputStandalone
                className={editorModule.input}
                value={storedValues[fieldKey]}
                onChange={(y) => setStoredValues(fieldKey, y * 1)}
                min={fieldData.min}
                max={fieldData.max}
                style={{ maxWidth: "150rem", textAlign: "right" }}
            />
        );
    };

    const renderMetadataFieldRow = (fieldKey: string, fieldData: AdrFieldData<string>) => {
        if (fieldData.type == AdrFieldType.SELECTION) {
            return (
                <VR.InfoRow

                    key={fieldKey}
                    left={<div style={style}>{engine.translate(fieldData.localization)}</div>}
                    right={
                        <div style={style}>

                            <NumberDD
                                items={ObjectTyped.entries(fieldData.options).map((y: [number, string]) => ({
                                    value: y[0] * 1,
                                    displayName: { __Type: LocElementType.String, value: engine.translate(y[1]) },
                                }))}
                                onChange={(y) => setStoredValues(fieldKey, y * 1)}
                                value={storedValues[fieldKey]}
                            />

                        </div>
                    }
                />
            );
        }
        if (fieldData.type !== AdrFieldType.NUMBER) {
            return null;
        }
        return (
            <VR.InfoRow

                key={fieldKey}
                left={<div style={style}>{engine.translate(fieldData.localization)}</div>}
                right={renderNumericFieldControl(fieldKey, fieldData)}
            />
        );
    };

    return (
        <VR.InfoSection >
            {validOptions.map(([fieldKey, fieldData]) => renderMetadataFieldRow(fieldKey, fieldData))}
        </VR.InfoSection>
    );
}