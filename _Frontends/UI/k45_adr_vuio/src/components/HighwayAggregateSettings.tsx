import {
    AggregateMarkerModelPresetSummary,
    Entity,
    HighwayData,
    HighwayRoutesService,
    SelectInfoPanelService,
    SelectedInfoOptions,
} from "adr";
import { LocElementType, VanillaComponentResolver, VanillaFnResolver, VanillaWidgets, VectorSectionEditable } from "@klyte45/vuio-commons";
import { DropdownItem, LocElement } from "cs2/bindings";
import type { Localization } from "cs2/l10n";
import { FocusDisabled } from "cs2/input";
import { ObjectTyped } from "object-typed";
import { CSSProperties, useEffect, useState } from "react";
import { translate } from "utility/translate";
import { WarningSignAdvancedModal } from "settings/tabs/aggregateMarkers/WarningSignAdvancedModal";
import { JunctionPanel } from "./Junctions";

/** Matches ADRNameAggregateHighwayData.RouteDirection ordinals. */
export enum AdrHighwayRouteDirection {
    NONE = 0,
    NORTH = 1,
    NORTHEAST = 2,
    EAST = 3,
    SOUTHEAST = 4,
    SOUTH = 5,
    SOUTHWEST = 6,
    WEST = 7,
    NORTHWEST = 8,
    INTERNAL = 9,
    EXTERNAL = 10,
}

/** Same boolean affordance as AddressesToolOptions road-marker double-pole toggle. */
const i_ToggleOn = "coui://uil/Standard/Checkmark.svg";
const i_ToggleOff = "coui://uil/Standard/XClose.svg";

const i_WarningSignSetupFirst = "coui://uil/Standard/AutomaticFill.svg";
const i_WarningSignRemoveAll = "coui://uil/Standard/Trash.svg";
const i_WarningSignAdvanced = "coui://uil/Standard/ListView.svg";

/** Matches cs2/l10n UnitSystem.Freedom (Metric = 0). */
const UNIT_SYSTEM_FREEDOM = 1;

/** Component stores meters; Metric UI uses km, Freedom UI uses mi. */
const METERS_PER_KM = 1000;
const METERS_PER_MILE = 1609.344;

/** Hash128.ToString() is 32 hex chars with no dashes (not Guid format). */
const DEFAULT_HIGHWAY_ID = "00000000000000000000000000000000";

/** Mileage interval dropdown (not stored meters). */
const MILEAGE_INTERVAL_NONE = -1;
const MILEAGE_INTERVAL_ONE_UNIT = 0;
const MILEAGE_INTERVAL_HALF_UNIT = 1;
/** Fixed km / mi intervals (mi rows always last in the dropdown). */
const MILEAGE_INTERVAL_FIXED_HALF_MILE = 2;
const MILEAGE_INTERVAL_FIXED_ONE_MILE = 3;
const MILEAGE_INTERVAL_METERS_ONE_KM = 1000;
const MILEAGE_INTERVAL_METERS_HALF_KM = 500;
const MILEAGE_INTERVAL_METERS_HALF_MILE = 805;
const MILEAGE_INTERVAL_METERS_ONE_MILE = 1609;

/** Dropdown values must be non-empty — empty string does not select in vanilla DropdownField. */
function highwayDropdownValue(id?: string): string {
    if (!id || id === DEFAULT_HIGHWAY_ID || id === "00000000-0000-0000-0000-000000000000") {
        return DEFAULT_HIGHWAY_ID;
    }
    return id;
}

function metersToDisplay(meters: number, useMiles: boolean): number {
    return useMiles ? meters / METERS_PER_MILE : meters / METERS_PER_KM;
}

function displayToMeters(display: number, useMiles: boolean): number {
    const meters = useMiles ? display * METERS_PER_MILE : display * METERS_PER_KM;
    return Math.round(meters);
}

/** mileageDraft is already km or mi — do not pass through game Length (mi×1000 was shown as ~9.7 for 25 km). */
function formatMileageOverrideDisplay(displayKmOrMi: number, loc: Localization): string {
    return VanillaFnResolver.instance.localizedNumber.formatFloat(
        loc,
        displayKmOrMi,
        false,
        undefined,
        true,
        undefined,
        3,
    );
}

