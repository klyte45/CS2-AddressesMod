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

namespace BelzontAdr
{
    /// <summary>
    /// City-save host for per-<see cref="AdrAggregateMarkerKind"/> spawn defaults:
    /// either WE + pole bag (mod layout) or a custom placeable PrefabID.
    /// </summary>
    public partial class AdrAggregateMarkerKindSettingsSystem : GameSystemBase, IBelzontBindable, IDefaultSerializable
    {
        private const string PREFIX = "aggregateMarkerKind.";
        private const uint CURRENT_VERSION = 1;
        private const int SearchDefaultLimit = 20;

        private readonly Dictionary<AdrAggregateMarkerKind, KindDefaults> m_defaults = new();
        private bool m_dirty;

        private PrefabSystem m_prefabSystem;
        private ImageSystem m_imageSystem;
        private NameSystem m_nameSystem;
        private EntityQuery m_placeablePrefabsQuery;

        public bool IsDirty => m_dirty;

        public void ClearDirty() => m_dirty = false;

        public void MarkDirty() => m_dirty = true;

        public KindDefaults GetDefaults(AdrAggregateMarkerKind kind)
        {
            if (!m_defaults.TryGetValue(kind, out var defaults))
            {
                defaults = KindDefaults.CreateDefault(kind);
                m_defaults[kind] = defaults;
            }
            return KindDefaults.Normalize(defaults);
        }

        public void SetDefaults(AdrAggregateMarkerKind kind, KindDefaults defaults)
        {
            m_defaults[kind] = KindDefaults.Normalize(defaults);
            m_dirty = true;
        }

        public KindDefaults GetMileageDefaults() => GetDefaults(AdrAggregateMarkerKind.Mileage);

        public void SetMileageDefaults(KindDefaults defaults) => SetDefaults(AdrAggregateMarkerKind.Mileage, defaults);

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
        }

        public void SetupCallBinder(Action<string, Delegate> callBinder)
        {
            callBinder($"{PREFIX}getMileageDefaults", GetMileageDefaultsUi);
            callBinder($"{PREFIX}setMileageDefaults", SetMileageDefaultsUi);
            callBinder($"{PREFIX}searchPlaceablePrefabs", SearchPlaceablePrefabsUi);
            callBinder($"{PREFIX}resolvePlaceablePrefab", ResolvePlaceablePrefabUi);
        }

        public void SetupEventBinder(Action<string, Delegate> eventBinder) { }

        public void SetupCaller(Action<string, object[]> eventCaller) { }

        protected override void OnUpdate() { }

        private KindDefaults.UIData GetMileageDefaultsUi() => GetMileageDefaults().ToUI();

        private void SetMileageDefaultsUi(KindDefaults.UIData ui)
        {
            SetMileageDefaults(KindDefaults.FromUI(ui));
        }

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

        #region Serialization

        public void Serialize<W>(W writer) where W : IWriter
        {
            writer.Write(CURRENT_VERSION);
            writer.Write(m_defaults.Count);
            foreach (var kvp in m_defaults)
            {
                writer.Write((byte)kvp.Key);
                KindDefaults.Normalize(kvp.Value).Serialize(writer);
            }
        }

        public void Deserialize<R>(R reader) where R : IReader
        {
            reader.CheckVersionK45(CURRENT_VERSION, GetType());
            m_defaults.Clear();
            reader.Read(out int count);
            for (int i = 0; i < count; i++)
            {
                reader.Read(out byte kindByte);
                var defaults = KindDefaults.CreateDefault((AdrAggregateMarkerKind)kindByte);
                defaults.Deserialize(reader);
                m_defaults[(AdrAggregateMarkerKind)kindByte] = KindDefaults.Normalize(defaults);
            }

            EnsureMileageEntry();
            m_dirty = false;
        }

        public void SetDefaults(Context context)
        {
            m_defaults.Clear();
            EnsureMileageEntry();
            m_dirty = false;
        }

        private void EnsureMileageEntry()
        {
            if (!m_defaults.ContainsKey(AdrAggregateMarkerKind.Mileage))
            {
                m_defaults[AdrAggregateMarkerKind.Mileage] = KindDefaults.CreateDefault(AdrAggregateMarkerKind.Mileage);
            }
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

            public static KindDefaults CreateDefault(AdrAggregateMarkerKind kind) => Normalize(new()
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
