using BelzontAdr.Utils.AggregateMarker;
using Belzont.Interfaces;
using Belzont.Utils;
using Colossal.Entities;
using Colossal.Serialization.Entities;
using Game;
using Game.Prefabs;
using Game.UI;
using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using static BelzontAdr.ADRHighwayMarkerData;
using BelzontAdr.Utils.WarningSigns;

namespace BelzontAdr
{
    /// <summary>
    /// City-save host for per-<see cref="AdrAggregateMarkerKind"/> named model presets (1–20 per kind).
    /// </summary>
    public partial class AdrAggregateMarkerKindSettingsSystem : GameSystemBase, IBelzontBindable, IDefaultSerializable
    {
        private const string PREFIX = "aggregateMarkerKind.";
        private const uint CURRENT_VERSION = 4;
        private const int SearchDefaultLimit = 20;

        /// <summary>Populated while deserializing save v2 → v3, before aggregate rules v1 → v2 upgrade.</summary>
        internal static Colossal.Hash128 MigratedMileagePresetId;

        /// <summary>Populated while deserializing save v2 → v3 (ordered preset list).</summary>
        internal static Colossal.Hash128[] MigratedRoadEntrancePresetIds;

        private readonly Dictionary<AdrAggregateMarkerKind, List<AggregateMarkerModelPreset>> m_catalog = new();
        private readonly Dictionary<AdrAggregateMarkerKind, Dictionary<Colossal.Hash128, int>> m_idIndex = new();
        private KindDefaults.UIData? m_clipboardDefaults;
        private TrafficSignReferenceSystem m_trafficSignReferenceSystem = TrafficSignReferenceSystem.Mbst;
        private bool m_dirty;

        private PrefabSystem m_prefabSystem;
        private ImageSystem m_imageSystem;
        private NameSystem m_nameSystem;
        private EntityQuery m_placeablePrefabsQuery;

        public bool IsDirty => m_dirty;

        public void ClearDirty() => m_dirty = false;

        public void MarkDirty() => m_dirty = true;

        public KindDefaults GetDefaultsForAggregateSpawn(
            EntityManager entityManager,
            Entity aggregate,
            AdrAggregateMarkerKind kind)
        {
            if (!entityManager.TryGetComponent(aggregate, out ADRNameAggregateMarkerRules rules))
            {
                return KindDefaults.SpawnBlocked();
            }

            Colossal.Hash128 presetId = kind switch
            {
                AdrAggregateMarkerKind.Mileage => rules.mileageModelId,
                AdrAggregateMarkerKind.RoadEntrance => rules.roadEntranceModelId,
                AdrAggregateMarkerKind.WarningSign => default,
                _ => default,
            };

            if (presetId == default || !TryGetPresetDefaults(kind, presetId, out KindDefaults defaults))
            {
                return KindDefaults.SpawnBlocked();
            }

            return defaults;
        }

        public bool TryGetDefaultsForWarningSignSpawn(
            EntityManager entityManager,
            Entity aggregate,
            MbstWarningSignCode signCode,
            out KindDefaults defaults)
        {
            defaults = KindDefaults.SpawnBlocked();
            if (!AdrWarningSignRulesUtil.TryGetBindingPresetId(entityManager, aggregate, signCode, out Colossal.Hash128 presetId))
            {
                return false;
            }

            if (!TryGetPresetDefaults(AdrAggregateMarkerKind.WarningSign, presetId, out defaults))
            {
                defaults = KindDefaults.SpawnBlocked();
                return false;
            }

            return true;
        }

        public bool TryGetPresetDefaults(AdrAggregateMarkerKind kind, Colossal.Hash128 id, out KindDefaults defaults)
        {
            defaults = default;
            if (id == default || !TryGetPresetIndex(kind, id, out int index))
            {
                return false;
            }

            defaults = KindDefaults.Normalize(m_catalog[kind][index].defaults);
            return true;
        }

        public void ValidateAndSanitizeRules(ref ADRNameAggregateMarkerRules rules)
        {
            EnsureCatalog(AdrAggregateMarkerKind.Mileage);
            EnsureCatalog(AdrAggregateMarkerKind.RoadEntrance);
            EnsureWarningSignCatalogExists();

            if (rules.mileageModelId != default && !TryGetPresetIndex(AdrAggregateMarkerKind.Mileage, rules.mileageModelId, out _))
            {
                rules.mileageModelId = default;
            }

            if (rules.roadEntranceModelId != default && !TryGetPresetIndex(AdrAggregateMarkerKind.RoadEntrance, rules.roadEntranceModelId, out _))
            {
                rules.roadEntranceModelId = default;
            }
        }

        public void ValidateAndSanitizeWarningSignBindings(EntityManager entityManager, Entity aggregate)
        {
            EnsureWarningSignCatalogExists();
            if (!entityManager.TryGetBuffer(aggregate, true, out DynamicBuffer<ADRNameAggregateWarningSignBinding> bindings))
            {
                return;
            }

            for (int i = bindings.Length - 1; i >= 0; i--)
            {
                var entry = bindings[i];
                if (!MbstWarningSignRegistry.IsShippedV1Code(entry.signCode))
                {
                    bindings.RemoveAt(i);
                    continue;
                }

                if (entry.presetId != default && !TryGetPresetIndex(AdrAggregateMarkerKind.WarningSign, entry.presetId, out _))
                {
                    entry.presetId = default;
                    bindings[i] = entry;
                }
            }
        }

