namespace GoEngine.Tests.Support;

// Values of the "Category" trait: [Trait(TestCategory.Name, TestCategory.Heavy)]. The fast suite
// (CI, Stryker) runs with --filter "Category!=Performance&Category!=Exhaustive&Category!=Heavy".
internal static class TestCategory
{
    public const string Name = "Category";

    // Too slow for every mutant: random games on boards up to 19x19 against the Reference, every move sequence
    // one step deeper than the fast suite, every 3x3 coloring after one pass, and the Reference's metamorphic games.
    public const string Heavy = "Heavy";

    // On demand, too long for any regular run: every 4x4 coloring against the Reference (EXHAUSTIVE_4X4_LIMIT
    // runs a spread sample instead), and the Benson oracle on a fixed-seed sample of 4x4 colorings.
    public const string Exhaustive = "Exhaustive";

    // Timing thresholds: noisy under load, so run alone and never under Stryker.
    public const string Performance = "Performance";
}
