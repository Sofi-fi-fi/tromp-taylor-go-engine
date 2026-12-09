namespace GoEngine.Core;

// One run of BensonAnalyzer: the pass-alive stones plus the sizes a work bound is stated in. Examinations
// counts one per chain checked for vital regions and one per region checked for removed neighbours.
internal sealed record BensonAnalysis(
    IReadOnlySet<Point> Stones,
    int Chains,
    int Regions,
    int Iterations,
    int Examinations);