        public void ApplyDefaultModelIds(ref ADRNameAggregateMarkerRules rules)
        {
            EnsureCatalog(AdrAggregateMarkerKind.Mileage);
            EnsureCatalog(AdrAggregateMarkerKind.RoadEntrance);

            if (rules.mileageModelId == default && TryGetFirstPresetId(AdrAggregateMarkerKind.Mileage, out var mileageId))
            {
                rules.mileageModelId = mileageId;
            }

            if (rules.roadEntranceModelId == default && TryGetFirstPresetId(AdrAggregateMarkerKind.RoadEntrance, out var entranceId))
            {
                rules.roadEntranceModelId = entranceId;
            }
        }

        public bool IsGenerationAllowedForKind(in ADRNameAggregateMarkerRules rules, AdrAggregateMarkerKind kind)
        {
            Colossal.Hash128 id = kind switch
            {
                AdrAggregateMarkerKind.Mileage => rules.mileageModelId,
                AdrAggregateMarkerKind.RoadEntrance => rules.roadEntranceModelId,
                _ => default,
            };

            if (kind == AdrAggregateMarkerKind.WarningSign)
            {
                return false;
            }

            return id != default && TryGetPresetIndex(kind, id, out _);
        }

        public bool IsGenerationAllowedForKind(
            EntityManager entityManager,
            Entity aggregate,
            in ADRNameAggregateMarkerRules rules,
            AdrAggregateMarkerKind kind)
        {
            if (kind == AdrAggregateMarkerKind.WarningSign)
            {
                return AdrWarningSignRulesUtil.HasAnyEnabledBinding(entityManager, aggregate);
            }

            return IsGenerationAllowedForKind(rules, kind);
        }

        protected override void OnCreate()
        {
            base.OnCreate();
            m_prefabSystem = World.GetOrCreateSystemManaged<PrefabSystem>();
            m_imageSystem = World.GetOrCreateSystemManaged<ImageSystem>();
            m_nameSystem = World.GetOrCreateSystemManaged<NameSystem>();
            m_placeablePrefabsQuery = GetEntityQuery(
                ComponentType.ReadOnly<PrefabData>(),
                ComponentType.ReadOnly<StaticObjectData>(),
                ComponentType.ReadOnly<ObjectData>());
            EnsureCatalog(AdrAggregateMarkerKind.Mileage);
            EnsureCatalog(AdrAggregateMarkerKind.RoadEntrance);
        }

        public void SetupCallBinder(Action<string, Delegate> callBinder)
        {
            callBinder($"{PREFIX}listPresets", ListPresetsUi);
            callBinder($"{PREFIX}getPreset", GetPresetUi);
            callBinder($"{PREFIX}setPreset", SetPresetUi);
            callBinder($"{PREFIX}addPreset", AddPresetUi);
            callBinder($"{PREFIX}removePreset", RemovePresetUi);
            callBinder($"{PREFIX}renamePreset", RenamePresetUi);
            callBinder($"{PREFIX}copyKindDefaultsToClipboard", CopyKindDefaultsToClipboardUi);
            callBinder($"{PREFIX}pasteKindDefaultsFromClipboard", PasteKindDefaultsFromClipboardUi);
            callBinder($"{PREFIX}getClipboardHasPayload", GetClipboardHasPayloadUi);
            callBinder($"{PREFIX}searchPlaceablePrefabs", SearchPlaceablePrefabsUi);
            callBinder($"{PREFIX}resolvePlaceablePrefab", ResolvePlaceablePrefabUi);
            RegisterWarningSignBinders(callBinder);
            RegisterHwPropsPresetsBinders(callBinder);
        }

        public void SetupEventBinder(Action<string, Delegate> eventBinder) { }

        public void SetupCaller(Action<string, object[]> eventCaller) { }

        protected override void OnUpdate() { }

        #region Catalog

        private static int GetMaxPresetsForKind(AdrAggregateMarkerKind kind)
            => kind == AdrAggregateMarkerKind.WarningSign
                ? MbstWarningSignRegistry.MaxCatalogPresets
                : AggregateMarkerModelPreset.MaxPresetsPerKind;

        private void EnsureWarningSignCatalogExists()
        {
            if (!m_catalog.TryGetValue(AdrAggregateMarkerKind.WarningSign, out _))
            {
                m_catalog[AdrAggregateMarkerKind.WarningSign] = new List<AggregateMarkerModelPreset>();
                RebuildIndex(AdrAggregateMarkerKind.WarningSign);
            }
        }

