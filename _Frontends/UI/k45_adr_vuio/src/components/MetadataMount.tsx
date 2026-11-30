import { ObjectTyped } from "object-typed";
import { useState, useEffect, useRef } from "react";
import { AdrFields, AdrFieldData, Condition } from "service/AdrHighwayRoutesSystem";

/** Minimal number binding used by SIP/tool MultiUIValueBinding and settings local state. */
export type MetadataParamBinding = {
    value: number;
    set: (value: number) => any;
};

type MetadataProps = {
    metadata: AdrFields<string>;
    parameters: MetadataParamBinding[];
    /** Bumps when preset/layout reload should re-read parameters (not on each param edit). */
    syncRevision?: string | number;
    output: React.FC<MountMetadataComponentProps>;
};
export const MetadataMount = ({ metadata, parameters, syncRevision, output: Output }: MetadataProps) => {
    const [storedValues, setStoredValues] = useState<Record<keyof typeof metadata, number>>({});
    const suppressPushRef = useRef(false);
    /** When true, storedValues updates are UI-only (slider drag); cleared on commit. */
    const previewOnlyRef = useRef(false);

    function selectParam(fieldData: AdrFieldData<string>) {
        return parameters[fieldData.parameter];
    }
    function paramValueToFieldValue(value: number, fieldData: AdrFieldData<string>) {
        const result = (value >> fieldData.position) & (fieldData.size == 31 ? 0x7fff_ffff : (1 << (fieldData.size)) - 1);
        return result;
    }
    function mergeFieldValueToParam(paramValue: number, fieldValue: number, fieldData: AdrFieldData<string>) {
        const maskRelative = fieldData.size == 31 ? 0x7fff_ffff : ((1 << (fieldData.size)) - 1);
        const relativeValue = fieldValue & maskRelative;
        const maskAbsolute = maskRelative << fieldData.position;
        const absoluteValue = relativeValue << fieldData.position;
        return (paramValue & ~maskAbsolute) | absoluteValue;
    }

    function checkConditionsAreMet(field: AdrFieldData<string>, values: Record<string, number>) {
        return field.condition == undefined || evaluateCondition(field.condition, values);
    }

    function evaluateCondition(condition: Condition<string>, values: Record<string, number>): boolean {
        const [k, v] = ObjectTyped.entries(condition)[0];
        switch (k) {
            case "or":
                return (v as Condition<string>[]).some(x => evaluateCondition(x, values));
            case "and":
                return (v as Condition<string>[]).every(x => evaluateCondition(x, values));
        }
        const valueArray = (v as [string, number]);
        switch (k) {
            case "eq":
                return values[valueArray[0]] == valueArray[1];
            case "ne":
                return values[valueArray[0]] != valueArray[1];
            case "gt":
                return values[valueArray[0]] > valueArray[1];
            case "lt":
                return values[valueArray[0]] < valueArray[1];
        }
        return false;
    }

    function storedValuesHydrated(values: Record<string, number>): boolean {
        return ObjectTyped.keys(metadata).every((k) => typeof values[k] === "number");
    }

    useEffect(() => {
        suppressPushRef.current = true;
        setStoredValues(ObjectTyped.fromEntries(
            ObjectTyped.entries(metadata).map(x => {
                return [x[0], paramValueToFieldValue(selectParam(x[1]).value, x[1])];
            })
        ));
        queueMicrotask(() => {
            suppressPushRef.current = false;
        });
    }, [metadata, syncRevision]);

    useEffect(() => {
        if (suppressPushRef.current || previewOnlyRef.current || !storedValuesHydrated(storedValues)) {
            return;
        }

        let param0 = parameters[0].value;
        let param1 = parameters[1].value;
        for (const [fieldKey, fieldData] of ObjectTyped.entries(metadata)) {
            if (!checkConditionsAreMet(fieldData, storedValues)) {
                continue;
            }
            const slice = storedValues[fieldKey];
            if (fieldData.parameter === 0) {
                param0 = mergeFieldValueToParam(param0, slice, fieldData);
            } else {
                param1 = mergeFieldValueToParam(param1, slice, fieldData);
            }
        }

        if (param0 !== parameters[0].value) {
            parameters[0].set(param0);
        }
        if (param1 !== parameters[1].value) {
            parameters[1].set(param1);
        }
    }, [storedValues, metadata]);
    const validOptions = ObjectTyped.entries(metadata).filter(x => checkConditionsAreMet(x[1], storedValues));

    return (
        <Output
            validOptions={validOptions}
            setStoredValues={(f, v) => {
                previewOnlyRef.current = false;
                setStoredValues({ ...storedValues, [f]: v * 1 });
            }}
            previewStoredValues={(f, v) => {
                previewOnlyRef.current = true;
                setStoredValues({ ...storedValues, [f]: v * 1 });
            }}
            storedValues={storedValues}
        />
    );
};
export type MountMetadataComponentProps = {
    validOptions: [string, AdrFieldData<string>][];
    setStoredValues: (field: string, newValue: number) => any;
    /** Update UI only; does not push parameter bindings (use for slider drag). */
    previewStoredValues?: (field: string, newValue: number) => any;
    storedValues: Record<string, number>;
};