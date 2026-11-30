using Belzont.Utils;
using Colossal.Serialization.Entities;
using Unity.Entities;
using Unity.Mathematics;

namespace BelzontAdr
{
    /// <summary>
    /// Authored marker generation rules on an <see cref="ADRNameAggregate"/>.
    /// Always present with defaults (opt-in mileage; no hide behavior in v1).
    /// MBST warning-sign preset bindings: <see cref="ADRNameAggregateWarningSignBinding"/> buffer on the same entity (no master enable flag).
    /// </summary>
    public struct ADRNameAggregateMarkerRules : IComponentData, IQueryTypeParameter, ISerializable
    {
        private const uint CURRENT_VERSION = 2;

        public bool mileageEnabled;
        /// <summary>Internal interval storage in meters (default 1000).</summary>
        public int mileageIntervalMeters;
        public AdrMileageIntervalUnitOverride mileageIntervalUnitOverride;

        public bool roadEntranceEnabled;
        public Colossal.Hash128 mileageModelId;
        public Colossal.Hash128 roadEntranceModelId;

        public static ADRNameAggregateMarkerRules CreateDefault() => new()
        {
            mileageEnabled = false,
            mileageIntervalMeters = 1000,
            mileageIntervalUnitOverride = AdrMileageIntervalUnitOverride.FollowGame,
            roadEntranceEnabled = false,
            mileageModelId = default,
            roadEntranceModelId = default,
        };

        public void Serialize<TWriter>(TWriter writer) where TWriter : IWriter
        {
            writer.Write(CURRENT_VERSION);
            writer.Write(mileageEnabled);
            writer.Write(mileageIntervalMeters);
            writer.Write((byte)mileageIntervalUnitOverride);
            writer.Write(roadEntranceEnabled);
            writer.Write(mileageModelId);
            writer.Write(roadEntranceModelId);
        }

        public void Deserialize<TReader>(TReader reader) where TReader : IReader
        {
            uint version = reader.CheckVersionK45(CURRENT_VERSION, GetType());
            reader.Read(out mileageEnabled);
            reader.Read(out mileageIntervalMeters);
            reader.Read(out byte unitByte);
            mileageIntervalUnitOverride = (AdrMileageIntervalUnitOverride)unitByte;
            if (version >= 2)
            {
                reader.Read(out roadEntranceEnabled);
                reader.Read(out mileageModelId);
                reader.Read(out roadEntranceModelId);
                return;
            }

            reader.Read(out roadEntranceEnabled);
            reader.Read(out byte roadEntranceModelSlot);

            mileageModelId = AdrAggregateMarkerKindSettingsSystem.MigratedMileagePresetId;
            if (AdrAggregateMarkerKindSettingsSystem.MigratedRoadEntrancePresetIds != null
                && AdrAggregateMarkerKindSettingsSystem.MigratedRoadEntrancePresetIds.Length > 0)
            {
                int index = math.clamp(roadEntranceModelSlot, 0, AdrAggregateMarkerKindSettingsSystem.MigratedRoadEntrancePresetIds.Length - 1);
                roadEntranceModelId = AdrAggregateMarkerKindSettingsSystem.MigratedRoadEntrancePresetIds[index];
            }
            else
            {
                roadEntranceModelId = default;
            }
        }
    }
}