const MILEAGE_INTERVAL_CHOICE_METERS: ReadonlyArray<readonly [number, number]> = [
    [MILEAGE_INTERVAL_ONE_UNIT, MILEAGE_INTERVAL_METERS_ONE_KM],
    [MILEAGE_INTERVAL_HALF_UNIT, MILEAGE_INTERVAL_METERS_HALF_KM],
    [MILEAGE_INTERVAL_FIXED_HALF_MILE, MILEAGE_INTERVAL_METERS_HALF_MILE],
    [MILEAGE_INTERVAL_FIXED_ONE_MILE, MILEAGE_INTERVAL_METERS_ONE_MILE],
];

function mileageIntervalMetersForChoice(choice: number): number {
    for (const [value, meters] of MILEAGE_INTERVAL_CHOICE_METERS) {
        if (choice === value) {
            return meters;
        }
    }
    return MILEAGE_INTERVAL_METERS_ONE_KM;
}

function presetDropdownItems(presets: AggregateMarkerModelPresetSummary[] | undefined): DropdownItem<string>[] {
    return (presets ?? []).map((preset) => ({
        value: preset.id,
        displayName: { __Type: LocElementType.String, value: preset.displayName } as LocElement,
    }));
}

function reassuranceSignDropdownItems(presets: AggregateMarkerModelPresetSummary[] | undefined): DropdownItem<string>[] {
    return [
        {
            value: DEFAULT_HIGHWAY_ID,
            displayName: {
                __Type: LocElementType.String,
                value: translate("HighwayAggregateSettings.RoadEntranceModelNone"),
            } as LocElement,
        },
        ...presetDropdownItems(presets),
    ];
}

function reassuranceSignDropdownValue(markersEnabled: boolean, modelId: string | undefined): string {
    if (!markersEnabled) {
        return DEFAULT_HIGHWAY_ID;
    }
    return highwayDropdownValue(modelId);
}

function resolveMileageIntervalDropdownValue(enabled: boolean, intervalMeters: number): number {
    if (!enabled) {
        return MILEAGE_INTERVAL_NONE;
    }
    let best = MILEAGE_INTERVAL_ONE_UNIT;
    let bestDist = Number.POSITIVE_INFINITY;
    for (const [choice, meters] of MILEAGE_INTERVAL_CHOICE_METERS) {
        const dist = Math.abs(intervalMeters - meters);
        if (dist < bestDist) {
            bestDist = dist;
            best = choice;
        }
    }
    return best;
}

type Surface = "sip" | "tool";

type Props = {
    response: SelectedInfoOptions;
    onChanged: () => Promise<any>;
    /** Override host entity (defaults to response.entityValue). */
    hostEntity?: Entity;
    /**
     * `sip` — InfoRow + Checkbox (RoadMarkSettings).
     * `tool` — Section + ToolButton (AddressesToolOptions road-marker tool).
     */
    surface?: Surface;
};

type HighwayUiState = {
    host: Entity;
    busy: boolean;
    currentHighwayId: string;
    hasHighwayRoute: boolean;
    routeDirection: number;
    mileageOverrideActive: boolean;
    mileageOverrideMeters: number;
    mileageDraft: number;
    setMileageDraft: (v: number) => void;
    reverseCounting: boolean;
    mileageOverrideLabel: string;
    mileageIntervalDropdownValue: number;
    mileageIntervalItems: DropdownItem<number>[];
    setMileageIntervalChoice: (choice: number) => Promise<void>;
    mileageMarkersEnabled: boolean;
    mileageModelId: string;
    mileageModelItems: DropdownItem<string>[];
    setMileageModelId: (id: string) => Promise<void>;
    roadEntranceMarkersEnabled: boolean;
    roadEntranceModelDropdownValue: string;
    roadEntranceModelItems: DropdownItem<string>[];
    showReassuranceSignModel: boolean;
    setRoadEntranceModelId: (id: string) => Promise<void>;
    highwayItems: DropdownItem<string>[];
    directionItems: DropdownItem<number>[];
    run: (action: () => Promise<boolean>) => Promise<void>;
    commitMileageDraft: (v?: number) => Promise<void>;
};

