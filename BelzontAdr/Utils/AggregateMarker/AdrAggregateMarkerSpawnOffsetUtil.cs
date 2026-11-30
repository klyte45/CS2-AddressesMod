using Belzont.Utils;
using Unity.Mathematics;

namespace BelzontAdr.Utils.AggregateMarker
{
    /// <summary>
    /// Applies custom-asset spawn offsets on top of generator slot pose (local to slot facing).
    /// </summary>
    public static class AdrAggregateMarkerSpawnOffsetUtil
    {
        public static void Apply(
            float3 baseWorldPosition,
            quaternion baseRotation,
            float3 positionOffset,
            float3 rotationOffsetDegrees,
            out float3 worldPosition,
            out quaternion rotation)
        {
            rotation = baseRotation;
            if (math.any(rotationOffsetDegrees != float3.zero))
            {
                quaternion offsetRot = KMathUtils.UnityEulerToQuaternion(rotationOffsetDegrees);
                rotation = math.mul(baseRotation, offsetRot);
            }

            worldPosition = baseWorldPosition;
            if (math.any(positionOffset != float3.zero))
            {
                worldPosition += math.rotate(baseRotation, positionOffset);
            }
        }
    }
}