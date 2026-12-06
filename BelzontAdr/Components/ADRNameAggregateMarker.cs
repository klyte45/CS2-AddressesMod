using Belzont.Utils;
using Colossal.Serialization.Entities;
using System;
using Unity.Entities;

namespace BelzontAdr
{
    /// <summary>
    /// Sibling buffer on an ADR name-aggregate listing generated (aggregate-owned) marker entities.
    /// Stable <see cref="slot"/> survives entity recreate across reconcile.
    /// </summary>
    [InternalBufferCapacity(0)]
    public struct ADRNameAggregateMarker : IBufferElementData, IEquatable<ADRNameAggregateMarker>, ISerializable
    {
        private const uint CURRENT_VERSION = 0;

        public Entity m_Marker;
        public AdrAggregateMarkerKind kind;
        /// <summary>Packed stable id: kind + target chain meters + lateral role.</summary>
        public AdrAggregateMarkerSlot slot;

        public ADRNameAggregateMarker(Entity marker, AdrAggregateMarkerKind kind, AdrAggregateMarkerSlot slot)
        {
            m_Marker = marker;
            this.kind = kind;
            this.slot = slot;
        }

        public void Serialize<TWriter>(TWriter writer) where TWriter : IWriter
        {
            writer.Write(CURRENT_VERSION);
            writer.Write(m_Marker);
            writer.Write((byte)kind);
            slot.Serialize(writer);
        }

        public void Deserialize<TReader>(TReader reader) where TReader : IReader
        {
            reader.CheckVersionK45(CURRENT_VERSION, GetType());
            reader.Read(out m_Marker);
            reader.Read(out byte kindByte);
            kind = (AdrAggregateMarkerKind)kindByte;
            slot.Deserialize(reader);
        }

        public readonly bool Equals(ADRNameAggregateMarker other) => m_Marker.Equals(other.m_Marker);

        public override readonly int GetHashCode() => m_Marker.GetHashCode();
    }

    /// <summary>
    /// Stable slot key for generated markers (not entity ids).
    /// </summary>
    public struct AdrAggregateMarkerSlot : IEquatable<AdrAggregateMarkerSlot>, ISerializable
    {
        private const uint CURRENT_VERSION = 3;

        /// <summary>When equal to <see cref="targetChainMeters"/>, condition extent is a point.</summary>
        public const int NoConditionEndSentinel = int.MinValue;

        public AdrAggregateMarkerKind kind;
        public int targetChainMeters;
        public AdrAggregateMarkerLateralRole lateralRole;
        /// <summary>Road entrance: attachment node. Mileage: <see cref="Entity.Null"/>.</summary>
        public Entity junctionNode;
        /// <summary>Warning sign: <see cref="MbstWarningSignCode"/> int. Other kinds: 0.</summary>
        public int signCode;
        /// <summary>Warning sign: chain meter at condition end; <see cref="NoConditionEndSentinel"/> = same as start.</summary>
        public int conditionEndChainMeter;
        /// <summary>
        /// Mileage: oriented chain start edge (disambiguates identical meters across disconnected chains).
        /// Other kinds: <see cref="Entity.Null"/>.
        /// </summary>
        public Entity chainAnchor;

        public AdrAggregateMarkerSlot(
            AdrAggregateMarkerKind kind,
            int targetChainMeters,
            AdrAggregateMarkerLateralRole lateralRole,
            Entity junctionNode = default,
            int signCode = 0,
            int conditionEndChainMeter = NoConditionEndSentinel,
            Entity chainAnchor = default)
        {
            this.kind = kind;
            this.targetChainMeters = targetChainMeters;
            this.lateralRole = lateralRole;
            this.junctionNode = junctionNode;
            this.signCode = signCode;
            this.conditionEndChainMeter = conditionEndChainMeter;
            this.chainAnchor = chainAnchor;
        }

        public void Serialize<TWriter>(TWriter writer) where TWriter : IWriter
        {
            writer.Write(CURRENT_VERSION);
            writer.Write((byte)kind);
            writer.Write(targetChainMeters);
            writer.Write((byte)lateralRole);
            writer.Write(junctionNode);
            writer.Write(signCode);
            writer.Write(conditionEndChainMeter);
            writer.Write(chainAnchor);
        }

        public void Deserialize<TReader>(TReader reader) where TReader : IReader
        {
            uint version = reader.CheckVersionK45(CURRENT_VERSION, GetType());
            reader.Read(out byte kindByte);
            kind = (AdrAggregateMarkerKind)kindByte;
            reader.Read(out targetChainMeters);
            reader.Read(out byte roleByte);
            lateralRole = (AdrAggregateMarkerLateralRole)roleByte;
            if (version >= 1)
            {
                reader.Read(out junctionNode);
            }
            else
            {
                junctionNode = Entity.Null;
            }

            if (version >= 2)
            {
                reader.Read(out signCode);
                reader.Read(out conditionEndChainMeter);
            }
            else
            {
                signCode = 0;
                conditionEndChainMeter = NoConditionEndSentinel;
            }

            if (version >= 3)
            {
                reader.Read(out chainAnchor);
            }
            else
            {
                chainAnchor = Entity.Null;
            }
        }

        public readonly bool Equals(AdrAggregateMarkerSlot other)
        {
            if (kind != other.kind
                || targetChainMeters != other.targetChainMeters
                || lateralRole != other.lateralRole
                || junctionNode != other.junctionNode)
            {
                return false;
            }

            if (kind == AdrAggregateMarkerKind.Mileage && chainAnchor != other.chainAnchor)
            {
                return false;
            }

            if (kind != AdrAggregateMarkerKind.WarningSign)
            {
                return true;
            }

            return signCode == other.signCode && conditionEndChainMeter == other.conditionEndChainMeter;
        }

        public override readonly int GetHashCode()
        {
            unchecked
            {
                int hash = (int)kind;
                hash = (hash * 397) ^ targetChainMeters;
                hash = (hash * 397) ^ (int)lateralRole;
                hash = (hash * 397) ^ junctionNode.GetHashCode();
                if (kind == AdrAggregateMarkerKind.Mileage)
                {
                    hash = (hash * 397) ^ chainAnchor.GetHashCode();
                }

                if (kind == AdrAggregateMarkerKind.WarningSign)
                {
                    hash = (hash * 397) ^ signCode;
                    hash = (hash * 397) ^ conditionEndChainMeter;
                }

                return hash;
            }
        }
    }
}
