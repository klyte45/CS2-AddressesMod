using Belzont.Interfaces;
using Belzont.Utils;
using System;
using System.IO;

namespace BelzontAdr
{
    public static class AdrHwPropsPresetsFilesManager
    {
        public const string FileExtension = ".adrhwpresets.xml";
        public const string FileExtensionPattern = "*" + FileExtension;

        public static string HwPropsPresetsFolder { get; } =
            Path.Combine(AddressesCs2Mod.ModSettingsRootFolder, "HwPropsPresets");

        public static void EnsureFolder()
        {
            KFileUtils.EnsureFolderCreation(HwPropsPresetsFolder);
        }

        public static string SanitizeBaseFileName(string baseNameWithoutExtension)
        {
            string trimmed = KFileUtils.RemoveInvalidFilenameChars((baseNameWithoutExtension ?? string.Empty).Trim());
            return string.IsNullOrEmpty(trimmed) ? "hw-props-presets" : trimmed;
        }

        public static string ResolveUniqueFilePath(string baseNameWithoutExtension)
        {
            EnsureFolder();
            string safeBase = SanitizeBaseFileName(baseNameWithoutExtension);
            string path = Path.Combine(HwPropsPresetsFolder, safeBase + FileExtension);
            if (!File.Exists(path))
            {
                return path;
            }

            for (int n = 2; n < 10_000; n++)
            {
                string candidate = Path.Combine(HwPropsPresetsFolder, $"{safeBase}_{n}{FileExtension}");
                if (!File.Exists(candidate))
                {
                    return candidate;
                }
            }

            return Path.Combine(HwPropsPresetsFolder, $"{safeBase}_{Guid.NewGuid():N}{FileExtension}");
        }

        public static string ToDisplayPath(string fullPath)
        {
            if (string.IsNullOrEmpty(fullPath))
            {
                return string.Empty;
            }

            string folder = HwPropsPresetsFolder.Replace('\\', '/');
            string normalized = Path.GetFullPath(fullPath).Replace('\\', '/');
            if (normalized.StartsWith(folder, StringComparison.OrdinalIgnoreCase))
            {
                return "<HwPropsPresets>/" + normalized.Substring(folder.Length).TrimStart('/');
            }

            return normalized;
        }

        public static string ReadXmlFile(string path)
        {
            string fullPath = ResolveExistingFile(path);
            return File.ReadAllText(fullPath);
        }

        public static void WriteXmlFile(string fullPath, string xml)
        {
            EnsureFolder();
            File.WriteAllText(fullPath, xml ?? string.Empty);
        }

        public static string ResolveExistingFile(string path)
        {
            string fullPath = Path.IsPathRooted(path)
                ? Path.GetFullPath(path)
                : Path.GetFullPath(Path.Combine(HwPropsPresetsFolder, path.Replace('/', Path.DirectorySeparatorChar)));
            string root = Path.GetFullPath(HwPropsPresetsFolder);
            if (!fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase)
                || !File.Exists(fullPath))
            {
                throw new IOException($"Invalid hw props presets path: {path}");
            }

            return fullPath;
        }
    }
}