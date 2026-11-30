namespace BelzontAdr
{
    /// <summary>Tunable detector constants (RefsLibrary docs 17 + 26).</summary>
    public static class AdrTrafficSignDetectorTunables
    {
        // Curve (doc 17)
        public const float SampleStepMeters = 15f;
        public const float MinCurveLengthMeters = 25f;
        // A-1 … A-5 (CONTRAN / MBST Vol. II — doc 17)
        public const float RadiusNoSignMinMeters = 450f;
        public const float RadiusGentleMaxMeters = 120f;
        public const float RadiusA1MaxMeters = 60f;
        /// <summary>Former 15° — 30% so mild bends still sign (A-1/A-2 more likely).</summary>
        public const float AlphaIgnoreDeg = 4f;
        /// <summary>Former 45° — 30% of prior A-1 mid-radius min.</summary>
        public const float AlphaA1MinDeg = 20f;
        /// <summary>Former 30° — 30% of prior A-1 short-radius min.</summary>
        public const float AlphaA1MinAtShortRadiusDeg = 20f;
        /// <summary>Former 30° — 30% of prior A-2 mid-band min.</summary>
        public const float AlphaA2MidBandMinDeg = 30f;
        /// <summary>Upper α for long-radius A-2 (unchanged); A-1 mid still uses <see cref="AlphaA1MinDeg"/>.</summary>
        public const float AlphaA2LongRadiusMaxDeg = 90f;
        /// <summary>Max straight tangent between curves to keep one <c>CurveChain</c> group.</summary>
        public const float CurveChainTangentMaxMeters = 140f;
        /// <summary>Optional winding-chain supplemental when chain exceeds this length (doc 17).</summary>
        public const float WindingChainSupplementalMinMeters = 500f;
        public const float KappaCurveEnterRadPerMeter = 1f / 450f;
        public const float KappaCurveExitRadPerMeter = 1f / 600f;

        // Doc 26 — junction / profile
        /// <summary>Case 2 — leg treated as collinear with through axis when <c>|α| &gt; 180° −</c> this (see doc 26 implementation).</summary>
        public const float Case2StraightAlignmentDeg = 15f;
        public const float StraightPairToleranceDeg = 10f;
        public const float Perp90ToleranceDeg = 10f;
        public const float StaggeredJunctionMaxMeters = 120f;
        public const float GradeSteepPercent = 12.5f;
        public const float GradeChainGapMeters = 200f;
        public const int LaneDropMin = 1;
        public const int ElevationBridgeMin = 6;
        public const float DeadEndAdvisoryMeters = 400f;
        public const float BridgeAdvisoryMeters = 50f;
        public const float StopAheadAdvisoryMeters = 300f;
        public const float CrosswalkAdvisoryMeters = 100f;
        public const float SlopeAdvisoryMeters = 50f;
        /// <summary>Case 5 — A-16 / A-39 / A-40 approach distance.</summary>
        public const float MixedCrossingAdvisoryMeters = 75f;
        public const int ComplexJunctionMinLegs = 3;

        public const float AngleCrossToleranceDeg = StraightPairToleranceDeg;
        public const float AngleMergeMaxDeg = 45f;
    }
}