        private void EnsureCatalog(AdrAggregateMarkerKind kind)
        {
            if (kind == AdrAggregateMarkerKind.WarningSign)
            {
                EnsureWarningSignCatalogExists();
                return;
            }

            if (!m_catalog.TryGetValue(kind, out List<AggregateMarkerModelPreset> list) || list.Count == 0)
            {
                // existingCount: 0 — do not call GetCatalogList here (would recurse through CreateFactoryPreset).
                m_catalog[kind] = new List<AggregateMarkerModelPreset> { CreateFactoryPreset(kind, null, 0) };
                RebuildIndex(kind);
            }
        }

        private List<AggregateMarkerModelPreset> GetCatalogList(AdrAggregateMarkerKind kind)
        {
            if (kind == AdrAggregateMarkerKind.WarningSign)
            {
                EnsureWarningSignCatalogExists();
                return m_catalog[kind];
            }

            EnsureCatalog(kind);
            return m_catalog[kind];
        }

        private bool TryGetPresetIndex(AdrAggregateMarkerKind kind, Colossal.Hash128 id, out int index)
        {
            index = -1;
            if (id == default)
            {
                return false;
            }

            return m_idIndex.TryGetValue(kind, out var map) && map.TryGetValue(id, out index);
        }

        private bool TryGetFirstPresetId(AdrAggregateMarkerKind kind, out Colossal.Hash128 id)
        {
            id = default;
            var list = GetCatalogList(kind);
            if (list.Count == 0)
            {
                return false;
            }

            id = list[0].id;
            return id != default;
        }

        private void RebuildIndex(AdrAggregateMarkerKind kind)
        {
            if (!m_idIndex.TryGetValue(kind, out var map))
            {
                map = new Dictionary<Colossal.Hash128, int>();
                m_idIndex[kind] = map;
            }

            map.Clear();
            if (!m_catalog.TryGetValue(kind, out var list))
            {
                return;
            }

            for (int i = 0; i < list.Count; i++)
            {
                map[list[i].id] = i;
            }
        }

        private void RebuildAllIndices()
        {
            m_idIndex.Clear();
            foreach (AdrAggregateMarkerKind kind in Enum.GetValues(typeof(AdrAggregateMarkerKind)))
            {
                if (m_catalog.ContainsKey(kind))
                {
                    RebuildIndex(kind);
                }
            }
        }

        private AggregateMarkerModelPreset CreateFactoryPreset(
            AdrAggregateMarkerKind kind,
            string displayNameOverride,
            int? existingCountForName = null)
        {
            int countForName = existingCountForName
                ?? (m_catalog.TryGetValue(kind, out var list) ? list.Count : 0);

            return new AggregateMarkerModelPreset
            {
                id = Guid.NewGuid(),
                displayName = displayNameOverride ?? GetFactoryDisplayName(countForName),
                defaults = KindDefaults.CreateFactorySeed(),
            };
        }

        private static string GetFactoryDisplayName(int existingCount)
        {
            string baseName = LocalizationExtensions.Translate(
                "K45::ADR.vuio[aggregateMarkerSettings.factoryPresetDefault]");
            if (existingCount <= 0)
            {
                return AggregateMarkerModelPreset.ClampDisplayName(baseName);
            }

            return AggregateMarkerModelPreset.ClampDisplayName($"{baseName} {existingCount + 1}");
        }

        private static string GetMigratedRoadEntranceDisplayName(int slotIndex)
        {
            string key = slotIndex switch
            {
                0 => "K45::ADR.vuio[HighwayAggregateSettings.RoadEntranceModel1]",
                1 => "K45::ADR.vuio[HighwayAggregateSettings.RoadEntranceModel2]",
                _ => "K45::ADR.vuio[HighwayAggregateSettings.RoadEntranceModel3]",
            };

            return AggregateMarkerModelPreset.ClampDisplayName(LocalizationExtensions.Translate(key));
        }

        private void ClearHighwayRefsForPreset(AdrAggregateMarkerKind kind, Colossal.Hash128 id)
        {
            var query = GetEntityQuery(ComponentType.ReadWrite<ADRNameAggregateMarkerRules>(), ComponentType.ReadOnly<ADRNameAggregate>());
            using var entities = query.ToEntityArray(Allocator.Temp);
            for (int i = 0; i < entities.Length; i++)
            {
                Entity aggregate = entities[i];
                var rules = EntityManager.GetComponentData<ADRNameAggregateMarkerRules>(aggregate);
                bool changed = false;

                if (kind == AdrAggregateMarkerKind.Mileage && rules.mileageModelId.Equals(id))
                {
                    rules.mileageModelId = default;
                    changed = true;
                }

                if (kind == AdrAggregateMarkerKind.RoadEntrance && rules.roadEntranceModelId.Equals(id))
                {
                    rules.roadEntranceModelId = default;
                    changed = true;
                }

                if (kind == AdrAggregateMarkerKind.WarningSign
                    && EntityManager.TryGetBuffer(aggregate, true, out DynamicBuffer<ADRNameAggregateWarningSignBinding> bindings))
                {
                    for (int b = 0; b < bindings.Length; b++)
                    {
                        if (bindings[b].presetId.Equals(id))
                        {
                            bindings[b] = new ADRNameAggregateWarningSignBinding(bindings[b].signCode, default);
                            changed = true;
                        }
                    }
                }

                if (changed)
                {
                    EntityManager.SetComponentData(aggregate, rules);
                    AdrAggregateMarkerDirtyUtil.MarkMarkersDirty(EntityManager, aggregate);
                }
            }
        }

