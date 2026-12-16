namespace bHaptics.VRChatAvatar
{
    /// The names of the OSC contract, which the bHaptics Players read. None of them may change here.
    internal static class Contract
    {
        internal const string Prefix = "bOSC/"; // every haptic channel, whatever its schema
        internal const string V2 = Prefix + "v2/"; // the schema this package writes, on every platform
        internal const string V2m = Prefix + "v2m/"; // the discontinued Quest schema, which never uploads

        /// The device segments, as a regex alternation.
        internal const string Segments = "Head|VestFront|VestBack|Forearm[LR]|Hand[LR]|Glove[LR]|Foot[LR]";

        // Older schemas' prefixes, which the Players must not see next to this one.
        internal static readonly string[] LegacyPrefixes = { "bOSC_v1_", "bHapticsOSC_" };
    }
}
