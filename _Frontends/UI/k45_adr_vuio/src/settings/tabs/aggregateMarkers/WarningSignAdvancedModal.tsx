import {
    Entity,
    SelectInfoPanelService,
    WarningSignBindingRow,
} from "adr";
import { LocElementType, VanillaComponentResolver, VanillaWidgets, VANILLA_SCROLLABLE_RESERVE_PROPS } from "@klyte45/vuio-commons";
import { DropdownItem, LocElement } from "cs2/bindings";
import { Portal, Scrollable, Tooltip } from "cs2/ui";
import { FocusDisabled } from "cs2/input";
import { useCallback, useEffect, useMemo, useState } from "react";
import { GamePanel, gamePanelTheme } from "../../AdrSettingsPanel";
import { translate } from "utility/translate";
import styles from "./warningSignAdvanced.module.scss";
import { compareReferenceLabels } from "./warningSignSort";

const DISABLED_PRESET_ID = "00000000000000000000000000000000";

type Props = {
    host: Entity;
    open: boolean;
    onClose: () => void;
    onChanged?: () => void | Promise<void>;
};

function presetLabel(displayName: string, formatted?: string) {
    return formatted && formatted.length > 0 ? formatted : displayName;
}

function rowDropdownItems(row: WarningSignBindingRow): DropdownItem<string>[] {
    const disabledItem: DropdownItem<string> = {
        value: DISABLED_PRESET_ID,
        displayName: {
            __Type: LocElementType.String,
            value: translate("warningSign.bindingDisabled"),
        } as LocElement,
    };
    const items = row.presetOptions.map((preset) => ({
        value: preset.id,
        displayName: {
            __Type: LocElementType.String,
            value: presetLabel(preset.displayName, preset.formattedDisplayName),
        } as LocElement,
    }));
    return [disabledItem, ...items];
}

function rowDropdownValue(row: WarningSignBindingRow): string {
    if (!row.enabled || !row.presetId) {
        return DISABLED_PRESET_ID;
    }
    return row.presetId;
}

export const WarningSignAdvancedModal = ({ host, open, onClose, onChanged }: Props) => {
    const VR = VanillaComponentResolver.instance;
    const VW = VanillaWidgets.instance;
    const StringDD = VW?.DropdownField<string>();
    const PanelTitleBar = VR?.PanelTitleBar;

    const [rows, setRows] = useState<WarningSignBindingRow[]>([]);
    const [busy, setBusy] = useState(false);

    const refresh = useCallback(async () => {
        const list = await SelectInfoPanelService.listWarningSignBindingRows(host);
        setRows(list);
    }, [host]);

    useEffect(() => {
        if (open) {
            void refresh();
        }
    }, [open, refresh]);

    const onSetBinding = async (signCode: number, presetId: string) => {
        setBusy(true);
        try {
            const id = presetId === DISABLED_PRESET_ID ? "" : presetId;
            await SelectInfoPanelService.setWarningSignBinding(host, signCode, id);
            await refresh();
            await onChanged?.();
        } finally {
            setBusy(false);
        }
    };

    const sortedRows = useMemo(
        () => [...rows].sort((a, b) => compareReferenceLabels(a.referenceLabel, b.referenceLabel)),
        [rows],
    );

    if (!open || !VR || !StringDD || !PanelTitleBar) {
        return <></>;
    }

    return (
        <Portal>
            <div className={styles.anchor}>
                <FocusDisabled>
                    <GamePanel
                        className={styles.panel}
                        theme={gamePanelTheme}
                        onClose={onClose}
                        header={(
                            <PanelTitleBar onCloseOverride={onClose}>
                                {translate("warningSign.advancedTitleHighway")}
                            </PanelTitleBar>
                        )}
                    >
                        <FocusDisabled>
                            <div className={styles.content}>
                                <Scrollable className={styles.scrollable} {...VANILLA_SCROLLABLE_RESERVE_PROPS}>
                                    <div className={styles.rowList}>
                                        {sortedRows.map((row) => (
                                            <Tooltip key={row.signCode} tooltip={translate(row.glossaryKey)}>
                                                <VR.InfoRow
                                                    disableFocus
                                                    left={(
                                                        <span className={styles.rowLabel}>
                                                            {row.referenceLabel}
                                                        </span>
                                                    )}
                                                    right={(
                                                        <StringDD
                                                            className={styles.rowDropdown}
                                                            disabled={busy}
                                                            items={rowDropdownItems(row)}
                                                            value={rowDropdownValue(row)}
                                                            onChange={(id) => {
                                                                void onSetBinding(row.signCode, id);
                                                            }}
                                                        />
                                                    )}
                                                />
                                            </Tooltip>
                                        ))}
                                    </div>
                                </Scrollable>
                                <div className={styles.footer}>
                                    <div className="k45_dialogBtns">
                                        <button type="button" className="positiveBtn" onClick={() => onClose()}>
                                            {translate("warningSign.advancedClose")}
                                        </button>
                                    </div>
                                </div>
                            </div>
                        </FocusDisabled>
                    </GamePanel>
                </FocusDisabled>
            </div>
        </Portal>
    );
};