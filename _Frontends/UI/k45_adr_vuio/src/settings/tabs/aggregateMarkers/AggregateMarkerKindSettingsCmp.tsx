import { AggregateMarkerKindDefaults, AggregateMarkerKindService } from "adr";
import { LocElementType, VanillaComponentResolver, VanillaWidgets } from "@klyte45/vuio-commons";
import { LocElement } from "cs2/bindings";
import { MetadataMount, MetadataParamBinding, MountMetadataComponentProps } from "components/MetadataMount";
import { ObjectTyped } from "object-typed";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import AdrHighwayRoutesSystem, {
    AdrFields,
    AdrFieldType,
    DisplayInformation,
    LocalizationStrings,
    PylonFormat,
    PylonMaterial,
} from "service/AdrHighwayRoutesSystem";
import { translate } from "utility/translate";
import styles from "./aggregateMarkerKindSettings.module.scss";

const DEFAULTS: AggregateMarkerKindDefaults = {
    displayInformation: DisplayInformation.CUSTOM_1,
    numericCustomParam1: 0,
    numericCustomParam2: 0,
    pylonCount: 1,
    pylonSpacing: 0.25,
    pylonMaterial: PylonMaterial.Metal,
    pylonFormat: PylonFormat.Cylinder,
    pylonHeight: 2,
};

function normalizeDefaults(data: Partial<AggregateMarkerKindDefaults> | null | undefined): AggregateMarkerKindDefaults {
    const display = Math.min(
        DisplayInformation.CUSTOM_7,
        Math.max(DisplayInformation.CUSTOM_1, Math.round(data?.displayInformation ?? DEFAULTS.displayInformation)),
    );
    const pylonCount = Math.min(2, Math.max(1, Math.round(data?.pylonCount || DEFAULTS.pylonCount)));
    const pylonSpacing = Math.min(3, Math.max(0.05, data?.pylonSpacing && data.pylonSpacing > 0 ? data.pylonSpacing : DEFAULTS.pylonSpacing));
    const pylonHeight = Math.min(10, Math.max(0.25, data?.pylonHeight && data.pylonHeight > 0 ? data.pylonHeight : DEFAULTS.pylonHeight));
    const pylonMaterial = typeof data?.pylonMaterial === "number"
        && ObjectTyped.entries(PylonMaterial).some((x) => typeof x[1] === "number" && x[1] === data.pylonMaterial)
        ? data.pylonMaterial
        : DEFAULTS.pylonMaterial;
    const pylonFormat = typeof data?.pylonFormat === "number"
        && ObjectTyped.entries(PylonFormat).some((x) => typeof x[1] === "number" && x[1] === data.pylonFormat)
        ? data.pylonFormat
        : DEFAULTS.pylonFormat;
    return {
        displayInformation: display,
        numericCustomParam1: Math.round(data?.numericCustomParam1 ?? 0),
        numericCustomParam2: Math.round(data?.numericCustomParam2 ?? 0),
        pylonCount,
        pylonSpacing,
        pylonMaterial,
        pylonFormat,
        pylonHeight,
    };
}

