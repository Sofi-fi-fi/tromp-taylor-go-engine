namespace GoEngine.Tests.Support;

// Values of the "Category" trait: [Trait(TestCategory.Name, TestCategory.Heavy)]. The fast suite
// (CI, Stryker) runs with --filter "Category!=Performance&Category!=Exhaustive&Category!=Heavy".
internal static class TestCategory
{
    public const string Name = "Category";

    // Too slow for every mutant: 100 000 fuzzed SGF inputs (SgfFuzzTests in GoEngine.Tests.Sgf), random games on
    // boards up to 19x19 against the Reference, every move sequence one turn longer than in the fast suite, every 3x3
    // coloring after one pass, the Reference's symmetry property, and 100 games of Monte Carlo against a random player.
    public const string Heavy = "Heavy";

    // On demand, too long for any regular run: 4x4 colorings against the Reference, an even sample of 20 000 unless
    // EXHAUSTIVE_4X4_LIMIT=all runs every one, and the Benson oracle on a fixed-seed sample of 20 000 4x4 colorings.
    public const string Exhaustive = "Exhaustive";

    // Timing thresholds: noisy under load, so run alone and never under Stryker.
    public const string Performance = "Performance";
}