        #endregion

        public AggregateMarkerModelPreset.PresetSummaryUi[] ListPresetsForUi(int kindByte)
            => ListPresetsUi(kindByte);

        #region UI binders

        private AggregateMarkerModelPreset.PresetSummaryUi[] ListPresetsUi(int kindByte)
        {
            var kind = (AdrAggregateMarkerKind)kindByte;
            var list = GetCatalogList(kind);
            var result = new AggregateMarkerModelPreset.PresetSummaryUi[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                result[i] = ToPresetSummaryUi(list[i], kind);
            }

            return result;
        }

        private AggregateMarkerModelPreset.PresetUi GetPresetUi(int kindByte, string idText)
        {
            var kind = (AdrAggregateMarkerKind)kindByte;
            if (!Colossal.Hash128.TryParse(idText, out Colossal.Hash128 id) || !TryGetPresetIndex(kind, id, out int index))
            {
                return default;
            }

            return GetCatalogList(kind)[index].ToUi();
        }

        private bool SetPresetUi(int kindByte, string idText, string displayName, KindDefaults.UIData defaultsUi)
        {
            var kind = (AdrAggregateMarkerKind)kindByte;
            if (!Colossal.Hash128.TryParse(idText, out Colossal.Hash128 id) || !TryGetPresetIndex(kind, id, out int index))
            {
                return false;
            }

            var list = GetCatalogList(kind);
            var preset = list[index];
            if (!string.IsNullOrWhiteSpace(displayName))
            {
                preset.displayName = AggregateMarkerModelPreset.ClampDisplayName(displayName);
            }

            preset.defaults = KindDefaults.FromUI(defaultsUi);

            list[index] = preset;
            if (kind == AdrAggregateMarkerKind.WarningSign)
            {
                AfterWarningSignCatalogMutation();
            }
            else
            {
                m_dirty = true;
            }

            return true;
        }

        private AggregateMarkerModelPreset.PresetSummaryUi AddPresetUi(int kindByte)
        {
            var kind = (AdrAggregateMarkerKind)kindByte;
            var list = GetCatalogList(kind);
            if (list.Count >= GetMaxPresetsForKind(kind))
            {
                return default;
            }

            string displayNameOverride = kind == AdrAggregateMarkerKind.WarningSign
                ? CreateWarningSignFactoryDisplayName()
                : null;
            var preset = CreateFactoryPreset(kind, displayNameOverride);
            list.Add(preset);
            RebuildIndex(kind);
            if (kind == AdrAggregateMarkerKind.WarningSign)
            {
                AfterWarningSignCatalogMutation();
            }
            else
            {
                m_dirty = true;
            }

            return ToPresetSummaryUi(preset, kind);
        }

        private bool RemovePresetUi(int kindByte, string idText)
        {
            var kind = (AdrAggregateMarkerKind)kindByte;
            var list = GetCatalogList(kind);
            int minCount = kind == AdrAggregateMarkerKind.WarningSign ? 0 : 1;
            if (list.Count <= minCount || !Colossal.Hash128.TryParse(idText, out Colossal.Hash128 id) || !TryGetPresetIndex(kind, id, out int index))
            {
                return false;
            }

            list.RemoveAt(index);
            RebuildIndex(kind);
            ClearHighwayRefsForPreset(kind, id);
            if (kind == AdrAggregateMarkerKind.WarningSign)
            {
                AfterWarningSignCatalogMutation();
            }
            else
            {
                m_dirty = true;
            }

            return true;
        }

        private bool RenamePresetUi(int kindByte, string idText, string displayName)
        {
            var kind = (AdrAggregateMarkerKind)kindByte;
            if (!Colossal.Hash128.TryParse(idText, out Colossal.Hash128 id) || !TryGetPresetIndex(kind, id, out int index))
            {
                return false;
            }

            var list = GetCatalogList(kind);
            var preset = list[index];
            preset.displayName = AggregateMarkerModelPreset.ClampDisplayName(displayName);
            list[index] = preset;
            if (kind == AdrAggregateMarkerKind.WarningSign)
            {
                AfterWarningSignCatalogMutation();
            }
            else
            {
                m_dirty = true;
            }

            return true;
        }

        private bool CopyKindDefaultsToClipboardUi(KindDefaults.UIData defaults)
        {
            m_clipboardDefaults = defaults;
            return true;
        }

        private bool PasteKindDefaultsFromClipboardUi(int kindByte, string idText)
        {
            if (m_clipboardDefaults == null)
            {
                return false;
            }

            return SetPresetUi(kindByte, idText, null, m_clipboardDefaults.Value);
        }

        private bool GetClipboardHasPayloadUi() => m_clipboardDefaults != null;

