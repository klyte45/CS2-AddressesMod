using System.Text.RegularExpressions;

namespace BelzontAdr
{
    public static class CtbWarningSignPresetNaming
    {
        private static readonly Regex s_prefixRegex = new(@"^\[(\d+)\]", RegexOptions.Compiled);

        public static bool TryParseSignCodeFromDisplayName(string displayName, out CtbWarningSignCode signCode)
        {
            signCode = CtbWarningSignCode.None;
            if (string.IsNullOrWhiteSpace(displayName))
            {
                return false;
            }

            var match = s_prefixRegex.Match(displayName.Trim());
            if (!match.Success || !int.TryParse(match.Groups[1].Value, out int code))
            {
                return false;
            }

            if (!CtbWarningSignRegistry.IsShippedV1Code(code))
            {
                return false;
            }

            signCode = (CtbWarningSignCode)code;
            return true;
        }

        public static string FormatRequiredPrefix(CtbWarningSignCode code) => $"[{(int)code}]";
    }
}