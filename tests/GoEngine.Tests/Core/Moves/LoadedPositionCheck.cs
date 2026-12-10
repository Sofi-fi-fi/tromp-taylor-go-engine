using GoEngine.Core;
using GoEngine.Tests.Support;
using Xunit;

namespace GoEngine.Tests.Core.Moves;

// Core against the Reference on one loaded position: both load it or both refuse it; a loaded one is scored, then
// each color plays every point and passes, each move compared (result, snapshot, every chain and liberty set)
// and undone when accepted, so the next move starts from the loaded position.
internal static class LoadedPositionCheck
{
    // False when both engines refuse the position. observe sees the Reference's result of every move.
    public static bool Compare(
        IGoEngineFactory reference,
        IGoEngineFactory core,
        RuleSet rules,
        PositionSnapshot position,
        Action<MoveResult>? observe = null)
    {
        IGoEngine? expected = TryLoad(reference, rules, position);
        IGoEngine? actual = TryLoad(core, rules, position);

        // Catches: a Core load that accepts a chain without liberties, or rejects a legal coloring.
        Assert.True((expected is null) == (actual is null), $"Load differs on {Diagram.Format(position)}.");
        if (expected is null || actual is null)
        {
            return false;
        }

        ScoreResult expectedScore = expected.Score();
        ScoreResult actualScore = actual.Score();
        Assert.True(expectedScore == actualScore, $"Score on {Diagram.Format(position)}: Reference {expectedScore}, Core {actualScore}.");

        Point[] points = [.. Enumerable.Range(0, position.Size * position.Size).Select(i => new Point(i % position.Size, i / position.Size))];
        foreach (Color color in new[] { Color.Black, Color.White })
        {
            foreach (Point p in points)
            {
                CompareMove(expected, actual, points, e => e.Play(p, color), $"Play{p} {color} on {Diagram.Format(position)}", observe);
            }

            CompareMove(expected, actual, points, e => e.Pass(color), $"Pass {color} on {Diagram.Format(position)}", observe);
        }

        return true;
    }

    private static void CompareMove(
        IGoEngine expected,
        IGoEngine actual,
        Point[] points,
        Func<IGoEngine, MoveResult> move,
        string what,
        Action<MoveResult>? observe)
    {
        MoveResult expectedResult = move(expected);
        MoveResult actualResult = move(actual);
        Assert.True(expectedResult == actualResult, $"{what}: Reference {expectedResult}, Core {actualResult}.");
        observe?.Invoke(expectedResult);

        PositionSnapshot expectedSnapshot = expected.Snapshot();
        PositionSnapshot actualSnapshot = actual.Snapshot();
        Assert.True(expectedSnapshot == actualSnapshot, $"{what}: Reference\n{expectedSnapshot}\nCore\n{actualSnapshot}");
        foreach (Point p in points)
        {
            Assert.True(expected.GetChain(p).SetEquals(actual.GetChain(p)), $"{what}: GetChain{p} differs.");
            Assert.True(expected.GetLiberties(p).SetEquals(actual.GetLiberties(p)), $"{what}: GetLiberties{p} differs.");
        }

        if (expectedResult.IsOk)
        {
            Assert.True(expected.Undo() && actual.Undo(), $"{what}: Undo failed.");
        }
    }

    private static IGoEngine? TryLoad(IGoEngineFactory factory, RuleSet rules, PositionSnapshot position)
    {
        try
        {
            return factory.Load(rules, position);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
