using Belzont.Utils;
using System;
using System.Collections.Generic;
using System.Globalization;
using Unity.Mathematics;
using static BelzontAdr.ADRHighwayMarkerData;
using static BelzontAdr.AdrAggregateMarkerKindSettingsSystem;
using BelzontAdr.Utils.AggregateMarker;
using BelzontAdr.Utils.WarningSigns;

namespace BelzontAdr
{
    public static class AdrHwPropsPresetsMapper
    {
        public const int SchemaVersion = 1;
        private const float ZeroEpsilon = 0.0001f;

        public enum ImportMode
        {
            Replace = 0,
            Add = 1,
        }

        public static AdrHwPropsPresetsDocumentXml FromCatalog(
            IReadOnlyDictionary<AdrAggregateMarkerKind, List<AggregateMarkerModelPreset>> catalog)
        {
            var doc = new AdrHwPropsPresetsDocumentXml { SchemaVersion = SchemaVersion };
            foreach (AdrAggregateMarkerKind kind in CatalogExportOrder())
            {
                if (!catalog.TryGetValue(kind, out List<AggregateMarkerModelPreset> list) || list == null)
                {
                    continue;
                }

                var kindXml = new AdrHwPropsPresetsKindXml { Kind = kind.ToString() };
                for (int i = 0; i < list.Count; i++)
                {
                    kindXml.Presets.Add(ToXmlRow(kind, list[i]));
                }

                doc.Kinds.Add(kindXml);
            }

            return doc;
        }

        public static bool TryValidateForImport(AdrHwPropsPresetsDocumentXml doc, out string error)
        {
            error = null;
            if (doc == null)
            {
                error = "Empty document.";
                return false;
            }

            if (doc.SchemaVersion != SchemaVersion)
            {
                error = $"Unsupported schemaVersion {doc.SchemaVersion} (expected {SchemaVersion}).";
                return false;
            }

            if (doc.Kinds == null)
            {
                return true;
            }

            for (int k = 0; k < doc.Kinds.Count; k++)
            {
                var kindNode = doc.Kinds[k];
                if (kindNode?.Presets == null
                    || !Enum.TryParse(kindNode.Kind, ignoreCase: false, out AdrAggregateMarkerKind kind))
                {
                    continue;
                }

                for (int i = 0; i < kindNode.Presets.Count; i++)
                {
                    var row = kindNode.Presets[i];
                    if (row == null)
                    {
                        continue;
                    }

                    if (kind == AdrAggregateMarkerKind.WarningSign)
                    {
                        if (string.IsNullOrWhiteSpace(row.Mbst)
                            || !AdrWarningSignReferenceUtil.TryResolveSignCodeFromMbst(row.Mbst, out _))
                        {
                            error = $"WarningSign preset #{i + 1}: missing or unknown mbst '{row.Mbst ?? string.Empty}'.";
                            return false;
                        }
                    }
                    else if (string.IsNullOrWhiteSpace(row.DisplayName))
                    {
                        error = $"{kind} preset #{i + 1}: displayName is required.";
                        return false;
                    }

                    if (!TryParseNumericCustomParam(row.NumericCustomParam1, out _))
                    {
                        error = $"{kind} preset #{i + 1}: invalid numericCustomParam1 '{row.NumericCustomParam1}'.";
                        return false;
                    }

                    if (!TryParseNumericCustomParam(row.NumericCustomParam2, out _))
                    {
                        error = $"{kind} preset #{i + 1}: invalid numericCustomParam2 '{row.NumericCustomParam2}'.";
                        return false;
                    }
                }
            }

            return true;
        }

