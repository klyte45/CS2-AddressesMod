using Unity.Entities;

namespace BelzontAdr
{
    /// <summary>
    /// Parallel to <see cref="Game.Net.LabelPosition"/>: when true, fill uses the directionless
    /// highway label glyph range (two-way target segment).
    /// </summary>
    [InternalBufferCapacity(0)]
    public struct ADRLabelOmitDirection : IBufferElementData
    {
        public bool Omit;

        public ADRLabelOmitDirection(bool omit) => Omit = omit;
    }
}