        private PlaceablePrefabUi[] SearchPlaceablePrefabsUi(string query, int limit)
        {
            int cap = limit > 0 ? math.min(limit, SearchDefaultLimit) : SearchDefaultLimit;
            string q = (query ?? string.Empty).Trim();
            bool hasQuery = q.Length > 0;
            string qLower = hasQuery ? q.ToLowerInvariant() : string.Empty;

            var results = new List<PlaceablePrefabUi>();
            using var entities = m_placeablePrefabsQuery.ToEntityArray(Allocator.Temp);
            for (int i = 0; i < entities.Length; i++)
            {
                Entity prefabEntity = entities[i];
                if (!TryBuildPlaceableUi(prefabEntity, out PlaceablePrefabUi entry))
                {
                    continue;
                }

                if (hasQuery)
                {
                    bool match = (!string.IsNullOrEmpty(entry.name) && entry.name.ToLowerInvariant().Contains(qLower))
                        || (!string.IsNullOrEmpty(entry.localizedName) && entry.localizedName.ToLowerInvariant().Contains(qLower))
                        || (!string.IsNullOrEmpty(entry.type) && entry.type.ToLowerInvariant().Contains(qLower));
                    if (!match)
                    {
                        continue;
                    }
                }

                results.Add(entry);
            }

            results.Sort(ComparePlaceablePrefabUiAlphabetical);
            if (results.Count > cap)
            {
                results.RemoveRange(cap, results.Count - cap);
            }

            return results.ToArray();
        }

        private static int ComparePlaceablePrefabUiAlphabetical(PlaceablePrefabUi a, PlaceablePrefabUi b)
        {
            int byLabel = string.Compare(
                PlaceablePrefabSortLabel(a),
                PlaceablePrefabSortLabel(b),
                StringComparison.InvariantCultureIgnoreCase);
            if (byLabel != 0)
            {
                return byLabel;
            }

            return string.Compare(a.name, b.name, StringComparison.InvariantCultureIgnoreCase);
        }

        private static string PlaceablePrefabSortLabel(PlaceablePrefabUi entry)
        {
            if (!string.IsNullOrEmpty(entry.localizedName))
            {
                return entry.localizedName;
            }

            return entry.name ?? string.Empty;
        }

        private PlaceablePrefabUi ResolvePlaceablePrefabUi(string type, string name)
        {
            if (string.IsNullOrWhiteSpace(type) || string.IsNullOrWhiteSpace(name))
            {
                return null;
            }

            if (!AdrAggregateMarkerPrefabUtil.TryGetSpawnData(
                    EntityManager,
                    m_prefabSystem,
                    type.Trim(),
                    name.Trim(),
                    out Entity prefabEntity,
                    out _))
            {
                return null;
            }

            return TryBuildPlaceableUi(prefabEntity, out PlaceablePrefabUi entry) ? entry : null;
        }

        private bool TryBuildPlaceableUi(Entity prefabEntity, out PlaceablePrefabUi entry)
        {
            entry = null;
            if (prefabEntity == Entity.Null
                || !EntityManager.Exists(prefabEntity)
                || !EntityManager.HasComponent<StaticObjectData>(prefabEntity)
                || !EntityManager.HasComponent<ObjectData>(prefabEntity)
                || !m_prefabSystem.TryGetPrefab(prefabEntity, out PrefabBase prefabBase)
                || prefabBase is null)
            {
                return false;
            }

            PrefabID id = prefabBase.GetPrefabID();
            string type = prefabBase.GetType().Name;
            string name = prefabBase.name ?? string.Empty;
            if (string.IsNullOrEmpty(name))
            {
                name = id.GetName() ?? string.Empty;
            }

            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            string localized = m_nameSystem.GetRenderedLabelName(prefabEntity);
            if (string.IsNullOrEmpty(localized))
            {
                localized = m_prefabSystem.GetPrefabName(prefabEntity) ?? name;
            }

            entry = new PlaceablePrefabUi
            {
                type = type,
                name = name,
                localizedName = localized,
                thumbnail = m_imageSystem.GetThumbnail(prefabEntity) ?? m_imageSystem.placeholderIcon
            };
            return true;
        }

        #endregion

        #region Serialization

        public void Serialize<W>(W writer) where W : IWriter
        {
            writer.Write(CURRENT_VERSION);
            writer.Write(m_catalog.Count);
            foreach (var kvp in m_catalog)
            {
                writer.Write((byte)kvp.Key);
                writer.Write(kvp.Value.Count);
                for (int i = 0; i < kvp.Value.Count; i++)
                {
                    kvp.Value[i].Serialize(writer);
                }
            }

            writer.Write((byte)m_trafficSignReferenceSystem);
        }

