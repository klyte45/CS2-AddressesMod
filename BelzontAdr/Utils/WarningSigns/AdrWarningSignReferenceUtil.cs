using BelzontAdr;
using System;
using System.Collections.Generic;

namespace BelzontAdr.Utils.WarningSigns
{
    /// <summary>MBST / MUTCD / Vienna reference labels for shipped v1 plates (doc 16 + Vienna code table).</summary>
    public static class AdrWarningSignReferenceUtil
    {
        private readonly struct ReferenceRow
        {
            public readonly string Mbst;
            public readonly string Mutcd;
            public readonly string ViennaCode;

            public ReferenceRow(string mbst, string mutcd, string viennaCode)
            {
                Mbst = mbst;
                Mutcd = mutcd;
                ViennaCode = viennaCode;
            }
        }

        private static readonly Dictionary<int, ReferenceRow> s_rows = BuildRows();
        private static readonly Dictionary<string, int> s_mbstToSignCode = BuildMbstToSignCode(s_rows);
        private static readonly Dictionary<string, int> s_mutcdRefCounts = BuildReferenceCodeRefCounts(s_rows, static r => r.Mutcd);
        private static readonly Dictionary<string, int> s_viennaRefCounts = BuildReferenceCodeRefCounts(s_rows, static r => r.ViennaCode);

        public static string GetMbstPlateId(MbstWarningSignCode signCode)
        {
            if (!s_rows.TryGetValue((int)signCode, out ReferenceRow row))
            {
                return string.Empty;
            }

            return row.Mbst ?? string.Empty;
        }

        public static bool TryResolveSignCodeFromMbst(string mbst, out MbstWarningSignCode signCode)
        {
            signCode = MbstWarningSignCode.None;
            string trimmed = (mbst ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(trimmed))
            {
                return false;
            }

            if (!s_mbstToSignCode.TryGetValue(trimmed, out int code)
                || !MbstWarningSignRegistry.IsShippedV1Code(code))
            {
                return false;
            }

            signCode = (MbstWarningSignCode)code;
            return true;
        }

        public static string LookupReference(MbstWarningSignCode signCode, TrafficSignReferenceSystem system)
        {
            if (!s_rows.TryGetValue((int)signCode, out ReferenceRow row))
            {
                return string.Empty;
            }

            return system switch
            {
                TrafficSignReferenceSystem.Mutcd => FormatExternalReferenceLabel(row.Mutcd, row.Mbst, s_mutcdRefCounts),
                TrafficSignReferenceSystem.Vienna => FormatExternalReferenceLabel(row.ViennaCode, row.Mbst, s_viennaRefCounts),
                _ => row.Mbst,
            };
        }

        /// <summary>Missing/placeholder → MBST only; shared external code → "reference (MBST)".</summary>
        private static string FormatExternalReferenceLabel(
            string referenceCode,
            string mbst,
            Dictionary<string, int> refCounts)
        {
            if (string.IsNullOrEmpty(referenceCode) || referenceCode == "—")
            {
                return mbst;
            }

            if (refCounts.TryGetValue(referenceCode, out int count) && count > 1)
            {
                return $"{referenceCode} ({mbst})";
            }

            return referenceCode;
        }

        public static string FormatPresetLabel(string storedDisplayName, TrafficSignReferenceSystem system)
        {
            if (string.IsNullOrWhiteSpace(storedDisplayName))
            {
                return string.Empty;
            }

            string trimmed = storedDisplayName.Trim();
            if (!AdrWarningSignPresetNaming.TryParseSignCodeFromDisplayName(trimmed, out MbstWarningSignCode signCode))
            {
                return trimmed;
            }

            string reference = LookupReference(signCode, system);
            if (string.IsNullOrEmpty(reference))
            {
                return trimmed;
            }

            int prefixEnd = trimmed.IndexOf(']');
            string suffix = prefixEnd >= 0 && prefixEnd + 1 < trimmed.Length
                ? trimmed.Substring(prefixEnd + 1).TrimStart()
                : string.Empty;

            if (string.IsNullOrEmpty(suffix))
            {
                return reference;
            }

            return $"{reference} {suffix}";
        }

        public static string FormatSignCodeLabel(int signCode, TrafficSignReferenceSystem system)
        {
            if (!MbstWarningSignRegistry.IsShippedV1Code(signCode))
            {
                return string.Empty;
            }

            return LookupReference((MbstWarningSignCode)signCode, system);
        }

        private static Dictionary<string, int> BuildReferenceCodeRefCounts(
            Dictionary<int, ReferenceRow> rows,
            Func<ReferenceRow, string> getCode)
        {
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var pair in rows)
            {
                string code = getCode(pair.Value);
                if (string.IsNullOrEmpty(code) || code == "—")
                {
                    continue;
                }

                counts.TryGetValue(code, out int n);
                counts[code] = n + 1;
            }

