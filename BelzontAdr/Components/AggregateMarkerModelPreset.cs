using Belzont.Utils;
using Colossal.Serialization.Entities;
using System;
using static BelzontAdr.AdrAggregateMarkerKindSettingsSystem;

namespace BelzontAdr
{
  /// <summary>
  /// Named city-wide model preset for one <see cref="AdrAggregateMarkerKind"/> catalog entry.
  /// </summary>
    public struct AggregateMarkerModelPreset : ISerializable
    {
        private const uint CURRENT_VERSION = 0;
        public const int MaxDisplayNameLength = 30;
        public const int MaxPresetsPerKind = 20;

        public Colossal.Hash128 id;
        public string displayName;
        public KindDefaults defaults;

        public void Serialize<TWriter>(TWriter writer) where TWriter : IWriter
        {
            writer.Write(CURRENT_VERSION);
            writer.Write(id);
            writer.Write(ClampDisplayName(displayName));
            KindDefaults.Normalize(defaults).Serialize(writer);
        }

        public void Deserialize<TReader>(TReader reader) where TReader : IReader
        {
            reader.CheckVersionK45(CURRENT_VERSION, GetType());
            reader.Read(out id);
            reader.Read(out displayName);
            displayName = ClampDisplayName(displayName);
            defaults = KindDefaults.CreateFactorySeed();
            defaults.Deserialize(reader);
            defaults = KindDefaults.Normalize(defaults);
        }

        public static string ClampDisplayName(string name)
        {
            string trimmed = (name ?? string.Empty).Trim();
            if (trimmed.Length <= MaxDisplayNameLength)
            {
                return trimmed;
            }

            return trimmed.Substring(0, MaxDisplayNameLength);
        }

        public readonly PresetSummaryUi ToSummaryUi(string formattedDisplayName = null) => new()
        {
            id = id.ToString(),
            displayName = displayName ?? string.Empty,
            formattedDisplayName = formattedDisplayName,
        };

        public readonly PresetUi ToUi() => new()
        {
            id = id.ToString(),
            displayName = displayName ?? string.Empty,
            defaults = defaults.ToUI(),
        };

        public struct PresetSummaryUi
        {
            public string id;
            public string displayName;
            public string formattedDisplayName;
        }

        public struct PresetUi
        {
            public string id;
            public string displayName;
            public KindDefaults.UIData defaults;
        }
    }
}