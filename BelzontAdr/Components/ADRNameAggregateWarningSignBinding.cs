using Belzont.Utils;
using Colossal.Serialization.Entities;
using Unity.Entities;

namespace BelzontAdr
{
    /// <summary>
    /// Per-highway MBST code → preset binding. <see cref="presetId"/> == default means disabled.
    /// Sibling buffer on <see cref="ADRNameAggregate"/> with <see cref="ADRNameAggregateMarkerRules"/>.
    /// </summary>
    [InternalBufferCapacity(0)]
    public struct ADRNameAggregateWarningSignBinding : IBufferElementData, ISerializable
    {
        private const uint CURRENT_VERSION = 0;

        public int signCode;
        public Colossal.Hash128 presetId;

        public readonly bool IsEnabled => presetId != default;

        public ADRNameAggregateWarningSignBinding(int signCode, Colossal.Hash128 presetId)
        {
            this.signCode = signCode;
            this.presetId = presetId;
        }

        public void Serialize<TWriter>(TWriter writer) where TWriter : IWriter
        {
            writer.Write(CURRENT_VERSION);
            writer.Write(signCode);
            writer.Write(presetId);
        }

        public void Deserialize<TReader>(TReader reader) where TReader : IReader
        {
            reader.CheckVersionK45(CURRENT_VERSION, GetType());
            reader.Read(out signCode);
            reader.Read(out presetId);
        }
    }
}