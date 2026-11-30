using Belzont.Utils;
using Colossal.Serialization.Entities;
using Unity.Entities;

namespace BelzontAdr
{
    /// <summary>
    /// MBST / traffic-sign semantics on generated warning-sign markers (not on <see cref="ADRHighwayMarkerData"/>).
    /// </summary>
    public struct ADRTrafficSignMarkerData : IComponentData, ISerializable
    {
        private const uint CURRENT_VERSION = 0;

        public TrafficSignGroup group;
        public MbstWarningSignCode signCode;
        public float distanceToConditionMeters;
        public float distanceToConditionEndMeters;
        public TrafficSignAnchorKind anchorKind;
        public Entity conditionAnchor;
        public byte detectorRevision;
        public byte reserved0;
        public byte reserved1;
        public byte reserved2;

        public static ADRTrafficSignMarkerData CreateDefault() => new()
        {
            group = TrafficSignGroup.None,
            signCode = MbstWarningSignCode.None,
            anchorKind = TrafficSignAnchorKind.ChainMeter,
            conditionAnchor = Entity.Null,
        };

        public readonly float ConditionExtentMeters
            => System.Math.Max(0f, distanceToConditionEndMeters - distanceToConditionMeters);

        public void Serialize<TWriter>(TWriter writer) where TWriter : IWriter
        {
            writer.Write(CURRENT_VERSION);
            writer.Write((byte)group);
            writer.Write((int)signCode);
            writer.Write(distanceToConditionMeters);
            writer.Write(distanceToConditionEndMeters);
            writer.Write((byte)anchorKind);
            writer.Write(conditionAnchor);
            writer.Write(detectorRevision);
            writer.Write(reserved0);
            writer.Write(reserved1);
            writer.Write(reserved2);
        }

        public void Deserialize<TReader>(TReader reader) where TReader : IReader
        {
            reader.CheckVersionK45(CURRENT_VERSION, GetType());
            reader.Read(out byte groupByte);
            group = (TrafficSignGroup)groupByte;
            reader.Read(out int code);
            signCode = (MbstWarningSignCode)code;
            reader.Read(out distanceToConditionMeters);
            reader.Read(out distanceToConditionEndMeters);
            reader.Read(out byte anchorByte);
            anchorKind = (TrafficSignAnchorKind)anchorByte;
            reader.Read(out conditionAnchor);
            reader.Read(out detectorRevision);
            reader.Read(out reserved0);
            reader.Read(out reserved1);
            reader.Read(out reserved2);
        }
    }
}