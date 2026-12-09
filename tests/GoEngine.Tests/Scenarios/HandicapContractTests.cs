using GoEngine.Core;
using GoEngine.Tests.Support;
using Xunit;

namespace GoEngine.Tests.Scenarios;

public abstract class HandicapContractTests : EngineContractTests
{
    private static readonly RuleSet Rules = RuleSet.Create(9);

    // Design §5 handicap row: White moves first after the handicap.
    [Fact]
    public void PlayWithoutColor_IsWhites()
    {
        IGoEngine engine = CreateEngine(Rules, Handicap.CreatePosition(Rules, 2));

        Assert.True(engine.Play(new Point(4, 4)).IsOk);

        Assert.Equal(PointState.White, engine.Snapshot()[new Point(4, 4)]);
        Assert.Equal(Color.Black, engine.Snapshot().ToMove);
    }

    [Fact]
    public void Undo_RightAfterLoading_ReturnsFalse()
    {
        IGoEngine engine = CreateEngine(Rules, Handicap.CreatePosition(Rules, 2));
        EngineState loaded = CaptureState(engine);

        Assert.False(engine.Undo());
        AssertSameState(loaded, engine);
        AssertWhiteToMoveWithoutPasses(engine);
    }

    [Fact]
    public void Undo_AfterAMove_ReturnsToTheHandicapPositionAndStops()
    {
        IGoEngine engine = CreateEngine(Rules, Handicap.CreatePosition(Rules, 2));
        EngineState loaded = CaptureState(engine);
        Assert.True(engine.Play(new Point(4, 4)).IsOk);

        Assert.True(engine.Undo());
        AssertSameState(loaded, engine);
        AssertWhiteToMoveWithoutPasses(engine);

        Assert.False(engine.Undo());
        AssertSameState(loaded, engine);
    }

    private static void AssertWhiteToMoveWithoutPasses(IGoEngine engine)
    {
        PositionSnapshot snapshot = engine.Snapshot();
        Assert.Equal(Color.White, snapshot.ToMove);
        Assert.Equal(0, snapshot.ConsecutivePasses);
    }
}