            return counts;
        }

        private static Dictionary<string, int> BuildMbstToSignCode(Dictionary<int, ReferenceRow> rows)
        {
            var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in rows)
            {
                string plate = pair.Value.Mbst;
                if (string.IsNullOrEmpty(plate))
                {
                    continue;
                }

                map[plate] = pair.Key;
            }

            return map;
        }

        private static Dictionary<int, ReferenceRow> BuildRows()
        {
            return new Dictionary<int, ReferenceRow>
            {
                { 10, new ReferenceRow("A-1a", "W1-2L", "A, 1a") },
                { 11, new ReferenceRow("A-1b", "W1-2R", "A, 1b") },
                { 12, new ReferenceRow("A-2a", "W1-2L", "A, 1a") },
                { 13, new ReferenceRow("A-2b", "W1-2R", "A, 1b") },
                { 14, new ReferenceRow("A-3a", "W1-5", "A, 1c") },
                { 17, new ReferenceRow("A-3b", "W1-5", "A, 1d") },
                { 15, new ReferenceRow("A-5a", "W1-3L", "A, 1c") },
                { 16, new ReferenceRow("A-5b", "W1-3R", "A, 1d") },
                { 18, new ReferenceRow("A-4a", "W1-3L", "A, 1c") },
                { 19, new ReferenceRow("A-4b", "W1-3R", "A, 1d") },
                { 20, new ReferenceRow("A-6a", "W2-1", "A, 19a") },
                { 21, new ReferenceRow("A-6b", "W2-1", "A, 19a") },
                { 22, new ReferenceRow("A-7a", "W2-3L", "A, 19b") },
                { 23, new ReferenceRow("A-7b", "W2-3R", "A, 19c") },
                { 24, new ReferenceRow("A-8", "W2-2", "A, 19") },
                { 25, new ReferenceRow("A-9", "W2-4", "A, 19") },
                { 26, new ReferenceRow("A-10a", "W2-3L", "A, 19d") },
                { 27, new ReferenceRow("A-10b", "W2-3R", "A, 19e") },
                { 28, new ReferenceRow("A-11a", "W2-3L", "A, 19d") },
                { 29, new ReferenceRow("A-11b", "W2-3R", "A, 19e") },
                { 35, new ReferenceRow("A-11c", "W2-3L", "A, 19d") },
                { 36, new ReferenceRow("A-11d", "W2-3R", "A, 19e") },
                { 30, new ReferenceRow("A-12", "W2-6", "A, 21") },
                { 31, new ReferenceRow("A-13a", "W4-1L", "A, 20a") },
                { 32, new ReferenceRow("A-13b", "W4-1R", "A, 20b") },
                { 33, new ReferenceRow("A-14", "W3-3", "A, 17") },
                { 34, new ReferenceRow("A-15", "W3-2", "A, 17a") },
                { 40, new ReferenceRow("A-20a", "W7-1", "A, 2a") },
                { 41, new ReferenceRow("A-20b", "W7-1", "A, 3a") },
                { 42, new ReferenceRow("A-21a", "W5-1", "A, 4a") },
                { 43, new ReferenceRow("A-21b", "W5-1L", "A, 4b") },
                { 44, new ReferenceRow("A-21c", "W5-1R", "A, 4b") },
                { 47, new ReferenceRow("A-21d", "—", "A, 4") },
                { 48, new ReferenceRow("A-21e", "—", "A, 4") },
                { 49, new ReferenceRow("A-21f", "W5-1", "A, 4a") },
                { 45, new ReferenceRow("A-22", "W5-2", "A, 4") },
                { 46, new ReferenceRow("A-25", "W6-3", "A, 18") },
                { 50, new ReferenceRow("A-32a", "W11-2", "A, 12a") },
                { 51, new ReferenceRow("A-32b", "W11-2", "A, 12b") },
                { 60, new ReferenceRow("A-39", "W10-1", "A, 26") },
                { 61, new ReferenceRow("A-40", "W10-3", "A, 25") },
                { 62, new ReferenceRow("A-16", "W10-5", "A, 30") },
                { 73, new ReferenceRow("A-45", "W11-1", "A, 4") },
                { 70, new ReferenceRow("A-42a", "W6-1", "A, 4") },
                { 71, new ReferenceRow("A-42b", "W6-2", "A, 4") },
                { 72, new ReferenceRow("A-42c", "W6-1", "A, 4") },
                { 74, new ReferenceRow("A-42d", "W6-2", "A, 4") },
            };
        }
    }
}