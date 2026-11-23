using Unity.Entities;

namespace BelzontAdr
{
    /// <summary>
    /// Per-edge cached house-number extents for street-plate / address-range formulae.
    /// Built via <see cref="AdrEdgeAddressRangeSystem"/> using <c>BuildingUtils.GetAddress</c> (ADR-patched).
    /// </summary>
    public struct AdrEdgeNodeInformation : IComponentData
    {
        public int minNumber;
        public int maxNumber;
        public Colossal.Hash128 VersionIdentifier;
    }
}
