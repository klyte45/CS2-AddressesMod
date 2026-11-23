using Belzont.Utils;
using Colossal.Serialization.Entities;
using Unity.Entities;

namespace BelzontAdr
{
    /// <summary>
    /// Authored marker generation rules on an <see cref="ADRNameAggregate"/>.
    /// Always present with defaults (opt-in mileage; no hide behavior in v1).
    /// </summary>
    public struct ADRNameAggregateMarkerRules : IComponentData, IQueryTypeParameter, ISerializable
    {
        private const uint CURRENT_VERSION = 0;

        public bool mileageEnabled;
        /// <summary>Internal interval storage in meters (default 1000).</summary>
        public int mileageIntervalMeters;
        public AdrMileageIntervalUnitOverride mileageIntervalUnitOverride;

        public static ADRNameAggregateMarkerRules CreateDefault() => new()
        {
            mileageEnabled = false,
            mileageIntervalMeters = 1000,
            mileageIntervalUnitOverride = AdrMileageIntervalUnitOverride.FollowGame
        };

        public void Serialize<TWriter>(TWriter writer) where TWriter : IWriter
        {
            writer.Write(CURRENT_VERSION);
            writer.Write(mileageEnabled);
            writer.Write(mileageIntervalMeters);
            writer.Write((byte)mileageIntervalUnitOverride);
        }

        public void Deserialize<TReader>(TReader reader) where TReader : IReader
        {
            reader.CheckVersionK45(CURRENT_VERSION, GetType());
            reader.Read(out mileageEnabled);
            reader.Read(out mileageIntervalMeters);
            reader.Read(out byte unitByte);
            mileageIntervalUnitOverride = (AdrMileageIntervalUnitOverride)unitByte;
        }
    }
}
