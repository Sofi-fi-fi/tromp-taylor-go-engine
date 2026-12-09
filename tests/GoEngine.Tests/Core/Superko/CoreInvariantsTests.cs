using GoEngine.Core;
using Xunit;

namespace GoEngine.Tests.Core.Superko;

public class CoreInvariantsTests
{
    [Fact]
    public void GameAfterCapture_HasNoViolations()
    {
        (GoGame game, List<PointState[]> colorings) = AfterCapture();

        Assert.Empty(CoreInvariants.Validate(CoreInvariants.Capture(game), colorings));
    }

    [Fact]
    public void CorruptedHash_IsReported()
    {
        (GoGame game, List<PointState[]> colorings) = AfterCapture();
        CoreState state = CoreInvariants.Capture(game);

        IReadOnlyList<string> violations = CoreInvariants.Validate(state with { Hash = state.Hash ^ 1 }, colorings);

        Assert.Contains(violations, v => v.StartsWith("Hash ", StringComparison.Ordinal));
    }

    [Fact]
    public void MissingHistoryEntry_IsReported()
    {
        (GoGame game, List<PointState[]> colorings) = AfterCapture();
        CoreState state = CoreInvariants.Capture(game);

        IReadOnlyList<string> violations = CoreInvariants.Validate(state with { History = [.. state.History.Skip(1)] }, colorings);

        Assert.Contains(violations, v => v.StartsWith("History lacks", StringComparison.Ordinal));
    }

    [Fact]
    public void UnexpectedHistoryEntry_IsReported()
    {
        (GoGame game, List<PointState[]> colorings) = AfterCapture();

        IReadOnlyList<string> violations = CoreInvariants.Validate(CoreInvariants.Capture(game), colorings.Skip(1));

        Assert.Contains(violations, v => v.StartsWith("History has unexpected", StringComparison.Ordinal));
    }

    [Fact]
    public void EntryUnderWrongHash_IsReported()
    {
        (GoGame game, List<PointState[]> colorings) = AfterCapture();
        CoreState state = CoreInvariants.Capture(game);
        (ulong hash, PointState[] coloring) = state.History[0];

        IReadOnlyList<string> violations = CoreInvariants.Validate(
            state with { History = [(hash ^ 1, coloring), .. state.History.Skip(1)] }, colorings);

        Assert.Contains(violations, v => v.Contains("under hash", StringComparison.Ordinal));
    }

    // Empty 3x3 board, then Black captures White's corner stone: four plays, the last one capturing.
    private static (GoGame Game, List<PointState[]> Colorings) AfterCapture()
    {
        GoGame game = new(RuleSet.CreateForTests(3), new PositionSnapshot(3, new PointState[9], Color.Black, 0, 0, 0));
        List<PointState[]> colorings = [Coloring(game)];
        foreach (Point p in new Point[] { new(1, 0), new(0, 0), new(2, 2) })
        {
            Assert.True(game.Play(p).IsOk);
            colorings.Add(Coloring(game));
        }

        Assert.Equal(MoveResult.Success(1), game.Play(new Point(0, 1), Color.Black));
        colorings.Add(Coloring(game));
        return (game, colorings);
    }

    private static PointState[] Coloring(GoGame game)
    {
        return [.. Enumerable.Range(0, game.Tracker.Board.PointCount).Select(i => game.Tracker.Board[i])];
    }
}
