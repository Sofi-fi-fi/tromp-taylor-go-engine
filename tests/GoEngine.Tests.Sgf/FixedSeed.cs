using System.Globalization;
using FsCheck.Xunit;

namespace GoEngine.Tests.Sgf;

// The seed GoEngine.Tests uses (SeededPropertyAttribute), repeated here because that attribute is
// internal to GoEngine.Tests and this project must not reference it. FSCHECK_MAX_TEST is read the same way,
// so mutation runs can lower the case count; FSCHECK_SEED is not: these properties always run with this seed.
internal static class FixedSeed
{
    public const ulong Seed = 20261127;

    // SplitMix gamma; must be odd.
    public const ulong Gamma = 1442695040888963407;

    public const string Replay = "(20261127,1442695040888963407)";

    public const int DefaultMaxTest = 100;

    public const string MaxTestVariable = "FSCHECK_MAX_TEST";

    public static int MaxTest => ParseMaxTest(Environment.GetEnvironmentVariable(MaxTestVariable));

    // An unparsable value throws instead of falling back, so a typo cannot silently run the default count.
    public static int ParseMaxTest(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return DefaultMaxTest;
        }

        if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int maxTest) && maxTest > 0)
        {
            return maxTest;
        }

        throw new InvalidOperationException($"{MaxTestVariable} must be a positive integer, got '{value}'.");
    }
}

// Attribute arguments must be constants, so the environment is read in the constructor; FsCheck.Xunit reads
// Replay and MaxTest from the attribute instance.
internal sealed class FixedSeedPropertyAttribute : PropertyAttribute
{
    public FixedSeedPropertyAttribute()
    {
        Replay = FixedSeed.Replay;
        MaxTest = FixedSeed.MaxTest;
    }
}
