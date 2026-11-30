import { AggregateMarkerKindDefaults, PlaceablePrefabHit } from "adr";
import { ObjectTyped } from "object-typed";
import AdrHighwayRoutesSystem, {
    DisplayInformation,
    PylonFormat,
    PylonMaterial,
} from "service/AdrHighwayRoutesSystem";

export const KIND_DEFAULTS_FALLBACK: AggregateMarkerKindDefaults = {
    useCustomAsset: false,
    customPrefabType: "",
    customPrefabName: "",
    displayInformation: DisplayInformation.CUSTOM_1,
    numericCustomParam1: 0,
    numericCustomParam2: 0,
    pylonCount: 1,
    pylonSpacing: 0.25,
    pylonMaterial: PylonMaterial.Metal,
    pylonFormat: PylonFormat.Cylinder,
    pylonHeight: 2,
    positionOffset: [0, 0, 0],
    rotationOffset: [0, 0, 0],
};

type Vec3 = { x: number; y: number; z: number };

const ZERO_VEC: Vec3 = { x: 0, y: 0, z: 0 };

export function vecFromApi(value: number[] | Vec3 | undefined): Vec3 {
    if (!value) {
        return { ...ZERO_VEC };
    }
    if (Array.isArray(value)) {
        return { x: value[0] ?? 0, y: value[1] ?? 0, z: value[2] ?? 0 };
    }
    return { x: value.x ?? 0, y: value.y ?? 0, z: value.z ?? 0 };
}

export function vecToApi(value: Vec3): number[] {
    return [value.x, value.y, value.z];
}

export function suggestionLabel(hit: PlaceablePrefabHit): string {
    const localized = (hit.localizedName || "").trim();
    const name = (hit.name || "").trim();
    if (localized && name && localized !== name) {
        return `${localized} (${name})`;
    }
    return localized || name || `${hit.type}:${hit.name}`;
}

export function normalizeDefaults(data: Partial<AggregateMarkerKindDefaults> | null | undefined): AggregateMarkerKindDefaults {
    const display = Math.min(
        DisplayInformation.CUSTOM_7,
        Math.max(DisplayInformation.CUSTOM_1, Math.round(data?.displayInformation ?? KIND_DEFAULTS_FALLBACK.displayInformation)),
    );
    const pylonCount = Math.min(2, Math.max(1, Math.round(data?.pylonCount || KIND_DEFAULTS_FALLBACK.pylonCount)));
    const pylonSpacing = Math.min(3, Math.max(0.05, data?.pylonSpacing && data.pylonSpacing > 0 ? data.pylonSpacing : KIND_DEFAULTS_FALLBACK.pylonSpacing));
    const pylonHeight = Math.min(10, Math.max(0.25, data?.pylonHeight && data.pylonHeight > 0 ? data.pylonHeight : KIND_DEFAULTS_FALLBACK.pylonHeight));
    const pylonMaterial = typeof data?.pylonMaterial === "number"
        && ObjectTyped.entries(PylonMaterial).some((x) => typeof x[1] === "number" && x[1] === data.pylonMaterial)
        ? data.pylonMaterial
        : KIND_DEFAULTS_FALLBACK.pylonMaterial;
    const pylonFormat = typeof data?.pylonFormat === "number"
        && ObjectTyped.entries(PylonFormat).some((x) => typeof x[1] === "number" && x[1] === data.pylonFormat)
        ? data.pylonFormat
        : KIND_DEFAULTS_FALLBACK.pylonFormat;
    const useCustomAsset = !!data?.useCustomAsset;
    const positionOffset = useCustomAsset
        ? vecToApi(vecFromApi(data?.positionOffset as number[] | undefined))
        : vecToApi(ZERO_VEC);
    const rotationOffset = useCustomAsset
        ? vecToApi(vecFromApi(data?.rotationOffset as number[] | undefined))
        : vecToApi(ZERO_VEC);
    return {
        useCustomAsset,
        customPrefabType: (data?.customPrefabType ?? "").trim(),
        customPrefabName: (data?.customPrefabName ?? "").trim(),
        displayInformation: display,
        numericCustomParam1: Math.round(data?.numericCustomParam1 ?? 0),
        numericCustomParam2: Math.round(data?.numericCustomParam2 ?? 0),
        pylonCount,
        pylonSpacing,
        pylonMaterial,
        pylonFormat,
        pylonHeight,
        positionOffset,
        rotationOffset,
    };
}