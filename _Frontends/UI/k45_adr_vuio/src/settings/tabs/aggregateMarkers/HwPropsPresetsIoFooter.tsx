import { AggregateMarkerKindService } from "adr";
import { FilePickerDialog, VanillaComponentResolver, VanillaWidgets } from "@klyte45/vuio-commons";
import engine from "cohtml/cohtml";
import { ConfirmationDialog, Portal } from "cs2/ui";
import { FocusDisabled } from "cs2/input";
import { useCallback, useState } from "react";
import { translate } from "utility/translate";
import styles from "./aggregateMarkerKindSettings.module.scss";
import { HwPropsImportModeDialog } from "./HwPropsImportModeDialog";

type ExportResult = {
    ok: boolean;
    path?: string;
    displayPath?: string;
    error?: string;
};

type ImportResult = {
    ok: boolean;
    error?: string;
};

export const HwPropsPresetsIoFooter = ({ onCatalogChanged }: { onCatalogChanged: () => void }) => {
    const VR = VanillaComponentResolver.instance;
    const VW = VanillaWidgets.instance;
    const StringInput = VW?.StringInputField;

    const [exportModalOpen, setExportModalOpen] = useState(false);
    const [exportFileName, setExportFileName] = useState("");
    const [exportResult, setExportResult] = useState<ExportResult | null>(null);
    const [importPickerOpen, setImportPickerOpen] = useState(false);
    const [importReplaceConfirm, setImportReplaceConfirm] = useState<string | null>(null);
    const [importSuccessOpen, setImportSuccessOpen] = useState(false);
    const [importError, setImportError] = useState<string | null>(null);

    const diskDataProvider = useCallback(
        (folder: string, allowedExtension: string) =>
            AggregateMarkerKindService.listHwPropsPresetsFiles(folder, allowedExtension),
        [],
    );

    const closeExportModal = () => {
        setExportModalOpen(false);
        setExportFileName("");
    };

    const doExport = async () => {
        const name = exportFileName.trim();
        if (!name) {
            return;
        }

        const result = (await AggregateMarkerKindService.exportHwPropsPresetsToDisk(name)) as ExportResult;
        closeExportModal();
        if (result?.ok) {
            setExportResult(result);
        } else {
            setImportError(result?.error ?? translate("aggregateMarkerSettings.hwPropsExportFailed"));
        }
    };

    const runImport = async (path: string, replace: boolean) => {
        setImportReplaceConfirm(null);
        const result = (await AggregateMarkerKindService.importHwPropsPresetsFromDisk(path, replace)) as ImportResult;
        if (result?.ok) {
            onCatalogChanged();
            setImportSuccessOpen(true);
        } else {
            setImportError(result?.error ?? translate("aggregateMarkerSettings.hwPropsImportFailed"));
        }
    };

    const handleImportPick = (path?: string) => {
        if (!path) {
            return;
        }

        setImportReplaceConfirm(path);
    };

    if (!VR || !StringInput) {
        return null;
    }

    return (
        <>
            <div className={styles.hwPropsIoFooter + " k45_btnHost"}>
                <button type="button" className="neutralBtn" onClick={() => setExportModalOpen(true)}>
                    {translate("aggregateMarkerSettings.hwPropsExport")}
                </button>
                <button type="button" className="neutralBtn" onClick={() => setImportPickerOpen(true)}>
                    {translate("aggregateMarkerSettings.hwPropsImport")}
                </button>
            </div>
            <FilePickerDialog
                isActive={importPickerOpen}
                setIsActive={setImportPickerOpen}
                dialogTitle={translate("aggregateMarkerSettings.hwPropsImportTitle")}
                dialogPromptText={translate("aggregateMarkerSettings.hwPropsImportPrompt")}
                allowedExtensions={AggregateMarkerKindService.hwPropsPresetsFilePattern}
                initialFolder=""
                translate={translate}
                generateDataProvider={diskDataProvider}
                actionOnSuccess={handleImportPick}
            />
            {exportModalOpen && (
                <Portal>
                    <ConfirmationDialog
                        title={translate("aggregateMarkerSettings.hwPropsExportTitle")}
                        message=""
                        confirm={translate("aggregateMarkerSettings.hwPropsExportConfirm")}
                        cancel={engine.translate("Common.CANCEL")}
                        onConfirm={() => {
                            void doExport();
                        }}
                        onCancel={closeExportModal}
                    >
                        <FocusDisabled>
                            <div className={styles.hwPropsExportModal}>
                                <div className={styles.hwPropsExportPrompt}>
                                    {translate("aggregateMarkerSettings.hwPropsExportPrompt")}
                                </div>
                                <StringInput
                                    className={VW.editorItemModule?.input}
                                    value={exportFileName}
                                    maxLength={80}
                                    onChange={(v) => setExportFileName(v)}
                                />
                            </div>
                        </FocusDisabled>
                    </ConfirmationDialog>
                </Portal>
            )}
            {exportResult?.ok && (
                <Portal>
                    <ConfirmationDialog
                        title={translate("aggregateMarkerSettings.hwPropsExportSuccessTitle")}
                        message={`${translate("aggregateMarkerSettings.hwPropsExportSuccessBody")}\n${exportResult.displayPath ?? exportResult.path ?? ""}`}
                        confirm={translate("aggregateMarkerSettings.hwPropsOpenFolder")}
                        cancel={engine.translate("Common.OK")}
                        onConfirm={() => {
                            void AggregateMarkerKindService.openHwPropsPresetsFolder();
                            setExportResult(null);
                        }}
                        onCancel={() => setExportResult(null)}
                    />
                </Portal>
            )}
            <HwPropsImportModeDialog
                open={importReplaceConfirm != null}
                onReplace={() => {
                    if (importReplaceConfirm) {
                        void runImport(importReplaceConfirm, true);
                    }
                }}
                onAdd={() => {
                    if (importReplaceConfirm) {
                        void runImport(importReplaceConfirm, false);
                    }
                }}
                onCancel={() => setImportReplaceConfirm(null)}
            />
            {importSuccessOpen && (
                <Portal>
                    <ConfirmationDialog
                        title={translate("aggregateMarkerSettings.hwPropsImportSuccessTitle")}
                        message={translate("aggregateMarkerSettings.hwPropsImportSuccessBody")}
                        confirm={engine.translate("Common.OK")}
                        cancel=""
                        onConfirm={() => setImportSuccessOpen(false)}
                        onCancel={() => setImportSuccessOpen(false)}
                    />
                </Portal>
            )}
            {importError && (
                <Portal>
                    <ConfirmationDialog
                        title={translate("aggregateMarkerSettings.hwPropsImportErrorTitle")}
                        message={importError}
                        confirm={engine.translate("Common.OK")}
                        cancel=""
                        onConfirm={() => setImportError(null)}
                        onCancel={() => setImportError(null)}
                    />
                </Portal>
            )}
        </>
    );
};