function useHighwayAggregateUi(
    response: SelectedInfoOptions,
    onChanged: () => Promise<any>,
    hostEntity?: Entity,
): HighwayUiState | null {
    const loc = VanillaFnResolver.instance.localization.useCachedLocalization();
    const useMiles = loc.unitSettings.unitSystem === UNIT_SYSTEM_FREEDOM;

    const [busy, setBusy] = useState(false);
    const [highways, setHighways] = useState<HighwayData[]>([]);

    const host = hostEntity ?? response.entityValue;
    const currentHighwayId = highwayDropdownValue(response.highwayDataId);
    const hasHighwayRoute = currentHighwayId !== DEFAULT_HIGHWAY_ID;
    const routeDirection = response.routeDirection ?? AdrHighwayRouteDirection.NONE;
    const mileageOverrideActive = !!response.mileageOverrideActive;
    const mileageOverrideMeters = response.mileageOverrideMeters ?? 0;
    const mileageOverrideDisplay = metersToDisplay(mileageOverrideMeters, useMiles);
    const reverseCounting = !!response.reverseCounting;
    const mileageOverrideLabel = useMiles
        ? translate("HighwayAggregateSettings.MileageOverrideMi")
        : translate("HighwayAggregateSettings.MileageOverrideKm");
    const mileageMarkersEnabled = !!response.mileageMarkersEnabled;
    const mileageIntervalMeters = response.mileageIntervalMeters ?? displayToMeters(1, useMiles);
    const mileageIntervalDropdownValue = resolveMileageIntervalDropdownValue(mileageMarkersEnabled, mileageIntervalMeters);
    const mileageIntervalItems: DropdownItem<number>[] = [
        {
            value: MILEAGE_INTERVAL_NONE,
            displayName: { __Type: LocElementType.String, value: translate("HighwayAggregateSettings.RoadEntranceModelNone") } as LocElement,
        },
        {
            value: MILEAGE_INTERVAL_ONE_UNIT,
            displayName: {
                __Type: LocElementType.String,
                value: translate("HighwayAggregateSettings.MileageIntervalEachOneKm"),
            } as LocElement,
        },
        {
            value: MILEAGE_INTERVAL_HALF_UNIT,
            displayName: {
                __Type: LocElementType.String,
                value: translate("HighwayAggregateSettings.MileageIntervalEachHalfKm"),
            } as LocElement,
        },
        {
            value: MILEAGE_INTERVAL_FIXED_HALF_MILE,
            displayName: {
                __Type: LocElementType.String,
                value: translate("HighwayAggregateSettings.MileageIntervalEachHalfMi"),
            } as LocElement,
        },
        {
            value: MILEAGE_INTERVAL_FIXED_ONE_MILE,
            displayName: {
                __Type: LocElementType.String,
                value: translate("HighwayAggregateSettings.MileageIntervalEachOneMi"),
            } as LocElement,
        },
    ];
    const mileageModelId = response.mileageModelId ?? DEFAULT_HIGHWAY_ID;
    const mileageModelItems = presetDropdownItems(response.mileagePresets);
    const roadEntranceMarkersEnabled = !!response.roadEntranceMarkersEnabled;
    const roadEntranceModelDropdownValue = reassuranceSignDropdownValue(
        roadEntranceMarkersEnabled,
        response.roadEntranceModelId,
    );
    const roadEntrancePresets = response.roadEntrancePresets ?? [];
    const roadEntranceModelItems = reassuranceSignDropdownItems(roadEntrancePresets);
    const showReassuranceSignModel = roadEntrancePresets.length > 0;

    const [mileageDraft, setMileageDraft] = useState(mileageOverrideDisplay);
    useEffect(() => {
        setMileageDraft(mileageOverrideDisplay);
    }, [mileageOverrideMeters, useMiles, host?.Index, host?.Version]);

    useEffect(() => {
        HighwayRoutesService.listHighwaysRegistered().then((items) =>
            setHighways(
                [...items].sort(
                    (a, b) =>
                        `${a.prefix} ${a.suffix}`.localeCompare(`${b.prefix} ${b.suffix}`) ||
                        a.name.localeCompare(b.name),
                ),
            ),
        );
    }, []);

    const afterCohtmlFocusFrame = () =>
        new Promise<void>((resolve) => {
            requestAnimationFrame(() => requestAnimationFrame(() => resolve()));
        });

    const run = async (action: () => Promise<boolean>) => {
        setBusy(true);
        try {
            await action();
            // Defer SIP reload past the cohtml mouse/focus frame — sync remount during
            // ActiveFocusDiv registration hard-crashes the UI view.
            await afterCohtmlFocusFrame();
            await onChanged();
        } finally {
            setBusy(false);
        }
    };

    const setMileageIntervalChoice = async (choice: number) => {
        if (choice === MILEAGE_INTERVAL_NONE) {
            if (!mileageMarkersEnabled) {
                return;
            }
            await run(() => SelectInfoPanelService.setMileageMarkersEnabled(host, false));
            return;
        }
        const meters = mileageIntervalMetersForChoice(choice);
        await run(async () => {
            if (!mileageMarkersEnabled) {
                const enabled = await SelectInfoPanelService.setMileageMarkersEnabled(host, true);
                if (!enabled) {
                    return false;
                }
            }
            if (meters === mileageIntervalMeters && mileageMarkersEnabled) {
                return true;
            }
            return SelectInfoPanelService.setMileageIntervalMeters(host, meters);
        });
    };

    const setMileageModelId = async (id: string) => {
        if (!mileageMarkersEnabled || id === mileageModelId) {
            return;
        }
        await run(() => SelectInfoPanelService.setMileageModelId(host, id));
    };

    const setRoadEntranceModelId = async (id: string) => {
        const next = highwayDropdownValue(id);
        if (next === roadEntranceModelDropdownValue) {
            return;
        }
        await run(() => SelectInfoPanelService.setRoadEntranceModelId(host, next));
    };

    const commitMileageDraft = async (newVal?: number) => {
        const effectiveValue = newVal ?? mileageDraft;
        if (newVal !== undefined) setMileageDraft(newVal);
        const meters = displayToMeters(effectiveValue, useMiles);
        if (meters === mileageOverrideMeters) return;
        await SelectInfoPanelService.setMileageOverrideMeters(host, meters);
        await onChanged();
    };

    if (!response) return null;

    const highwayItems: DropdownItem<string>[] = [
        {
            value: DEFAULT_HIGHWAY_ID,
            displayName: { __Type: LocElementType.String, value: translate("HighwayAggregateSettings.NotAHighway") } as LocElement,
        },
        ...highways.map((hw) => ({
            value: hw.Id,
            displayName: {
                __Type: LocElementType.String,
                value: `${hw.prefix}-${hw.suffix} | ${hw.name}`,
            } as LocElement,
        })),
    ];

    const directionItems: DropdownItem<number>[] = ObjectTyped.entries(AdrHighwayRouteDirection)
        .filter((x) => typeof x[1] === "number")
        .map((x: [string, number]) => ({
            value: x[1],
            displayName: { __Type: LocElementType.String, value: translate("RouteDirection." + x[0]) } as LocElement,
        }));

    return {
        host,
        busy,
        currentHighwayId,
        hasHighwayRoute,
        routeDirection,
        mileageOverrideActive,
        mileageOverrideMeters,
        mileageDraft,
        setMileageDraft,
        reverseCounting,
        mileageOverrideLabel,
        mileageIntervalDropdownValue,
        mileageIntervalItems,
        setMileageIntervalChoice,
        mileageMarkersEnabled,
        mileageModelId,
        mileageModelItems,
        setMileageModelId,
        roadEntranceMarkersEnabled,
        roadEntranceModelDropdownValue,
        roadEntranceModelItems,
        showReassuranceSignModel,
        setRoadEntranceModelId,
        highwayItems,
        directionItems,
        run,
        commitMileageDraft,
    };
}

