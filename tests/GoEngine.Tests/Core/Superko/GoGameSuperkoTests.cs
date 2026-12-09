using GoEngine.Core;
using GoEngine.Tests.Support;
using Xunit;

namespace GoEngine.Tests.Core.Superko;

// Superko through Core's hidden state: tracker, hash, history and journal.
public class GoGameSuperkoTests
{
    private static readonly Point KoCapture = new(2, 1);
    private static readonly Point KoRetake = new(1, 1);

    // As SuperkoContractTests.KoBeforeWhiteStone: White plays (1,1), Black captures it at (2,1).
    private static readonly string[] KoBeforeWhiteStone =
    [
        ".XO..",
        "X..O.",
        ".XO..",
        ".....",
        ".....",
    ];

    // Catches: a Superko branch that returns before the rollback, leaving the capture's writes and history entry.
    [Fact]
    public void SuperkoRejection_ChangesNothing()
    {
        GoGame game = AfterKoCapture();
        Hidden before = Capture(game);

        Assert.Equal(MoveResult.Rejected(MoveStatus.Superko), game.Play(KoRetake, Color.White));

        AssertSame(before, Capture(game));
    }

    // Rule 7: the stone is removed again, which recreates the coloring before the move.
    [Fact]
    public void SingleStoneSuicide_WithSuicideAllowed_IsSuperkoAndChangesNothing()
    {
        PositionSnapshot position = Diagram.Parse(
            ".O...",
            "O....",
            ".....",
            ".....",
            ".....");
        GoGame game = new(RuleSet.CreateForTests(5, allowSuicide: true), position);
        Hidden before = Capture(game);

        Assert.Equal(MoveResult.Rejected(MoveStatus.Superko), game.Play(new Point(0, 0), Color.Black));

        AssertSame(before, Capture(game));
    }

    // A pass does not change the coloring, which the history already holds; its undo removes nothing either.
    [Fact]
    public void PassAfterCaptureAndItsUndo_DoNotChangeHistory()
    {
        GoGame game = AfterKoCapture();
        string[] before = History(game);

        Assert.Equal(MoveResult.Success(0), game.Pass());
        Assert.Equal(before, History(game));

        Assert.True(game.Undo());
        Assert.Equal(before, History(game));
    }

    private static GoGame AfterKoCapture()
    {
        GoGame game = new(RuleSet.CreateForTests(5), Diagram.Parse(KoBeforeWhiteStone, toMove: Color.White));
        Assert.Equal(MoveResult.Success(0), game.Play(KoRetake));
        Assert.Equal(MoveResult.Success(1), game.Play(KoCapture));
        return game;
    }

    private static Hidden Capture(GoGame game)
    {
        return new Hidden(game.Tracker.CaptureState(), game.Tracker.Hash, History(game), game.Journal.Mark());
    }

    private static string[] History(GoGame game)
    {
        return [.. game.History.Entries.Select(e => $"{e.Hash:X16} {string.Join(",", e.Coloring)}")];
    }

    private static void AssertSame(Hidden before, Hidden after)
    {
        Assert.Equal(before.Tracker, after.Tracker);
        Assert.Equal(before.Hash, after.Hash);
        Assert.Equal(before.History, after.History);
        Assert.Equal(before.JournalLength, after.JournalLength);
    }

    private sealed record Hidden(ChainTrackerState Tracker, ulong Hash, string[] History, int JournalLength);
}