        public static List<AggregateMarkerModelPreset> ToPresets(
            AdrAggregateMarkerKind kind,
            IEnumerable<AdrHwPropsPresetsPresetXml> rows)
        {
            var result = new List<AggregateMarkerModelPreset>();
            if (rows == null)
            {
                return result;
            }

            foreach (var row in rows)
            {
                if (row == null)
                {
                    continue;
                }

                if (kind == AdrAggregateMarkerKind.WarningSign)
                {
                    if (!AdrWarningSignReferenceUtil.TryResolveSignCodeFromMbst(row.Mbst, out MbstWarningSignCode signCode))
                    {
                        continue;
                    }

                    string storedName = AdrWarningSignPresetNaming.ComposeDisplayName(signCode, row.DisplayName);
                    result.Add(new AggregateMarkerModelPreset
                    {
                        id = Guid.NewGuid(),
                        displayName = storedName,
                        defaults = KindDefaultsFromXmlRow(row),
                    });
                    continue;
                }

                if (string.IsNullOrWhiteSpace(row.DisplayName))
                {
                    continue;
                }

                result.Add(new AggregateMarkerModelPreset
                {
                    id = Guid.NewGuid(),
                    displayName = AggregateMarkerModelPreset.ClampDisplayName(row.DisplayName),
                    defaults = KindDefaultsFromXmlRow(row),
                });
            }

            return result;
        }

        private static AdrHwPropsPresetsPresetXml ToXmlRow(AdrAggregateMarkerKind kind, AggregateMarkerModelPreset preset)
        {
            var row = new AdrHwPropsPresetsPresetXml();
            KindDefaults normalized = KindDefaults.Normalize(preset.defaults);
            bool isCustom = !string.IsNullOrWhiteSpace(normalized.customPrefabName);

            if (kind == AdrAggregateMarkerKind.WarningSign)
            {
                if (AdrWarningSignPresetNaming.TryParseSignCodeFromDisplayName(preset.displayName, out MbstWarningSignCode signCode))
                {
                    row.Mbst = AdrWarningSignReferenceUtil.GetMbstPlateId(signCode);
                    string suffix = AdrWarningSignPresetNaming.GetSuffixFromDisplayName(preset.displayName);
                    if (!string.IsNullOrEmpty(suffix))
                    {
                        row.DisplayName = suffix;
                    }
                }
            }
            else
            {
                row.DisplayName = preset.displayName ?? string.Empty;
            }

            if (isCustom)
            {
                row.CustomPrefabName = normalized.customPrefabName;
                if (!string.Equals(
                        normalized.customPrefabType,
                        AdrAggregateMarkerPrefabUtil.HighwayMarkerPrefabType,
                        StringComparison.Ordinal))
                {
                    row.CustomPrefabType = normalized.customPrefabType;
                }
            }
            else
            {
                row.DisplayInformation = normalized.displayInformation.ToString();
                if (normalized.numericCustomParam1 != 0)
                {
                    row.NumericCustomParam1 = FormatNumericCustomParam(normalized.numericCustomParam1);
                }

                if (normalized.numericCustomParam2 != 0)
                {
                    row.NumericCustomParam2 = FormatNumericCustomParam(normalized.numericCustomParam2);
                }
                row.PylonCount = normalized.pylonCount;
                row.PylonSpacing = normalized.pylonSpacing;
                row.PylonMaterial = normalized.pylonMaterial.ToString();
                row.PylonFormat = normalized.pylonFormat.ToString();
                row.PylonHeight = normalized.pylonHeight;
            }

            if (isCustom)
            {
                WriteOffsets(row, normalized);
            }

            return row;
        }