const WarningSignBindingToolButtons = ({
    host,
    busy,
    onChanged,
    onAdvanced,
}: {
    host: Entity;
    busy: boolean;
    onChanged: () => Promise<any>;
    onAdvanced: () => void;
}) => {
    const VR = VanillaComponentResolver.instance;
    if (!VR) {
        return <></>;
    }
    const run = async (action: () => Promise<unknown>) => {
        if (busy) {
            return;
        }
        await action();
        await onChanged();
    };
    const tSetup = translate("warningSign.setupWithFirst");
    const tRemove = translate("warningSign.removeAll");
    const tAdvanced = translate("warningSign.advanced");
    return (
        <FocusDisabled>
            <VR.ToolButton
                disabled={busy}
                onSelect={() => {
                    void run(() => SelectInfoPanelService.setupWarningSignsWithFirst(host));
                }}
                src={i_WarningSignSetupFirst}
                focusKey={VR.FOCUS_DISABLED}
                className={VR.toolButtonTheme.button}
                tooltip={tSetup}
            />
            <VR.ToolButton
                disabled={busy}
                onSelect={() => {
                    void run(() => SelectInfoPanelService.removeAllWarningSignBindings(host));
                }}
                src={i_WarningSignRemoveAll}
                focusKey={VR.FOCUS_DISABLED}
                className={VR.toolButtonTheme.button}
                tooltip={tRemove}
            />
            <VR.ToolButton
                disabled={busy}
                onSelect={onAdvanced}
                src={i_WarningSignAdvanced}
                focusKey={VR.FOCUS_DISABLED}
                className={VR.toolButtonTheme.button}
                tooltip={tAdvanced}
            />
        </FocusDisabled>
    );
};

