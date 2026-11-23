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
  }
}