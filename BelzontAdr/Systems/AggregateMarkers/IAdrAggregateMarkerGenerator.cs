using System.Collections.Generic;
using Unity.Entities;

namespace BelzontAdr
{
  public interface IAdrAggregateMarkerGenerator
  {
    AdrAggregateMarkerKind Kind { get; }

    void CollectDesiredSlots(
      EntityManager entityManager,
      Entity aggregate,
      List<AdrAggregateMarkerDesiredSlot> output);
  }
}