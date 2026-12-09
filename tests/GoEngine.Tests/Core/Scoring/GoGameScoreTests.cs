using GoEngine.Core;
using GoEngine.Tests.Support;
using Xunit;

namespace GoEngine.Tests.Core.Scoring;

public class GoGameScoreTests
{
    // Catches: a scorer that marks visits on the board or a journaled array, which Undo would then roll back.
    [Fact]
    public void Score_ChangesNoHiddenState()
    {
        GoGame game = new(
            RuleSet.CreateForTests(5),
            Diagram.Parse(
                "X.O..",
                "X.O..",
                "X.O..",
                "X.O..",
                "X.O.."));
        Assert.Equal(MoveResult.Success(0), game.Play(new Point(1, 2)));
        Assert.Equal(MoveResult.Success(0), game.Pass());
        Hidden before = Capture(game);

        Assert.Equal(new ScoreResult(6, 15, 4, 7.5m), game.Score());
        Assert.Equal(new ScoreResult(6, 15, 4, 7.5m), game.Score());

        Hidden after = Capture(game);
        Assert.Equal(before.Snapshot, after.Snapshot);
        Assert.Equal(before.Tracker, after.Tracker);
        Assert.Equal(before.Hash, after.Hash);
        Assert.Equal(before.History, after.History);
        Assert.Equal(before.JournalLength, after.JournalLength);
    }

    private static Hidden Capture(GoGame game)
    {
        return new Hidden(
            game.Snapshot(),
            game.Tracker.CaptureState(),
            game.Tracker.Hash,
            [.. game.History.Entries.Select(e => $"{e.Hash:X16} {string.Join(",", e.Coloring)}")],
            game.Journal.Mark());
    }

    private sealed record Hidden(PositionSnapshot Snapshot, ChainTrackerState Tracker, ulong Hash, string[] History, int JournalLength);
}
