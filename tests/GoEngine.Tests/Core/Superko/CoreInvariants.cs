using GoEngine.Core;
using GoEngine.Tests.Core.Chains;
using Xunit;

namespace GoEngine.Tests.Core.Superko;

// Core's hidden state at one moment: what CoreInvariants validates. A record, so a test can corrupt one part.
internal sealed record CoreState(
    ChainTrackerState Tracker,
    ulong Hash,
    ZobristTable Keys,
    IReadOnlyList<(ulong Hash, PointState[] Coloring)> History);

// A9: internal invariants of a GoGame. The chain tracker is consistent, the incremental hash equals the hash from
// scratch, and the superko history holds exactly the colorings the caller observed: the starting position's and
// that of every accepted Play still in effect (not undone), each under its own hash.
internal static class CoreInvariants
{
    public static void Check(GoGame game, IEnumerable<PointState[]> expectedColorings)
    {
        IReadOnlyList<string> violations = Validate(Capture(game), expectedColorings);
        Assert.True(violations.Count == 0, string.Join("; ", violations));
    }

    public static CoreState Capture(GoGame game)
    {
        return new CoreState(
            game.Tracker.CaptureState(),
            game.Tracker.Hash,
            game.Keys,
            [.. game.History.Entries.Select(e => (e.Hash, (PointState[])[.. e.Coloring]))]);
    }

    public static IReadOnlyList<string> Validate(CoreState state, IEnumerable<PointState[]> expectedColorings)
    {
        List<string> violations = [.. ChainTrackerChecker.Validate(state.Tracker)];

        ulong fromScratch = TestKeys.FromScratch(state.Keys, state.Tracker.Points);
        if (state.Hash != fromScratch)
        {
            violations.Add($"Hash {state.Hash:X16}, from scratch {fromScratch:X16}.");
        }

        foreach ((ulong hash, PointState[] coloring) in state.History)
        {
            ulong expected = TestKeys.FromScratch(state.Keys, coloring);
            if (hash != expected)
            {
                violations.Add($"History holds {Format(coloring)} under hash {hash:X16}, its hash is {expected:X16}.");
            }
        }

        // As multisets: a coloring may legally occur twice only by a bug, and that duplicate must show too.
        List<string> remaining = [.. state.History.Select(e => Format(e.Coloring))];
        foreach (PointState[] coloring in expectedColorings)
        {
            if (!remaining.Remove(Format(coloring)))
            {
                violations.Add($"History lacks {Format(coloring)}.");
            }
        }

        violations.AddRange(remaining.Select(extra => $"History has unexpected {extra}."));
        return violations;
    }

    private static string Format(PointState[] coloring)
    {
        return string.Concat(coloring.Select(p => p switch
        {
            PointState.Black => 'X',
            PointState.White => 'O',
            _ => '.',
        }));
    }
}
