using System.Globalization;
using FsCheck.Xunit;

namespace GoEngine.Tests.Support;

// An FsCheck property with a fixed seed, so every run (and every Stryker mutant) sees the same
// inputs and a failure reproduces; FSCHECK_SEED overrides the seed and FSCHECK_MAX_TEST sets the number of cases.
// Mechanism, checked for FsCheck.Xunit 3.6.0: attribute arguments must be constants and cannot
// read the environment, but PropertyAttribute is not sealed and the runner reads Replay and
// MaxTest from the attribute instance, so a subclass sets them in its constructor. Replay is
// "(seed,gamma)" or "(seed,gamma,size)"; a named argument such as MaxTest = 20 still overrides the constructor.
internal sealed class SeededPropertyAttribute : PropertyAttribute
{
    public const ulong Seed = 20261127;

    // SplitMix gamma; must be odd.
    public const ulong Gamma = 1442695040888963407;

    public const int DefaultMaxTest = 100;

    public const string MaxTestVariable = "FSCHECK_MAX_TEST";

    public const string SeedVariable = "FSCHECK_SEED";

    public static readonly Func<string, string?> ProcessEnvironment = Environment.GetEnvironmentVariable;

    public SeededPropertyAttribute()
        : this(ProcessEnvironment)
    {
    }

    // Seam: tests pass their own settings source, because the process environment is shared by
    // parallel tests and cannot be changed safely from one of them.
    public SeededPropertyAttribute(Func<string, string?> read)
    {
        Read = read;
        // CI and Stryker keep the fixed seed so every run sees the same inputs; FSCHECK_SEED lets an on-demand
        // run explore other inputs (staff report §8), and a failure found that way becomes a fixed regression test.
        Replay = FormatReplay(SeedFromEnvironment(read));
        MaxTest = MaxTestFromEnvironment(read);
    }

    // The settings source this instance read from; kept so a test can check that the default
    // constructor uses the real environment and not some other reader.
    internal Func<string, string?> Read { get; }

    public static (ulong Seed, ulong Gamma, int? Size) SeedFromEnvironment(Func<string, string?> read)
    {
        return ParseSeed(read(SeedVariable));
    }

    // FsCheck's Replay format: "seed,gamma" or "seed,gamma,size", in at most one pair of parentheses
    // (as FsCheck prints it on a failure). Numbers parse as FsCheck.Xunit 3.6.0 parses them
    // (PropertyConfig.parseReplay: UInt64.Parse for seed and gamma, Convert.ToInt32(UInt32.Parse) for
    // size, so a size is 0..Int32.MaxValue). Stricter than FsCheck, so a typo fails here: nested or
    // unbalanced parentheses, a fourth number (FsCheck ignores it) and an even gamma (FsCheck rejects
    // it only once a property runs) are invalid.
    public static (ulong Seed, ulong Gamma, int? Size) ParseSeed(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return (Seed, Gamma, null);
        }

        string body = value.Trim();
        if (body.StartsWith('(') && body.EndsWith(')'))
        {
            body = body[1..^1];
        }

        string[] parts = body.Split(',');
        if (!body.Contains('(') && !body.Contains(')')
            && parts.Length is 2 or 3
            && ulong.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out ulong seed)
            && ulong.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out ulong gamma)
            && gamma % 2 == 1)
        {
            if (parts.Length == 2)
            {
                return (seed, gamma, null);
            }

            if (uint.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out uint size)
                && size <= int.MaxValue)
            {
                return (seed, gamma, (int)size);
            }
        }

        throw new InvalidOperationException(
            $"{SeedVariable} must be \"seed,gamma\" or \"seed,gamma,size\" with an odd gamma, got '{value}'.");
    }

    public static string FormatReplay((ulong Seed, ulong Gamma, int? Size) replay)
    {
        return replay.Size is int size
            ? string.Create(CultureInfo.InvariantCulture, $"({replay.Seed},{replay.Gamma},{size})")
            : string.Create(CultureInfo.InvariantCulture, $"({replay.Seed},{replay.Gamma})");
    }

    public static int MaxTestFromEnvironment(Func<string, string?> read)
    {
        return ParseMaxTest(read(MaxTestVariable));
    }

    // Separate from the environment read, so tests can check it without changing process-wide
    // state. An unparsable value throws instead of falling back, so a typo cannot silently run
    // the default number of cases.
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
