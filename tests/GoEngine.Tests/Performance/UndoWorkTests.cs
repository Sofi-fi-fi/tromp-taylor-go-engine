using GoEngine.Core;
using Xunit;

namespace GoEngine.Tests.Performance;

// Fast suite, no timing: journal entries are counted, so an undo whose work grows with the game (replaying it from the
// start) fails here deterministically, which the GTP time ratio shows only with noise.
public class UndoWorkTests
{
    [Fact]
    public void Undo_RevertsOnlyWhatTheMoveWrote_EarlyAndLateInALongGame()
    {
        List<Point?> game = PerformanceInputs.Game(9, 1000);
        Assert.Equal(1000, game.Count);
        GoGame engine = (GoGame)new GoGameFactory().NewGame(RuleSet.Create(9));
        Dictionary<int, (int Written, long Reverted)> work = [];

        for (int number = 1; number <= game.Count; number++)
        {
            Point? move = game[number - 1];
            if (number is not (10 or 1000))
            {
                PerformanceInputs.Apply(engine, move);
                continue;
            }

            Assert.NotNull(move);
            int before = engine.Journal.Mark();
            PerformanceInputs.Apply(engine, move);
            int written = engine.Journal.Mark() - before;
            long rolledBack = engine.Journal.RolledBack;
            Assert.True(engine.Undo());
            work[number] = (written, engine.Journal.RolledBack - rolledBack);

            // Played again, so the game continues as generated.
            PerformanceInputs.Apply(engine, move);
        }

        Assert.All(work.Values, w => Assert.True(w.Written > 0));
        Assert.Equal(work[10].Written, work[10].Reverted);
        Assert.Equal(work[1000].Written, work[1000].Reverted);
    }
}
