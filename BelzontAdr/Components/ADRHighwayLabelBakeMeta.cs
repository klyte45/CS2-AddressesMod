using Colossal.Mathematics;
using Unity.Entities;

namespace BelzontAdr
{
    /// <summary>
    /// Dual TMP bake for ADR highway world labels: directed glyphs occupy
    /// <c>[0, DirectionlessVertexStart)</c>; directionless glyphs occupy the rest of
    /// <see cref="Game.Net.LabelVertex"/>. Placement picks a range per edge (two-way → directionless).
    /// </summary>
    public struct ADRHighwayLabelBakeMeta : IComponentData
    {
        public int DirectionlessVertexStart;
        public Bounds2 DirectionlessExtents;
        public bool HasDirectionlessVariant;
    }
}