        public void Deserialize<R>(R reader) where R : IReader
        {
            uint version = reader.CheckVersionK45(CURRENT_VERSION, GetType());
            m_catalog.Clear();
            MigratedMileagePresetId = default;
            MigratedRoadEntrancePresetIds = null;

            if (version >= 3)
            {
                reader.Read(out int kindCount);
                for (int k = 0; k < kindCount; k++)
                {
                    reader.Read(out byte kindByte);
                    var kind = (AdrAggregateMarkerKind)kindByte;
                    reader.Read(out int presetCount);
                    var list = new List<AggregateMarkerModelPreset>(math.clamp(presetCount, 0, AggregateMarkerModelPreset.MaxPresetsPerKind));
                    for (int i = 0; i < presetCount; i++)
                    {
                        var preset = new AggregateMarkerModelPreset();
                        preset.Deserialize(reader);
                        list.Add(preset);
                    }

                    m_catalog[kind] = list;
                }

                if (version >= 4)
                {
                    reader.Read(out byte referenceSystemByte);
                    m_trafficSignReferenceSystem = Enum.IsDefined(typeof(TrafficSignReferenceSystem), referenceSystemByte)
                        ? (TrafficSignReferenceSystem)referenceSystemByte
                        : TrafficSignReferenceSystem.Mbst;
                }
                else
                {
                    m_trafficSignReferenceSystem = TrafficSignReferenceSystem.Mbst;
                }

                RebuildAllIndices();
                EnsureAllCatalogsNonEmpty();
                m_dirty = false;
                return;
            }

            DeserializeFromVersion2(reader, version);
            RebuildAllIndices();
            EnsureAllCatalogsNonEmpty();
            m_dirty = false;
        }

        private void DeserializeFromVersion2<R>(R reader, uint version) where R : IReader
        {
            var legacyDefaults = new Dictionary<AdrAggregateMarkerKind, KindDefaults>();
            reader.Read(out int count);
            for (int i = 0; i < count; i++)
            {
                reader.Read(out byte kindByte);
                var defaults = KindDefaults.CreateDefault((AdrAggregateMarkerKind)kindByte);
                defaults.Deserialize(reader);
                legacyDefaults[(AdrAggregateMarkerKind)kindByte] = KindDefaults.Normalize(defaults);
            }

            KindDefaults mileagePayload = legacyDefaults.TryGetValue(AdrAggregateMarkerKind.Mileage, out var mileage)
                ? mileage
                : KindDefaults.CreateDefault(AdrAggregateMarkerKind.Mileage);

            var mileagePreset = new AggregateMarkerModelPreset
            {
                id = Guid.NewGuid(),
                displayName = GetFactoryDisplayName(0),
                defaults = mileagePayload,
            };
            m_catalog[AdrAggregateMarkerKind.Mileage] = new List<AggregateMarkerModelPreset> { mileagePreset };
            MigratedMileagePresetId = mileagePreset.id;

            var roadEntranceList = new List<AggregateMarkerModelPreset>();
            const int legacyRoadEntranceCount = 3;
            if (version >= 2)
            {
                reader.Read(out int presetCount);
                int readCount = math.min(presetCount, legacyRoadEntranceCount);
                for (int i = 0; i < readCount; i++)
                {
                    var presetDefaults = CreateLegacyRoadEntranceDefault(i);
                    presetDefaults.Deserialize(reader);
                    roadEntranceList.Add(new AggregateMarkerModelPreset
                    {
                        id = Guid.NewGuid(),
                        displayName = GetMigratedRoadEntranceDisplayName(i),
                        defaults = KindDefaults.Normalize(presetDefaults),
                    });
                }

                for (int i = readCount; i < presetCount; i++)
                {
                    var skip = CreateLegacyRoadEntranceDefault(0);
                    skip.Deserialize(reader);
                }
            }

            if (roadEntranceList.Count == 0)
            {
                roadEntranceList.Add(CreateFactoryPreset(AdrAggregateMarkerKind.RoadEntrance, GetFactoryDisplayName(0)));
            }

            m_catalog[AdrAggregateMarkerKind.RoadEntrance] = roadEntranceList;
            MigratedRoadEntrancePresetIds = new Colossal.Hash128[roadEntranceList.Count];
            for (int i = 0; i < roadEntranceList.Count; i++)
            {
                MigratedRoadEntrancePresetIds[i] = roadEntranceList[i].id;
            }
        }

        private static KindDefaults CreateLegacyRoadEntranceDefault(int slotIndex)
        {
            string assetName = slotIndex switch
            {
                0 => "MotorwaySign01 Placeholder",
                1 => "EU_MotorwaySign01",
                _ => "NA_MotorwaySign01",
            };

            return KindDefaults.Normalize(new KindDefaults
            {
                useCustomAsset = true,
                customPrefabType = AdrAggregateMarkerPrefabUtil.HighwayMarkerPrefabType,
                customPrefabName = assetName,
                rotationOffset = new float3(0f, -90f, 0f),
            });
        }

        private void EnsureAllCatalogsNonEmpty()
        {
            EnsureCatalog(AdrAggregateMarkerKind.Mileage);
            EnsureCatalog(AdrAggregateMarkerKind.RoadEntrance);
        }

