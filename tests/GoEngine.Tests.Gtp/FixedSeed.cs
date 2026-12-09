namespace GoEngine.Tests.Gtp;

// The seed GoEngine.Tests uses (SeededPropertyAttribute), repeated here because that attribute is
// internal to GoEngine.Tests and this project must not reference it. Unlike that attribute,
// FSCHECK_SEED and FSCHECK_MAX_TEST are not read: Gtp properties always run with this seed.
internal static class FixedSeed
{
    public const ulong Seed = 20261127;

    // SplitMix gamma; must be odd.
    public const ulong Gamma = 1442695040888963407;

    public const string Replay = "(20261127,1442695040888963407)";
}
