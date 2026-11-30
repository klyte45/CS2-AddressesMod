using BelzontAdr.Utils.AggregateMarker;
using Belzont.Utils;
using Colossal;
using System;
using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using Unity.Entities;

namespace BelzontAdr
{
    public partial class AdrAggregateMarkerKindSettingsSystem
    {
        private void RegisterHwPropsPresetsBinders(Action<string, Delegate> callBinder)
        {
            callBinder($"{PREFIX}getHwPropsPresetsFolder", GetHwPropsPresetsFolderUi);
            callBinder($"{PREFIX}openHwPropsPresetsFolder", OpenHwPropsPresetsFolderUi);
            callBinder($"{PREFIX}listHwPropsPresetsFiles", ListHwPropsPresetsFilesUi);
            callBinder($"{PREFIX}exportHwPropsPresetsToDisk", ExportHwPropsPresetsToDiskUi);
            callBinder($"{PREFIX}importHwPropsPresetsFromDisk", ImportHwPropsPresetsFromDiskUi);
        }

        private static string GetHwPropsPresetsFolderUi()
        {
            AdrHwPropsPresetsFilesManager.EnsureFolder();
            return AdrHwPropsPresetsFilesManager.HwPropsPresetsFolder.Replace('\\', '/') + "/";
        }

        private static bool OpenHwPropsPresetsFolderUi()
        {
            AdrHwPropsPresetsFilesManager.EnsureFolder();
            RemoteProcess.OpenFolder(AdrHwPropsPresetsFilesManager.HwPropsPresetsFolder);
            return true;
        }

        private static object[] ListHwPropsPresetsFilesUi(string folder, string allowedExtension)
        {
            AdrHwPropsPresetsFilesManager.EnsureFolder();
            string root = Path.GetFullPath(AdrHwPropsPresetsFilesManager.HwPropsPresetsFolder).Replace('\\', '/');
            string targetFolder = string.IsNullOrEmpty(folder)
                ? root
                : Path.GetFullPath(folder.Replace('/', Path.DirectorySeparatorChar)).Replace('\\', '/');
            if (!targetFolder.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            {
                targetFolder = root;
            }

            if (!Directory.Exists(targetFolder))
            {
                return Array.Empty<object>();
            }

            string pattern = string.IsNullOrEmpty(allowedExtension)
                ? AdrHwPropsPresetsFilesManager.FileExtensionPattern
                : allowedExtension;
            var list = new List<object>();
            foreach (string dir in Directory.GetDirectories(targetFolder))
            {
                list.Add(new
                {
                    displayName = Path.GetFileName(dir),
                    directory = true,
                    fullPath = dir.Replace('\\', '/') + "/",
                });
            }

            foreach (string file in Directory.GetFiles(targetFolder, pattern))
            {
                list.Add(new
                {
                    displayName = Path.GetFileName(file),
                    directory = false,
                    fullPath = file.Replace('\\', '/'),
                });
            }

            return list.ToArray();
        }

        private object ExportHwPropsPresetsToDiskUi(string baseFileNameWithoutExtension)
        {
            if (string.IsNullOrWhiteSpace(baseFileNameWithoutExtension))
            {
                return new { ok = false, error = "File name is required." };
            }

            try
            {
                EnsureWarningSignCatalogExists();
                var doc = AdrHwPropsPresetsMapper.FromCatalog(m_catalog);
                string xml = XmlUtils.DefaultXmlSerialize(doc);
                string path = AdrHwPropsPresetsFilesManager.ResolveUniqueFilePath(baseFileNameWithoutExtension);
                AdrHwPropsPresetsFilesManager.WriteXmlFile(path, xml);
                return new
                {
                    ok = true,
                    path,
                    displayPath = AdrHwPropsPresetsFilesManager.ToDisplayPath(path),
                };
            }
            catch (Exception ex)
            {
                LogUtils.DoWarnLog($"exportHwPropsPresetsToDisk failed: {ex.Message}");
                return new { ok = false, error = ex.Message };
            }
        }

