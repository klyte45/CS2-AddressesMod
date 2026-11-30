using BelzontAdr;
using System.Text.RegularExpressions;

namespace BelzontAdr.Utils.WarningSigns
{
    public static class AdrWarningSignPresetNaming
    {
        private static readonly Regex s_prefixRegex = new(@"^\[(\d+)\]", RegexOptions.Compiled);

        public static bool TryParseSignCodeFromDisplayName(string displayName, out MbstWarningSignCode signCode)
        {
            signCode = MbstWarningSignCode.None;
            if (string.IsNullOrWhiteSpace(displayName))
            {
                return false;
            }

            var match = s_prefixRegex.Match(displayName.Trim());
            if (!match.Success || !int.TryParse(match.Groups[1].Value, out int code))
            {
                return false;
            }

            if (!MbstWarningSignRegistry.IsShippedV1Code(code))
            {
                return false;
            }

            signCode = (MbstWarningSignCode)code;
            return true;
        }

        public static string FormatRequiredPrefix(MbstWarningSignCode code) => $"[{(int)code}]";

        /// <summary>Cosmetic text after the <c>[int]</c> prefix (trimmed).</summary>
        public static string GetSuffixFromDisplayName(string displayName)
        {
            if (string.IsNullOrWhiteSpace(displayName))
            {
                return string.Empty;
            }

            string trimmed = displayName.Trim();
            if (!s_prefixRegex.IsMatch(trimmed))
            {
                return trimmed;
            }

            int prefixEnd = trimmed.IndexOf(']');
            if (prefixEnd < 0 || prefixEnd + 1 >= trimmed.Length)
            {
                return string.Empty;
            }

            return trimmed.Substring(prefixEnd + 1).TrimStart();
        }

        /// <summary>Stored catalog name: <c>[{int}]</c> + optional space + suffix (≤30).</summary>
        public static string ComposeDisplayName(MbstWarningSignCode code, string suffix)
        {
            string prefix = FormatRequiredPrefix(code);
            string rest = suffix?.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(rest))
            {
                return AggregateMarkerModelPreset.ClampDisplayName(prefix);
            }

            return AggregateMarkerModelPreset.ClampDisplayName($"{prefix} {rest}");
        }
    }
}