        public void SetDefaults(Context context)
        {
            m_catalog.Clear();
            m_idIndex.Clear();
            MigratedMileagePresetId = default;
            MigratedRoadEntrancePresetIds = null;

            m_catalog[AdrAggregateMarkerKind.Mileage] = new List<AggregateMarkerModelPreset>
            {
                CreateFactoryPreset(AdrAggregateMarkerKind.Mileage, GetFactoryDisplayName(0)),
            };
            m_catalog[AdrAggregateMarkerKind.RoadEntrance] = new List<AggregateMarkerModelPreset>
            {
                CreateFactoryPreset(AdrAggregateMarkerKind.RoadEntrance, GetFactoryDisplayName(0)),
            };
            RebuildAllIndices();
            m_clipboardDefaults = null;
            m_trafficSignReferenceSystem = TrafficSignReferenceSystem.Mbst;
            m_dirty = false;
        }

        #endregion

        public class PlaceablePrefabUi
        {
            public string type;
            public string name;
            public string localizedName;
            public string thumbnail;
        }

        public struct KindDefaults : ISerializable
        {
            private const uint CURRENT_VERSION = 1;

            public bool useCustomAsset;
            public string customPrefabType;
            public string customPrefabName;

            public DisplayInformation displayInformation;
            public int numericCustomParam1;
            public int numericCustomParam2;

            public byte pylonCount;
            public float pylonSpacing;
            public PylonMaterial pylonMaterial;
            public PylonFormat pylonFormat;
            public float pylonHeight;

            /// <summary>Custom asset only: local position offset (meters), relative to slot facing.</summary>
            public float3 positionOffset;

            /// <summary>Custom asset only: local rotation offset (degrees, Unity euler Y/X/Z via <see cref="KMathUtils"/>).</summary>
            public float3 rotationOffset;

            public readonly bool HasCompleteCustomPrefab
                => useCustomAsset
                   && !string.IsNullOrWhiteSpace(customPrefabType)
                   && !string.IsNullOrWhiteSpace(customPrefabName);

            public static KindDefaults CreateFactorySeed()
            {
                return Normalize(new KindDefaults
                {
                    useCustomAsset = true,
                    customPrefabType = AdrAggregateMarkerPrefabUtil.HighwayMarkerPrefabType,
                    customPrefabName = "MotorwaySign01 Placeholder",
                    rotationOffset = new float3(0f, -90f, 0f),
                });
            }

            /// <summary>Defaults that never resolve a spawn prefab (invalid / missing preset pick).</summary>
            public static KindDefaults SpawnBlocked()
            {
                return Normalize(new KindDefaults
                {
                    useCustomAsset = true,
                    customPrefabType = AdrAggregateMarkerPrefabUtil.HighwayMarkerPrefabType,
                    customPrefabName = string.Empty,
                });
            }

            public static KindDefaults CreateDefault(AdrAggregateMarkerKind kind)
            {
                if (kind == AdrAggregateMarkerKind.RoadEntrance)
                {
                    return CreateFactorySeed();
                }

                return Normalize(new()
                {
                    useCustomAsset = false,
                    customPrefabType = string.Empty,
                    customPrefabName = string.Empty,
                    displayInformation = DisplayInformation.CUSTOM_1,
                    numericCustomParam1 = 0,
                    numericCustomParam2 = 0,
                    pylonCount = 1,
                    pylonSpacing = 0.25f,
                    pylonMaterial = PylonMaterial.Metal,
                    pylonFormat = PylonFormat.Cylinder,
                    pylonHeight = 2f,
                    positionOffset = float3.zero,
                    rotationOffset = float3.zero
                });
            }

            public static KindDefaults Normalize(KindDefaults defaults)
            {
                defaults.customPrefabType = (defaults.customPrefabType ?? string.Empty).Trim();
                defaults.customPrefabName = (defaults.customPrefabName ?? string.Empty).Trim();

                if (defaults.useCustomAsset)
                {
                    return defaults;
                }

                defaults.customPrefabType = string.Empty;
                defaults.customPrefabName = string.Empty;
                defaults.displayInformation = (DisplayInformation)math.clamp(
                    (int)defaults.displayInformation,
                    (int)DisplayInformation.CUSTOM_1,
                    (int)DisplayInformation.CUSTOM_7);
                defaults.pylonCount = (byte)math.clamp(defaults.pylonCount == 0 ? 1 : defaults.pylonCount, 1, 2);
                defaults.pylonSpacing = math.clamp(defaults.pylonSpacing <= 0f ? 0.25f : defaults.pylonSpacing, 0.05f, 3f);
                defaults.pylonHeight = math.clamp(defaults.pylonHeight <= 0f ? 2f : defaults.pylonHeight, 0.25f, 10f);
                if (!Enum.IsDefined(typeof(PylonMaterial), defaults.pylonMaterial))
                {
                    defaults.pylonMaterial = PylonMaterial.Metal;
                }
                if (!Enum.IsDefined(typeof(PylonFormat), defaults.pylonFormat))
                {
                    defaults.pylonFormat = PylonFormat.Cylinder;
                }

                defaults.positionOffset = float3.zero;
                defaults.rotationOffset = float3.zero;
                return defaults;
            }