/** Warning-sign bindings — ToolButton + tooltip (SIP InfoRow or tool Section). */
const HighwayWarningSignSection = ({
    host,
    busy,
    onChanged,
    layout,
}: {
    host: Entity;
    busy: boolean;
    onChanged: () => Promise<any>;
    layout: Surface;
}) => {
    const VR = VanillaComponentResolver.instance;
    const [advancedOpen, setAdvancedOpen] = useState(false);
    if (!VR) {
        return <></>;
    }
    const buttons = (
        <WarningSignBindingToolButtons
            host={host}
            busy={busy}
            onChanged={onChanged}
            onAdvanced={() => setAdvancedOpen(true)}
        />
    );
    return (
        <>
            {layout === "sip" ? (
                <VR.InfoRow
                    disableFocus={true}
                    left={<>{translate("HighwayAggregateSettings.WarningSignBindings")}</>}
                    right={buttons}
                />
            ) : (
                buttons
            )}
            <WarningSignAdvancedModal
                host={host}
                open={advancedOpen}
                onClose={() => setAdvancedOpen(false)}
                onChanged={onChanged}
            />
        </>
    );
};

const HighwayAggregateSettingsSip = ({ ui, onChanged }: { ui: HighwayUiState; onChanged: () => Promise<any> }) => {
    const VR = VanillaComponentResolver.instance;
    const VW = VanillaWidgets.instance;
    const StringDD = VW.DropdownField<string>();
    const NumberDD = VW.DropdownField<number>();
    const editorModule = VW.editorItemModule;

    return (
        <>
            <VR.InfoRow
                left={<>{translate("HighwayAggregateSettings.HighwayRoute")}</>}
                right={
                    <div>
                        <FocusDisabled>
                            <StringDD
                                items={ui.highwayItems}
                                value={ui.currentHighwayId}
                                disabled={ui.busy}
                                onChange={(id) =>
                                    ui.run(() => SelectInfoPanelService.setHighwayDataId(ui.host, highwayDropdownValue(id)))
                                }
                            />
                        </FocusDisabled>
                    </div>
                }
            />
            {ui.hasHighwayRoute && (
                <FocusDisabled>
                    <VR.InfoRow
                        left={<>{translate("HighwayAggregateSettings.RouteDirection")}</>}
                        right={
                            <div>
                                <NumberDD
                                    items={ui.directionItems}
                                    value={ui.routeDirection}
                                    disabled={ui.busy}
                                    onChange={(dir) => ui.run(() => SelectInfoPanelService.setRouteDirection(ui.host, dir))}
                                />
                            </div>
                        }
                    />
                    <VR.InfoRow disableFocus={true} left={<>{translate("HighwayAggregateSettings.MileageOverride")}</>} right={<VW.Checkbox
                        onChange={(active) =>
                            ui.run(() => SelectInfoPanelService.setMileageOverrideActive(ui.host, active))
                        }
                        checked={ui.mileageOverrideActive}
                    />} />
                    {/* Keep mounted — remounting SIP inputs on toggle crashes cohtml focus (ActiveFocusDiv). */}
                    {
                        ui.mileageOverrideActive && <VR.InfoRow
                            subRow={true}
                            disableFocus={true}

                            left={<>{ui.mileageOverrideLabel}</>}
                            right={
                                <VW.FloatInputStandalone
                                    className={editorModule.input}
                                    value={ui.mileageDraft}
                                    fractionDigits={3}
                                    disabled={ui.busy}
                                    onChange={ui.setMileageDraft}
                                    onBlur={() => { void ui.commitMileageDraft(); }}
                                    style={{ maxWidth: "150rem", textAlign: "right" }}
                                />
                            }
                        />
                    }
                    <VR.InfoRow disableFocus={true} left={<>{translate("HighwayAggregateSettings.ReverseCounting")}</>} right={<VW.Checkbox
                        onChange={(reverse) =>
                            ui.run(() => SelectInfoPanelService.setReverseCounting(ui.host, reverse))
                        }
                        checked={ui.reverseCounting}
                    />} />
                    <VR.InfoRow
                        disableFocus={true}
                        left={<>{translate("HighwayAggregateSettings.MileageMarkers")}</>}
                        right={
                            <NumberDD
                                disabled={ui.busy}
                                items={ui.mileageIntervalItems}
                                value={ui.mileageIntervalDropdownValue}
                                onChange={(choice) => {
                                    void ui.setMileageIntervalChoice(choice);
                                }}
                            />
                        }
                    />
                    {ui.mileageMarkersEnabled &&  (
                        <VR.InfoRow
                            disableFocus={true}
                            left={<>{translate("HighwayAggregateSettings.MileageModel")}</>}
                            right={
                                <StringDD
                                    disabled={ui.busy || ui.mileageModelItems.length <= 0}
                                    items={ui.mileageModelItems}
                                    value={ui.mileageModelId}
                                    onChange={(id) => {
                                        void ui.setMileageModelId(id);
                                    }}
                                />
                            }
                        />
                    )}
                    {ui.showReassuranceSignModel && (
                        <VR.InfoRow
                            disableFocus={true}
                            left={<>{translate("HighwayAggregateSettings.ReassuranceSignModel")}</>}
                            right={
                                <StringDD
                                    disabled={ui.busy}
                                    items={ui.roadEntranceModelItems}
                                    value={ui.roadEntranceModelDropdownValue}
                                    onChange={(id) => {
                                        void ui.setRoadEntranceModelId(id);
                                    }}
                                />
                            }
                        /> 
                    )}
                    <HighwayWarningSignSection host={ui.host} busy={ui.busy} onChanged={onChanged} layout="sip" />
                </FocusDisabled>
            )}
        </>
    );
};

