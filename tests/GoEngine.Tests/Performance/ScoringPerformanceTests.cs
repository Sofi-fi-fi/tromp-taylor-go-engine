using GoEngine.Core;
using GoEngine.Tests.Shared;
using GoEngine.Tests.Support;
using Xunit;
using Xunit.Abstractions;

namespace GoEngine.Tests.Performance;

// Design §6 "Scoring": Score on loaded positions of three shapes, N = 9, 13, 19.
[Collection(Measurement.Collection)]
[Trait(TestCategory.Name, TestCategory.Performance)]
public class ScoringPerformanceTests(ITestOutputHelper output)
{
    public enum Shape
    {
        // One region of the whole board.
        Empty,

        // Black left half, White right half; one empty corner each as the chains' liberty.
        Filled,

        // Single-point regions at every (even, even) point; the stones between them form two lattices.
        SmallRegions,
    }

    [Theory]
    [InlineData(Shape.Empty)]
    [InlineData(Shape.Filled)]
    [InlineData(Shape.SmallRegions)]
    public void Core_ScoreTime_GrowsAtMostQuadratically(Shape shape)
    {
        Measured[] measured = Measurement.Measure(Score(shape, 9), Score(shape, 13), Score(shape, 19));

        Measurement.AssertRatioAtMost(output, $"score {shape} t(13)/t(9)", measured[1], measured[0], 6);
        Measurement.AssertRatioAtMost(output, $"score {shape} t(19)/t(9)", measured[2], measured[0], 6);
    }

    private static Benchmark Score(Shape shape, int size)
    {
        IGoEngine engine = new GoGameFactory().Load(RuleSet.Create(size), PerformanceInputs.Position(size, Coloring(shape, size)));
        return Measurement.Operation(() => engine.Score());
    }

    private static Func<Point, PointState> Coloring(Shape shape, int size)
    {
        PointState Half(Point p) => p.X < size / 2 ? PointState.Black : PointState.White;
        return shape switch
        {
            Shape.Empty => _ => PointState.Empty,
            Shape.Filled => p => p == new Point(0, 0) || p == new Point(size - 1, size - 1) ? PointState.Empty : Half(p),
            _ => p => p.X % 2 == 0 && p.Y % 2 == 0 ? PointState.Empty : Half(p),
        };
    }
}