            public void Serialize<TWriter>(TWriter writer) where TWriter : IWriter
            {
                writer.Write(CURRENT_VERSION);
                writer.Write(useCustomAsset);
                if (useCustomAsset)
                {
                    writer.Write(customPrefabType ?? string.Empty);
                    writer.Write(customPrefabName ?? string.Empty);
                }
                else
                {
                    writer.Write((int)displayInformation);
                    writer.Write(numericCustomParam1);
                    writer.Write(numericCustomParam2);
                    writer.Write(pylonCount);
                    writer.Write(pylonSpacing);
                    writer.Write((byte)pylonMaterial);
                    writer.Write((byte)pylonFormat);
                    writer.Write(pylonHeight);
                }

                WriteFloat3(writer, positionOffset);
                WriteFloat3(writer, rotationOffset);
            }

            public void Deserialize<TReader>(TReader reader) where TReader : IReader
            {
                uint version = reader.CheckVersionK45(CURRENT_VERSION, GetType());
                if (version >= 1)
                {
                    reader.Read(out useCustomAsset);
                    if (useCustomAsset)
                    {
                        reader.Read(out customPrefabType);
                        reader.Read(out customPrefabName);
                        customPrefabType ??= string.Empty;
                        customPrefabName ??= string.Empty;
                    }
                    else
                    {
                        customPrefabType = string.Empty;
                        customPrefabName = string.Empty;
                        reader.Read(out int display);
                        displayInformation = (DisplayInformation)display;
                        reader.Read(out numericCustomParam1);
                        reader.Read(out numericCustomParam2);
                        reader.Read(out pylonCount);
                        reader.Read(out pylonSpacing);
                        reader.Read(out byte materialByte);
                        reader.Read(out byte formatByte);
                        reader.Read(out pylonHeight);
                        pylonMaterial = (PylonMaterial)materialByte;
                        pylonFormat = (PylonFormat)formatByte;
                    }
                }
                else
                {
                    useCustomAsset = false;
                    customPrefabType = string.Empty;
                    customPrefabName = string.Empty;
                    reader.Read(out int display);
                    displayInformation = (DisplayInformation)display;
                    reader.Read(out numericCustomParam1);
                    reader.Read(out numericCustomParam2);
                    reader.Read(out pylonCount);
                    reader.Read(out pylonSpacing);
                    reader.Read(out byte materialByte);
                    reader.Read(out byte formatByte);
                    reader.Read(out pylonHeight);
                    pylonMaterial = (PylonMaterial)materialByte;
                    pylonFormat = (PylonFormat)formatByte;
                }

                positionOffset = ReadFloat3(reader);
                rotationOffset = ReadFloat3(reader);
            }

            public readonly UIData ToUI() => new()
            {
                useCustomAsset = useCustomAsset,
                customPrefabType = customPrefabType ?? string.Empty,
                customPrefabName = customPrefabName ?? string.Empty,
                displayInformation = (int)displayInformation,
                numericCustomParam1 = numericCustomParam1,
                numericCustomParam2 = numericCustomParam2,
                pylonCount = pylonCount,
                pylonSpacing = pylonSpacing,
                pylonMaterial = (int)pylonMaterial,
                pylonFormat = (int)pylonFormat,
                pylonHeight = pylonHeight,
                positionOffset = Float3ToUi(positionOffset),
                rotationOffset = Float3ToUi(rotationOffset)
            };

            public static KindDefaults FromUI(UIData ui) => Normalize(new()
            {
                useCustomAsset = ui.useCustomAsset,
                customPrefabType = ui.customPrefabType ?? string.Empty,
                customPrefabName = ui.customPrefabName ?? string.Empty,
                displayInformation = (DisplayInformation)ui.displayInformation,
                numericCustomParam1 = ui.numericCustomParam1,
                numericCustomParam2 = ui.numericCustomParam2,
                pylonCount = (byte)ui.pylonCount,
                pylonSpacing = ui.pylonSpacing,
                pylonMaterial = (PylonMaterial)ui.pylonMaterial,
                pylonFormat = (PylonFormat)ui.pylonFormat,
                pylonHeight = ui.pylonHeight,
                positionOffset = Float3FromUi(ui.positionOffset),
                rotationOffset = Float3FromUi(ui.rotationOffset)
            });

            private static void WriteFloat3<TWriter>(TWriter writer, float3 v) where TWriter : IWriter
            {
                writer.Write(v.x);
                writer.Write(v.y);
                writer.Write(v.z);
            }

            private static float3 ReadFloat3<TReader>(TReader reader) where TReader : IReader
            {
                reader.Read(out float x);
                reader.Read(out float y);
                reader.Read(out float z);
                return new float3(x, y, z);
            }

            private static float[] Float3ToUi(float3 v) => new[] { v.x, v.y, v.z };

            private static float3 Float3FromUi(float[] v)
            {
                if (v == null || v.Length < 3)
                {
                    return float3.zero;
                }

                return new float3(v[0], v[1], v[2]);
            }

            public struct UIData
            {
                public bool useCustomAsset;
                public string customPrefabType;
                public string customPrefabName;
                public int displayInformation;
                public int numericCustomParam1;
                public int numericCustomParam2;
                public int pylonCount;
                public float pylonSpacing;
                public int pylonMaterial;
                public int pylonFormat;
                public float pylonHeight;
                public float[] positionOffset;
                public float[] rotationOffset;
            }
        }
    }
}