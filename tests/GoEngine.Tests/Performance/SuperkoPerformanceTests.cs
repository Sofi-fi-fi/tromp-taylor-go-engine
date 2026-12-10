using GoEngine.Core;
using GoEngine.Tests.Shared;
using GoEngine.Tests.Support;
using Xunit;
using Xunit.Abstractions;

namespace GoEngine.Tests.Performance;

// Design §6 "Superko on a long game": the whole Play through the public contract, after 100 and 1000 positions.
[Collection(Measurement.Collection)]
[Trait(TestCategory.Name, TestCategory.Performance)]
public class SuperkoPerformanceTests(ITestOutputHelper output)
{
    private const int Size = 19;

    [Fact]
    public void Core_PlayTime_DoesNotGrowWithGameLength()
    {
        List<Point?> game = PerformanceInputs.Game(Size, 2000);

        Measured[] measured = Measurement.Measure(NextPlay(game, 100), NextPlay(game, 1000));

        Measurement.AssertRatioAtMost(output, "superko t(1000)/t(100)", measured[1], measured[0], 2);
    }

    // The history holds the start position and one per accepted play (a pass adds none). The timed move is the first
    // point in row-major order that is legal and captures nothing, so both lengths time a plain move.
    private static Benchmark NextPlay(List<Point?> game, int positions)
    {
        IGoEngine engine = new GoGameFactory().NewGame(RuleSet.Create(Size));
        int plays = game.Where(move => move is not null).Take(positions - 1).Count();
        Assert.Equal(positions - 1, plays);
        foreach (Point? move in game.TakeWhile(_ => plays > 0))
        {
            PerformanceInputs.Apply(engine, move);
            plays -= move is null ? 0 : 1;
        }

        Point next = PerformanceInputs.Points(Size).First(p => IsPlainMove(engine, p));

        // Each repetition after the first undoes the previous one untimed, so the history length stays the same.
        bool played = false;
        return Measurement.Operation(
            () =>
            {
                if (played)
                {
                    Assert.True(engine.Undo());
                }

                played = true;
                return engine;
            },
            e => e.Play(next));
    }

    private static bool IsPlainMove(IGoEngine engine, Point point)
    {
        MoveResult result = engine.Play(point);
        if (!result.IsOk)
        {
            return false;
        }

        engine.Undo();
        return result.Captured == 0 && result.SelfCaptured == 0;
    }
}
