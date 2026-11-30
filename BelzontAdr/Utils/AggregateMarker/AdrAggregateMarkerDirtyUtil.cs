using BelzontAdr;
using Colossal.Entities;
using Unity.Entities;

namespace BelzontAdr.Utils.AggregateMarker
{
  /// <summary>
  /// MK-08 will call from membership, highway writes, rules, and geometry updates.
  /// </summary>
  public static class AdrAggregateMarkerDirtyUtil
  {
    public static void MarkMarkersDirty(EntityManager entityManager, Entity aggregate)
    {
      if (aggregate == Entity.Null
          || !entityManager.Exists(aggregate)
          || !entityManager.HasComponent<ADRNameAggregate>(aggregate))
      {
        return;
      }

      if (!entityManager.HasComponent<ADRNameAggregateMarkersDirty>(aggregate))
      {
        entityManager.AddComponent<ADRNameAggregateMarkersDirty>(aggregate);
      }
    }
  }
}