export const AggregateMarkerKindSettingsCmp = () => {
    const VR = VanillaComponentResolver.instance;
    const VW = VanillaWidgets.instance;
    const editorModule = VW?.editorItemModule;
    const NumberDD = VW?.DropdownField<number>();

    const [busy, setBusy] = useState(false);
    const [defaults, setDefaults] = useState<AggregateMarkerKindDefaults>(DEFAULTS);
    const [metadata, setMetadata] = useState<AdrFields<string> | null>();
    const [displayNameTypes, setDisplayNameTypes] = useState<string[]>([]);
    const defaultsRef = useRef(defaults);
    defaultsRef.current = defaults;

    const reload = useCallback(async () => {
        const data = await AggregateMarkerKindService.getMileageDefaults();
        setDefaults(normalizeDefaults(data));
    }, []);

    useEffect(() => {
        void reload();
    }, [reload]);

    useEffect(() => {
        void AdrHighwayRoutesSystem.getOptionsNamesFromMetadata().then(setDisplayNameTypes);
    }, []);

    useEffect(() => {
        void AdrHighwayRoutesSystem.getOptionsMetadataFromLayout(defaults.displayInformation).then((x) => {
            const data = x && JSON.parse(x);
            setMetadata(AdrHighwayRoutesSystem.validateMetadata(data));
        });
    }, [defaults.displayInformation]);

    const persist = async (next: AggregateMarkerKindDefaults) => {
        const normalized = normalizeDefaults(next);
        setBusy(true);
        try {
            await AggregateMarkerKindService.setMileageDefaults(normalized);
            setDefaults(normalized);
            defaultsRef.current = normalized;
        } finally {
            setBusy(false);
        }
    };

    const patch = (partial: Partial<AggregateMarkerKindDefaults>) => {
        void persist({ ...defaultsRef.current, ...partial });
    };

    const paramBindings: MetadataParamBinding[] = useMemo(() => [
        {
            get value() {
                return defaultsRef.current.numericCustomParam1;
            },
            set: (v: number) => {
                const next = normalizeDefaults({ ...defaultsRef.current, numericCustomParam1: v });
                defaultsRef.current = next;
                setDefaults(next);
                void AggregateMarkerKindService.setMileageDefaults(next);
            },
        },
        {
            get value() {
                return defaultsRef.current.numericCustomParam2;
            },
            set: (v: number) => {
                const next = normalizeDefaults({ ...defaultsRef.current, numericCustomParam2: v });
                defaultsRef.current = next;
                setDefaults(next);
                void AggregateMarkerKindService.setMileageDefaults(next);
            },
        },
    ], []);

    if (!VR || !VW || !editorModule || !NumberDD) return <></>;

    return (
        <div className={styles.cardGrid}>
            <article className={styles.card}>
                <header className={styles.cardTitle}>
                    {translate("aggregateMarkerSettings.mileageCard")}
                </header>
                <div className={styles.cardBody}>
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
                                onChange={(x) => patch({ pylonHeight: x })}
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
                    {defaults.pylonCount == 2 && (
                        <VR.InfoRow
                            left={<>{translate(LocalizationStrings.poleSpacing)}</>}
                            right={
                                <VW.FloatSlider
                                    disabled={busy}
                                    onChange={(x) => patch({ pylonSpacing: x })}
                                    value={defaults.pylonSpacing}
                                    min={0.05}
                                    max={3}
                                    fractionDigits={2}
                                />
                            }
                        />
                    )}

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
                    {defaults.displayInformation >= DisplayInformation.CUSTOM_1
                        && defaults.displayInformation <= DisplayInformation.CUSTOM_7
                        && (metadata
                            ? (
                                <MetadataMount
                                    metadata={metadata}
                                    parameters={paramBindings}
                                    output={mountMetadataOptionsSettings}
                                />
                            )
                            : (
                                <VR.InfoSection>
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
                            ))}
                </div>
            </article>
        </div>
    );
};

function mountMetadataOptionsSettings({ validOptions, setStoredValues, storedValues }: MountMetadataComponentProps) {
    const VR = VanillaComponentResolver.instance;
    const VW = VanillaWidgets.instance;
    const NumberDD = VW.DropdownField<number>();
    const editorModule = VanillaWidgets.instance.editorItemModule;
    const style = { maxWidth: "200rem" };
    return <VR.InfoSection>
        {validOptions.map(x => x[1].type == AdrFieldType.SELECTION ?
            <VR.InfoRow key={x[0]} left={<div style={style}>{engine.translate(x[1].localization)}</div>} right={<div style={style}><NumberDD
                items={ObjectTyped.entries(x[1].options).map((y: [number, string]) => ({ value: y[0] * 1, displayName: { __Type: LocElementType.String, value: engine.translate(y[1]) } }))}
                onChange={y => setStoredValues(x[0], y * 1)}
                value={storedValues[x[0]]}
            /></div>} />
            :
            <VR.InfoRow key={x[0]} left={<div style={style}>{engine.translate(x[1].localization)}</div>} right={
                typeof x[1].min === "number" && typeof x[1].max === "number"
                    ? <VW.IntSlider
                        value={storedValues[x[0]]}
                        onChange={(y) => setStoredValues(x[0], y)}
                        min={x[1].min}
                        max={x[1].max}
                    />
                    : <VW.IntInputStandalone className={editorModule.input}
                        value={storedValues[x[0]]} onChange={y => setStoredValues(x[0], y * 1)}
                        min={x[1].min} max={x[1].max}
                        style={{ maxWidth: "150rem", textAlign: "right" }}
                    />
            } />
        )}
    </VR.InfoSection>;
}
