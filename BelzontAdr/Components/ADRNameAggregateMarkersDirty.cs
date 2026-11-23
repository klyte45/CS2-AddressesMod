using Unity.Entities;

namespace BelzontAdr
{
    /// <summary>
    /// Tag on an <see cref="ADRNameAggregate"/> requesting marker reconcile (MK-08 will fan out more sources).
    /// </summary>
    public struct ADRNameAggregateMarkersDirty : IComponentData { }
}