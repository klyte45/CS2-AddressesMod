/** Split label into text chunks and numeric chunks (e.g. `A-9` before `A-10`). */
export function tokenizeReferenceLabel(label: string): (string | number)[] {
    const tokens: (string | number)[] = [];
    const re = /\d+|\D+/g;
    let match: RegExpExecArray | null;
    while ((match = re.exec(label)) !== null) {
        const part = match[0];
        if (/^\d+$/.test(part)) {
            tokens.push(parseInt(part, 10));
        } else {
            tokens.push(part.toLowerCase());
        }
    }
    return tokens;
}

/** Natural order for warning-sign reference labels (MBST / MUTCD / Vienna). */
export function compareReferenceLabels(a: string, b: string): number {
    const ta = tokenizeReferenceLabel(a);
    const tb = tokenizeReferenceLabel(b);
    const len = Math.min(ta.length, tb.length);
    for (let i = 0; i < len; i++) {
        const va = ta[i];
        const vb = tb[i];
        if (va === vb) {
            continue;
        }
        if (typeof va === "number" && typeof vb === "number") {
            return va - vb;
        }
        return String(va).localeCompare(String(vb), undefined, { sensitivity: "base" });
    }
    return ta.length - tb.length;
}