        private object ImportHwPropsPresetsFromDiskUi(string path, bool replace)
        {
            try
            {
                string xml = AdrHwPropsPresetsFilesManager.ReadXmlFile(path);
                var doc = XmlUtils.DefaultXmlDeserialize<AdrHwPropsPresetsDocumentXml>(xml);
                if (!AdrHwPropsPresetsMapper.TryValidateForImport(doc, out string validationError))
                {
                    return new { ok = false, error = validationError };
                }

                var counts = ApplyImportedHwPropsPresets(
                    doc,
                    replace ? AdrHwPropsPresetsMapper.ImportMode.Replace : AdrHwPropsPresetsMapper.ImportMode.Add);
                return new { ok = true, countsPerKind = counts };
            }
            catch (Exception ex)
            {
                LogUtils.DoWarnLog($"importHwPropsPresetsFromDisk failed: {ex.Message}");
                return new { ok = false, error = ex.Message };
            }
        }

        private Dictionary<string, int> ApplyImportedHwPropsPresets(
            AdrHwPropsPresetsDocumentXml doc,
            AdrHwPropsPresetsMapper.ImportMode mode)
        {
            if (doc?.Kinds != null)
            {
                foreach (AdrHwPropsPresetsKindXml kindNode in doc.Kinds)
                {
                    if (kindNode == null
                        || !Enum.TryParse(kindNode.Kind, ignoreCase: false, out AdrAggregateMarkerKind kind))
                    {
                        continue;
                    }

                    List<AggregateMarkerModelPreset> imported =
                        AdrHwPropsPresetsMapper.ToPresets(kind, kindNode.Presets);
                    int max = GetMaxPresetsForKind(kind);

                    if (mode == AdrHwPropsPresetsMapper.ImportMode.Replace)
                    {
                        if (imported.Count > max)
                        {
                            imported = imported.GetRange(0, max);
                        }

                        if (kind == AdrAggregateMarkerKind.WarningSign)
                        {
                            EnsureWarningSignCatalogExists();
                            m_catalog[kind] = imported;
                        }
                        else if (imported.Count == 0)
                        {
                            if (m_catalog.ContainsKey(kind))
                            {
                                m_catalog[kind].Clear();
                            }

                            EnsureCatalog(kind);
                        }
                        else
                        {
                            m_catalog[kind] = imported;
                        }
                    }
                    else
                    {
                        List<AggregateMarkerModelPreset> list = GetCatalogList(kind);
                        for (int i = 0; i < imported.Count && list.Count < max; i++)
                        {
                            list.Add(imported[i]);
                        }
                    }
                }
            }

            RebuildAllIndices();
            EnsureAllCatalogsNonEmpty();
            AfterWarningSignCatalogMutation();
            SanitizeAllHighwayAggregatesAfterCatalogImport();
            m_dirty = true;

            return new Dictionary<string, int>
            {
                { nameof(AdrAggregateMarkerKind.Mileage), GetCatalogList(AdrAggregateMarkerKind.Mileage).Count },
                { nameof(AdrAggregateMarkerKind.RoadEntrance), GetCatalogList(AdrAggregateMarkerKind.RoadEntrance).Count },
                { nameof(AdrAggregateMarkerKind.WarningSign), GetCatalogList(AdrAggregateMarkerKind.WarningSign).Count },
            };
        }

        private void SanitizeAllHighwayAggregatesAfterCatalogImport()
        {
            var query = GetEntityQuery(
                ComponentType.ReadWrite<ADRNameAggregateMarkerRules>(),
                ComponentType.ReadOnly<ADRNameAggregate>());
            using NativeArray<Entity> entities = query.ToEntityArray(Allocator.Temp);
            for (int i = 0; i < entities.Length; i++)
            {
                Entity aggregate = entities[i];
                var rules = EntityManager.GetComponentData<ADRNameAggregateMarkerRules>(aggregate);
                ValidateAndSanitizeRules(ref rules);
                EntityManager.SetComponentData(aggregate, rules);
                ValidateAndSanitizeWarningSignBindings(EntityManager, aggregate);
                AdrAggregateMarkerDirtyUtil.MarkMarkersDirty(EntityManager, aggregate);
            }
        }
    }
}