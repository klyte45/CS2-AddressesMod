import { RoadGroupingSegmentCard } from "tool/RoadGroupingToolOptions";

export const CHAIN_METERS_UNSET = -1;

const formatRangeNumbers = (low: number, high: number) => (low === high ? `${low}` : `${low}–${high}`);

/** Display backend-authored card.label only. */
export const formatRoadGroupingCardLabel = (card: RoadGroupingSegmentCard): string => {
    const rawLabel = typeof card.label === "string" ? card.label.trim() : "";
    if (rawLabel.length > 0) {
        return rawLabel;
    }

    return formatRangeNumbers(card.numberLow, card.numberHigh);
};