        private static void WriteOffsets(AdrHwPropsPresetsPresetXml row, KindDefaults defaults)
        {
            if (MathF.Abs(defaults.positionOffset.x) > ZeroEpsilon)
            {
                row.PosX = defaults.positionOffset.x;
            }

            if (MathF.Abs(defaults.positionOffset.y) > ZeroEpsilon)
            {
                row.PosY = defaults.positionOffset.y;
            }

            if (MathF.Abs(defaults.positionOffset.z) > ZeroEpsilon)
            {
                row.PosZ = defaults.positionOffset.z;
            }

            if (MathF.Abs(defaults.rotationOffset.x) > ZeroEpsilon)
            {
                row.RotX = defaults.rotationOffset.x;
            }

            if (MathF.Abs(defaults.rotationOffset.y) > ZeroEpsilon)
            {
                row.RotY = defaults.rotationOffset.y;
            }

            if (MathF.Abs(defaults.rotationOffset.z) > ZeroEpsilon)
            {
                row.RotZ = defaults.rotationOffset.z;
            }
        }

        public static KindDefaults KindDefaultsFromXmlRow(AdrHwPropsPresetsPresetXml row)
        {
            bool isCustom = !string.IsNullOrWhiteSpace(row.CustomPrefabName);
            var defaults = new KindDefaults
            {
                useCustomAsset = isCustom,
                customPrefabName = isCustom ? row.CustomPrefabName.Trim() : string.Empty,
                customPrefabType = isCustom
                    ? string.IsNullOrWhiteSpace(row.CustomPrefabType)
                        ? AdrAggregateMarkerPrefabUtil.HighwayMarkerPrefabType
                        : row.CustomPrefabType.Trim()
                    : string.Empty,
                positionOffset = isCustom
                    ? new float3(row.PosX, row.PosY, row.PosZ)
                    : float3.zero,
                rotationOffset = isCustom
                    ? new float3(row.RotX, row.RotY, row.RotZ)
                    : float3.zero,
            };

            if (!isCustom)
            {
                if (!string.IsNullOrEmpty(row.DisplayInformation)
                    && Enum.TryParse(row.DisplayInformation, ignoreCase: false, out DisplayInformation display))
                {
                    defaults.displayInformation = display;
                }

                TryParseNumericCustomParam(row.NumericCustomParam1, out int param1);
                TryParseNumericCustomParam(row.NumericCustomParam2, out int param2);
                defaults.numericCustomParam1 = param1;
                defaults.numericCustomParam2 = param2;
                defaults.pylonCount = row.PylonCount;
                defaults.pylonSpacing = row.PylonSpacing;
                if (!string.IsNullOrEmpty(row.PylonMaterial)
                    && Enum.TryParse(row.PylonMaterial, ignoreCase: false, out PylonMaterial material))
                {
                    defaults.pylonMaterial = material;
                }

                if (!string.IsNullOrEmpty(row.PylonFormat)
                    && Enum.TryParse(row.PylonFormat, ignoreCase: false, out PylonFormat format))
                {
                    defaults.pylonFormat = format;
                }

                defaults.pylonHeight = row.PylonHeight;
            }

            return KindDefaults.Normalize(defaults);
        }

        private static IEnumerable<AdrAggregateMarkerKind> CatalogExportOrder()
        {
            yield return AdrAggregateMarkerKind.Mileage;
            yield return AdrAggregateMarkerKind.RoadEntrance;
            yield return AdrAggregateMarkerKind.WarningSign;
        }

        private static string FormatNumericCustomParam(int value)
            => $"0x{unchecked((uint)value):X8}";

        /// <summary>Accepts <c>0x…</c> (hex) or plain decimal; empty/missing → 0.</summary>
        public static bool TryParseNumericCustomParam(string text, out int value)
        {
            value = 0;
            if (string.IsNullOrWhiteSpace(text))
            {
                return true;
            }

            string trimmed = text.Trim();
            if (trimmed.Length >= 2
                && trimmed[0] == '0'
                && (trimmed[1] == 'x' || trimmed[1] == 'X'))
            {
                string hexDigits = trimmed.Substring(2);
                if (string.IsNullOrEmpty(hexDigits))
                {
                    return false;
                }

                if (!uint.TryParse(hexDigits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint unsigned))
                {
                    return false;
                }

                value = unchecked((int)unsigned);
                return true;
            }

            return int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }
    }
}