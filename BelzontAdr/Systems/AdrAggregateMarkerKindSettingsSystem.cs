using Belzont.Interfaces;
using Belzont.Utils;
using Colossal.Serialization.Entities;
using Game;
using System;
using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;
using static BelzontAdr.ADRHighwayMarkerData;

namespace BelzontAdr
{
    /// <summary>
    /// City-save host for per-<see cref="AdrAggregateMarkerKind"/> WE + pole defaults
    /// (full <see cref="ADRHighwayMarkerData"/> visual bag). Prefab for spawn is hard-coded
    /// to K45_ADR_HighwayMarker (not stored here).
    /// </summary>
    public partial class AdrAggregateMarkerKindSettingsSystem : GameSystemBase, IBelzontBindable, IDefaultSerializable
    {
        private const string PREFIX = "aggregateMarkerKind.";
        private const uint CURRENT_VERSION = 0;

        private readonly Dictionary<AdrAggregateMarkerKind, KindDefaults> m_defaults = new();
        private bool m_dirty;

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

        public void SetupCallBinder(Action<string, Delegate> callBinder)
        {
            callBinder($"{PREFIX}getMileageDefaults", GetMileageDefaultsUi);
            callBinder($"{PREFIX}setMileageDefaults", SetMileageDefaultsUi);
        }

        public void SetupEventBinder(Action<string, Delegate> eventBinder) { }

        public void SetupCaller(Action<string, object[]> eventCaller) { }

        protected override void OnUpdate() { }

        private KindDefaults.UIData GetMileageDefaultsUi() => GetMileageDefaults().ToUI();

        private void SetMileageDefaultsUi(KindDefaults.UIData ui)
        {
            SetMileageDefaults(KindDefaults.FromUI(ui));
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

        public struct KindDefaults : ISerializable
        {
            private const uint CURRENT_VERSION = 0;

            public DisplayInformation displayInformation;
            public int numericCustomParam1;
            public int numericCustomParam2;

            public byte pylonCount;
            public float pylonSpacing;
            public PylonMaterial pylonMaterial;
            public PylonFormat pylonFormat;
            public float pylonHeight;

            public static KindDefaults CreateDefault(AdrAggregateMarkerKind kind) => Normalize(new()
            {
                // Mileage v1: CUSTOM_1 as a sensible default layout slot.
                displayInformation = DisplayInformation.CUSTOM_1,
                numericCustomParam1 = 0,
                numericCustomParam2 = 0,
                pylonCount = 1,
                pylonSpacing = 0.25f,
                pylonMaterial = PylonMaterial.Metal,
                pylonFormat = PylonFormat.Cylinder,
                pylonHeight = 2f
            });

            public static KindDefaults Normalize(KindDefaults defaults)
            {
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
                writer.Write((int)displayInformation);
                writer.Write(numericCustomParam1);
                writer.Write(numericCustomParam2);
                writer.Write(pylonCount);
                writer.Write(pylonSpacing);
                writer.Write((byte)pylonMaterial);
                writer.Write((byte)pylonFormat);
                writer.Write(pylonHeight);
            }

            public void Deserialize<TReader>(TReader reader) where TReader : IReader
            {
                reader.CheckVersionK45(CURRENT_VERSION, GetType());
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

            public readonly UIData ToUI() => new()
            {
                displayInformation = (int)displayInformation,
                numericCustomParam1 = numericCustomParam1,
                numericCustomParam2 = numericCustomParam2,
                pylonCount = pylonCount,
                pylonSpacing = pylonSpacing,
                pylonMaterial = (int)pylonMaterial,
                pylonFormat = (int)pylonFormat,
                pylonHeight = pylonHeight
            };

            public static KindDefaults FromUI(UIData ui) => Normalize(new()
            {
                displayInformation = (DisplayInformation)ui.displayInformation,
                numericCustomParam1 = ui.numericCustomParam1,
                numericCustomParam2 = ui.numericCustomParam2,
                pylonCount = (byte)ui.pylonCount,
                pylonSpacing = ui.pylonSpacing,
                pylonMaterial = (PylonMaterial)ui.pylonMaterial,
                pylonFormat = (PylonFormat)ui.pylonFormat,
                pylonHeight = ui.pylonHeight
            });

            public struct UIData
            {
                public int displayInformation;
                public int numericCustomParam1;
                public int numericCustomParam2;
                public int pylonCount;
                public float pylonSpacing;
                public int pylonMaterial;
                public int pylonFormat;
                public float pylonHeight;
            }
        }
    }
}
