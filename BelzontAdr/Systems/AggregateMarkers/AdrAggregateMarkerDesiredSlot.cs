using Unity.Entities;
using Unity.Mathematics;

namespace BelzontAdr
{
  /// <summary>
  /// One generated marker instance the reconciler should ensure exists (matched by <see cref="slot"/>).
  /// </summary>
  public struct AdrAggregateMarkerDesiredSlot
  {
    public AdrAggregateMarkerSlot slot;
    public Entity edge;
    public float curvePos;
    public float3 worldPosition;
    public quaternion rotation;
    /// <summary>WarningSign pipeline: placed sign → condition start (meters along chain). Zero for other kinds.</summary>
    public float warningDistanceToConditionMeters;
    /// <summary>WarningSign pipeline: placed sign → condition end. Zero for other kinds.</summary>
    public float warningDistanceToConditionEndMeters;
    /// <summary>WarningSign reconcile stamp (doc 21).</summary>
    public TrafficSignAnchorKind warningAnchorKind;
  }
}