import { VanillaComponentResolver } from "@klyte45/vuio-commons";
import engine from "cohtml/cohtml";
import { Portal } from "cs2/ui";
import { FocusDisabled } from "cs2/input";
import { translate } from "utility/translate";

type Props = {
    open: boolean;
    onReplace: () => void;
    onAdd: () => void;
    onCancel: () => void;
};

/**
 * Two real import actions (Replace / Add) plus Cancel — not ConfirmationDialog,
 * whose cancel slot is dismiss-oriented and was misused for "Add".
 */
export const HwPropsImportModeDialog = ({ open, onReplace, onAdd, onCancel }: Props) => {
    if (!open) {
        return null;
    }

    const Dialog = VanillaComponentResolver.instance.Dialog;
    if (!Dialog) {
        return null;
    }

    return (
        <Portal>
            <Dialog
                onClose={onCancel}
                title={translate("aggregateMarkerSettings.hwPropsImportModeTitle")}
                buttons={
                    <FocusDisabled>
                        <div className="k45_btnHost k45_dialogBtns">
                            <button type="button" className="negativeBtn" onClick={onReplace}>
                                {translate("aggregateMarkerSettings.hwPropsImportReplace")}
                            </button>
                            <button type="button" className="positiveBtn" onClick={onAdd}>
                                {translate("aggregateMarkerSettings.hwPropsImportAdd")}
                            </button>
                            <button type="button" className="neutralBtn" onClick={onCancel}>
                                {engine.translate("Common.CANCEL")}
                            </button>
                        </div>
                    </FocusDisabled>
                }
            >
                <p>{translate("aggregateMarkerSettings.hwPropsImportModeBody")}</p>
            </Dialog>
        </Portal>
    );
};
