namespace BelzontAdr
{
    /// <summary>
    /// Generator kind for aggregate-owned markers. v1 implements <see cref="Mileage"/> only.
    /// </summary>
    public enum AdrAggregateMarkerKind : byte
    {
        Mileage = 0,
        /// <summary>Reserved for a later epic.</summary>
        Exit = 1,
    }

    /// <summary>
    /// Lateral placement role for a generated marker slot (stable id component).
    /// </summary>
    public enum AdrAggregateMarkerLateralRole : byte
    {
        Left = 0,
        Right = 1,
        MedianLeft = 2,
        MedianRight = 3,
    }

    /// <summary>
    /// Per-aggregate interval display/generation unit override. UI v1 always FollowGame.
    /// </summary>
    public enum AdrMileageIntervalUnitOverride : byte
    {
        FollowGame = 0,
        ForceKm = 1,
        ForceMi = 2,
    }
}
