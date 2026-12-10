using GoEngine.Core;
using GoEngine.Tests.Shared;
using GoEngine.Tests.Support;
using Xunit;
using Xunit.Abstractions;

namespace GoEngine.Tests.Performance;

// Design §6 "Large chains and captures": only the capturing move is timed. The position is loaded once and every
// repetition after the first undoes the previous capture untimed: a Load per repetition took over a minute per test.
[Collection(Measurement.Collection)]
[Trait(TestCategory.Name, TestCategory.Performance)]
public class CapturePerformanceTests(ITestOutputHelper output)
{
    public enum Shape
    {
        // Black fills the board except the corner White captures on: the largest possible captured chain.
        AlmostWholeBoard,

        // Two interlocking combs, each about half the board: the captured chain borders a chain of the same order,
        // so work per removed stone on the neighbouring chain becomes quadratic.
        Combs,
    }

    [Theory]
    [InlineData(Shape.AlmostWholeBoard)]
    [InlineData(Shape.Combs)]
    public void Core_CaptureTime_GrowsAtMostQuadratically(Shape shape)
    {
        Measured[] measured = Measurement.Measure(Capture(shape, 9), Capture(shape, 19));

        Measurement.AssertRatioAtMost(output, $"capture {shape} t(19)/t(9)", measured[1], measured[0], 6);
    }

    private static Benchmark Capture(Shape shape, int size)
    {
        RuleSet rules = RuleSet.Create(size);
        PositionSnapshot position = PerformanceInputs.Position(size, Coloring(shape, size), Color.White);
        IGoEngine engine = new GoGameFactory().Load(rules, position);
        Point corner = new(0, 0);
        int black = PerformanceInputs.Points(size).Count(p => position[p] == PointState.Black);
        Assert.Equal(black, engine.Play(corner).Captured);

        // The check above played the capture, so every repetition starts by undoing it.
        return Measurement.Operation(
            () =>
            {
                Assert.True(engine.Undo());
                return engine;
            },
            e => e.Play(corner));
    }

    // The corner is Black's only liberty. Combs: Black owns column 0 and the even rows, White column size-1 and the
    // odd rows; White's liberty is an odd-row point on the right edge (size is odd), which touches only White.
    private static Func<Point, PointState> Coloring(Shape shape, int size)
    {
        Point whiteLiberty = new(size - 1, size / 2 % 2 == 1 ? size / 2 : size / 2 + 1);
        return p =>
        {
            if (p == new Point(0, 0) || (shape == Shape.Combs && p == whiteLiberty))
            {
                return PointState.Empty;
            }

            if (shape == Shape.AlmostWholeBoard || p.X == 0)
            {
                return PointState.Black;
            }

            return p.X == size - 1 || p.Y % 2 == 1 ? PointState.White : PointState.Black;
        };
    }
}
