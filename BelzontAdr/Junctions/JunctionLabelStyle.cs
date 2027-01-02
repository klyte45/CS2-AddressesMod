using System;

namespace BelzontAdr
{
    // Distances in metres. Compress the district scale curve and both ends
    // of its far transition so overview shots stay legible.
    internal static class JunctionLabelStyle
    {
        internal const float Size = 0.70f;
        internal const float ScaleLimit = 2100f * Size;
        internal const float FadeStart = 6000f * Size;
        internal const float FadeEnd = 6500f * Size;

        internal static float Opacity(float distance)
        {
            // Clear the street-level view before the minimum glyph size
            // starts to dominate the screen.
            float near = (distance - 100f * Size) / (100f * Size);
            float far = (FadeEnd - distance) / (FadeEnd - FadeStart);
            float t = Math.Max(0f, Math.Min(1f, Math.Min(near, far)));
            return t * t * (3f - 2f * t);
        }
    }
}
