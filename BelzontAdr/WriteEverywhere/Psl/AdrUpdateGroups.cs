namespace BelzontAdr.Psl
{
    public static class AdrUpdateGroups
    {
        public const ushort Namespace = 0xF450;

        public const uint RoadMarkerParams = 0xF4500101u;
        public const uint HighwayRouteNaming = 0xF4500201u;
        /// <summary>ADRNameAggregated links / member buffer order / fork topology.</summary>
        public const uint AdrNameAggregateMembership = 0xF4500301u;
        public const uint TrafficSignMarkerMetadata = 0xF4500401u;

        // WE overridable / systemwide builtins referenced by Addresses formulae (not registered here).
        public const uint BuildingAddress = 0x00001201u;
        public const uint GameLocale = 0x00000201u;
        public const uint WeFormatCulture = 0x00000202u;
        public const uint RoadNodeExtraData = 0x00001401u;
        public const uint RoadAggregation = 0x00001402u;
        public const uint AttachedParentNet = 0x00001403u;
        public const uint EntityDisplayName = 0x00001501u;

        public static string HexKey(uint id) => "0x" + id.ToString("X8");
    }
}
