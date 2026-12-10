using GoEngine.Core;
using GoEngine.Reference;
using GoEngine.Tests.Shared;
using GoEngine.Tests.Support;
using Xunit;
using Xunit.Abstractions;

namespace GoEngine.Tests.Performance;

// Design §6 "Move series": one fixed-seed game per board size, the same moves in Core and Reference.
[Collection(Measurement.Collection)]
[Trait(TestCategory.Name, TestCategory.Performance)]
public class MoveSeriesPerformanceTests(ITestOutputHelper output)
{
    [Fact]
    public void Core_TimePerMove_BarelyGrowsWithBoardSize()
    {
        GoGameFactory core = new();
        Series s9 = new(core, 9);
        Series s13 = new(core, 13);
        Series s19 = new(core, 19);

        Measured[] measured = Measurement.Measure(s9.Benchmark, s13.Benchmark, s19.Benchmark);

        // 2.5, not design §6's 2: each accepted move copies the coloring into the superko history (hash then confirm,
        // decisions §8.1), a deliberate O(N^2) term; correct code measured 1.66-1.79. Defect 16 (a full-board flood fill
        // per move) measured 3.5-3.9, short of (19/9)^2 = 4.5 because the fixed per-move costs, the coloring copy
        // included, grow with the board too. 2.5 leaves about 1.4x on both sides.
        Measured t9 = s9.PerMove(measured[0]);

        // 19x19 first, so its ratio, the one design §6 sets, is printed even when 13x13 fails.
        Measurement.AssertRatioAtMost(output, "Core move t(19)/t(9)", s19.PerMove(measured[2]), t9, 2.5);
        Measurement.AssertRatioAtMost(output, "Core move t(13)/t(9)", s13.PerMove(measured[1]), t9, 2.5);
    }

    [Fact]
    public void Core_On19x19_IsAtLeastTenTimesFasterThanReference()
    {
        Series core = new(new GoGameFactory(), 19);
        Series reference = new(new ReferenceEngineFactory(), 19);

        Measured[] measured = Measurement.Measure(core.Benchmark, reference.Benchmark);

        Measurement.AssertRatioAtLeast(
            output, "move on 19x19 Reference/Core", reference.PerMove(measured[1]), core.PerMove(measured[0]), 10);
    }

    // One move per point on average, so every board ends equally full; captures keep the game going. One engine per
    // series, undone to the start untimed before every repetition: a new game per repetition re-grew the undo journal
    // each time, and past ~100 moves its arrays reach the large object heap, so per-move time jumped about 7x on
    // every board size alike; that measured the allocator, not the move.
    private sealed class Series
    {
        private readonly List<Point?> _game;

        public Series(IGoEngineFactory factory, int size)
        {
            _game = PerformanceInputs.Game(size, size * size);
            Assert.Equal(size * size, _game.Count);
            IGoEngine engine = factory.NewGame(RuleSet.Create(size));
            Benchmark = Measurement.Operation(
                () =>
                {
                    while (engine.Undo())
                    {
                    }

                    return engine;
                },
                e =>
                {
                    foreach (Point? move in _game)
                    {
                        PerformanceInputs.Apply(e, move);
                    }
                });
        }

        public Benchmark Benchmark { get; }

        public Measured PerMove(Measured perGame)
        {
            return perGame with { Median = perGame.Median / _game.Count };
        }
    }
}