/** Tool: Section + ToolButton / FloatInputField — matches AddressesToolOptions road-marker tool. */
const HighwayAggregateSettingsTool = ({ ui, onChanged }: { ui: HighwayUiState; onChanged: () => Promise<any> }) => {
    const VR = VanillaComponentResolver.instance;
    const VW = VanillaWidgets.instance;
    const loc = VanillaFnResolver.instance.localization.useCachedLocalization();
    const StringDD = VW.DropdownField<string>();
    const NumberDD = VW.DropdownField<number>();

    return (
        <>
            <VR.Section title={translate("HighwayAggregateSettings.HighwayRoute")}>
                <FocusDisabled>
                    <StringDD
                        items={ui.highwayItems}
                        value={ui.currentHighwayId}
                        disabled={ui.busy}
                        onChange={(id) =>
                            ui.run(() => SelectInfoPanelService.setHighwayDataId(ui.host, highwayDropdownValue(id)))
                        }
                    />
                </FocusDisabled>
            </VR.Section>
            {ui.hasHighwayRoute && (
                <>
                    <VR.Section title={translate("HighwayAggregateSettings.RouteDirection")}>
                        <FocusDisabled>
                            <NumberDD
                                items={ui.directionItems}
                                value={ui.routeDirection}
                                disabled={ui.busy}
                                onChange={(dir) => ui.run(() => SelectInfoPanelService.setRouteDirection(ui.host, dir))}
                            />
                        </FocusDisabled>
                    </VR.Section>
                    <VR.Section title={translate("HighwayAggregateSettings.MileageOverride")}>
                        <FocusDisabled>
                            <VR.ToolButton
                                selected={ui.mileageOverrideActive}
                                multiSelect
                                disabled={ui.busy}
                                onSelect={() =>
                                    ui.run(() =>
                                        SelectInfoPanelService.setMileageOverrideActive(ui.host, !ui.mileageOverrideActive),
                                    )
                                }
                                src={ui.mileageOverrideActive ? i_ToggleOn : i_ToggleOff}
                                focusKey={VR.FOCUS_DISABLED}
                                className={VR.toolButtonTheme.button}
                            />
                        </FocusDisabled>
                    </VR.Section>
                    {/* Keep mounted — remounting tool sections on toggle can corrupt cohtml focus. */}
                    <div style={ui.mileageOverrideActive ? undefined : { display: "none" }}>
                        <VectorSectionEditable
                            onValueChanged={async (_, numberStr) => {
                                await ui.commitMileageDraft(parseFloat(numberStr));
                            }}
                            title={ui.mileageOverrideLabel}
                            valueGetter={() => [ui.mileageDraft.toFixed(3)]}
                            valueGetterFormatted={() => [formatMileageOverrideDisplay(ui.mileageDraft, loc)]}
                        />
                    </div>
                    <VR.Section title={translate("HighwayAggregateSettings.ReverseCounting")}>
                        <FocusDisabled>
                            <VR.ToolButton
                                selected={ui.reverseCounting}
                                multiSelect
                                disabled={ui.busy}
                                onSelect={() =>
                                    ui.run(() => SelectInfoPanelService.setReverseCounting(ui.host, !ui.reverseCounting))
                                }
                                src={ui.reverseCounting ? i_ToggleOn : i_ToggleOff}
                                focusKey={VR.FOCUS_DISABLED}
                                className={VR.toolButtonTheme.button}
                            />
                        </FocusDisabled>
                    </VR.Section>
                    <VR.Section title={translate("HighwayAggregateSettings.MileageMarkers")}>
                        <FocusDisabled>
                            <NumberDD
                                disabled={ui.busy}
                                items={ui.mileageIntervalItems}
                                value={ui.mileageIntervalDropdownValue}
                                onChange={(choice) => {
                                    void ui.setMileageIntervalChoice(choice);
                                }}
                            />
                        </FocusDisabled>
                    </VR.Section>
                    {ui.mileageMarkersEnabled && ui.mileageModelItems.length > 0 && (
                        <VR.Section title={translate("HighwayAggregateSettings.MileageModel")}>
                            <FocusDisabled>
                                <StringDD
                                    disabled={ui.busy}
                                    items={ui.mileageModelItems}
                                    value={ui.mileageModelId}
                                    onChange={(id) => {
                                        void ui.setMileageModelId(id);
                                    }}
                                />
                            </FocusDisabled>
                        </VR.Section>
                    )}
                    {ui.showReassuranceSignModel && (
                        <VR.Section title={translate("HighwayAggregateSettings.ReassuranceSignModel")}>
                            <FocusDisabled>
                                <StringDD
                                    disabled={ui.busy}
                                    items={ui.roadEntranceModelItems}
                                    value={ui.roadEntranceModelDropdownValue}
                                    onChange={(id) => {
                                        void ui.setRoadEntranceModelId(id);
                                    }}
                                />
                            </FocusDisabled>
                        </VR.Section>
                    )}
                    <VR.Section title={translate("HighwayAggregateSettings.WarningSignBindings")}>
                        <HighwayWarningSignSection host={ui.host} busy={ui.busy} onChanged={onChanged} layout="tool" />
                    </VR.Section>
                </>
            )}
        </>
    );
};

/**
 * ADR highway settings. Pass `surface="tool"` from Road Grouping tool options;
 * SIP (Addresses) keeps the default InfoRow + Checkbox layout.
 */
export const HighwayAggregateSettings = ({ response, onChanged, hostEntity, surface = "sip" }: Props) => {
    const ui = useHighwayAggregateUi(response, onChanged, hostEntity);
    if (!VanillaComponentResolver.instance || !ui) return <></>;
    return <>
        {surface === "tool"
            ? <HighwayAggregateSettingsTool ui={ui} onChanged={onChanged} />
            : <HighwayAggregateSettingsSip ui={ui} onChanged={onChanged} />}
        {ui.hasHighwayRoute && <JunctionPanel key={ui.currentHighwayId} route={ui.currentHighwayId} />}
    </>;
};
