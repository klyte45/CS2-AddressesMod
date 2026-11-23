using Belzont.Utils;
using Colossal.Serialization.Entities;
using Unity.Entities;

namespace BelzontAdr
{
    /// <summary>
    /// Marks a generated marker entity as owned by an ADR name-aggregate (not a player-placed RoadMark).
    /// Markers still carry game <see cref="Game.Objects.Attached"/> for WE sibling formulas;
    /// <c>AttachPositionSystem</c> excludes this component via <see cref="AdrAttachPositionOverrides"/>.
    /// Edge/curve are duplicated here for ADR-owned resolve.
    /// </summary>
    public struct ADRNameAggregateOwnedMarker : IComponentData, IQueryTypeParameter, ISerializable
    {
        private const uint CURRENT_VERSION = 0;

        public Entity m_Aggregate;
        public AdrAggregateMarkerKind kind;
        public AdrAggregateMarkerSlot slot;
        /// <summary>Member net edge this marker is posed against (mirrors Attached.m_Parent for ADR).</summary>
        public Entity m_Edge;
        /// <summary>Curve t on <see cref="m_Edge"/> (mirrors Attached.m_CurvePosition for ADR).</summary>
        public float m_CurvePosition;

        public void Serialize<TWriter>(TWriter writer) where TWriter : IWriter
        {
            writer.Write(CURRENT_VERSION);
            writer.Write(m_Aggregate);
            writer.Write((byte)kind);
            slot.Serialize(writer);
            writer.Write(m_Edge);
            writer.Write(m_CurvePosition);
        }

        public void Deserialize<TReader>(TReader reader) where TReader : IReader
        {
            reader.CheckVersionK45(CURRENT_VERSION, GetType());
            reader.Read(out m_Aggregate);
            reader.Read(out byte kindByte);
            kind = (AdrAggregateMarkerKind)kindByte;
            slot.Deserialize(reader);
            reader.Read(out m_Edge);
            reader.Read(out m_CurvePosition);
        }
    }
}
