using Unity.Entities;

namespace BelzontAdr
{
    /// <summary>
    /// Number-range / mileage card payload for Road Grouping VUIO.
    /// <see cref="label"/> is the display text (house range or locale-formatted "km 0,5" / "mi 0.5").
    /// Chain-meter fields (<c>-1</c> = unset) are authoring inputs; <see cref="label"/> is already locale- and unit-formatted.
    /// </summary>
    public struct AdrRoadGroupingSegmentCard
    {
        public const float ChainMetersUnset = -1f;

        public Entity edge;
        public int sortKey;
        public int numberLow;
        public int numberHigh;
        public string label;
        /// <summary>Chain distance at anchor for half-km/mi mileage cards; <see cref="ChainMetersUnset"/> for segment rows.</summary>
        public float chainMeters;
        /// <summary>Chain distance at segment start (curve 0) for segment-range cards.</summary>
        public float chainMetersLow;
        /// <summary>Chain distance at segment end (curve 1).</summary>
        public float chainMetersHigh;
        public float midX;
        public float midY;
        public float midZ;
        public float viewportX;
        public float viewportY;
        public bool visible;
    }
}
