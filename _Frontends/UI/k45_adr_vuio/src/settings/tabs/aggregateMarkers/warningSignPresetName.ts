const STORED_PREFIX = /^\[(\d+)\]/;
const MAX_STORED_LENGTH = 30;

export function parsePresetStoredName(displayName: string): { signCode: number; suffix: string } {
    const trimmed = displayName?.trim() ?? "";
    const match = STORED_PREFIX.exec(trimmed);
    if (!match) {
        return { signCode: 0, suffix: trimmed };
    }

    const signCode = Number.parseInt(match[1], 10);
    const prefixEnd = trimmed.indexOf("]");
    const suffix =
        prefixEnd >= 0 && prefixEnd + 1 < trimmed.length ? trimmed.slice(prefixEnd + 1).trimStart() : "";
    return { signCode, suffix };
}

export function composePresetStoredName(signCode: number, suffix: string): string {
    const prefix = `[${signCode}]`;
    const rest = suffix.trim();
    if (!rest) {
        return prefix.length <= MAX_STORED_LENGTH ? prefix : prefix.slice(0, MAX_STORED_LENGTH);
    }

    const full = `${prefix} ${rest}`;
    return full.length <= MAX_STORED_LENGTH ? full : full.slice(0, MAX_STORED_LENGTH);
}

export function maxSuffixLength(signCode: number): number {
    if (signCode <= 0) {
        return MAX_STORED_LENGTH;
    }

    return Math.max(0, MAX_STORED_LENGTH - `[${signCode}] `.length);
}