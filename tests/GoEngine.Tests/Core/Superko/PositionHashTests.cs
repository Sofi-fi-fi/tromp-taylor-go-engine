using FsCheck;
using FsCheck.Fluent;
using GoEngine.Core;
using GoEngine.Tests.Support;
using Xunit;
using Xunit.Abstractions;
using static GoEngine.Tests.Core.Chains.TrackerHelpers;

namespace GoEngine.Tests.Core.Superko;

// The incremental position hash against one computed from scratch out of the table's keys.
public class PositionHashTests
{
    // Black key of point i is bit i and White's is bit i + 32, so a hash names exactly which stones it holds.
    private static readonly ZobristTable Bits = new(
        [.. Enumerable.Range(0, 9).Select(i => 1UL << i)],
        [.. Enumerable.Range(0, 9).Select(i => 1UL << (i + 32))]);

    private readonly ITestOutputHelper _output;

    public PositionHashTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void NewTracker_HashIsZero()
    {
        ChainTracker tracker = new(3, new MoveJournal(), Bits);

        Assert.Equal(0UL, tracker.Hash);
    }

    [Fact]
    public void Place_AddsKeyOfPointAndColor()
    {
        ChainTracker tracker = new(3, new MoveJournal(), Bits);

        Place(tracker, Color.Black, 1, 1);
        Place(tracker, Color.White, 0, 0);

        Assert.Equal((1UL << 4) | (1UL << 32), tracker.Hash);
    }

    // Catches: removal that XORs the key of the capturing color instead of the removed stone's.
    [Fact]
    public void RemoveChain_RemovesKeysOfRemovedStones()
    {
        ChainTracker tracker = new(3, new MoveJournal(), Bits);
        Place(tracker, Color.White, 0, 0);
        Place(tracker, Color.White, 1, 0);
        Place(tracker, Color.Black, 2, 0);
        Place(tracker, Color.Black, 0, 1);
        Place(tracker, Color.Black, 1, 1);

        tracker.RemoveChain(0);

        Assert.Equal((1UL << 2) | (1UL << 3) | (1UL << 4), tracker.Hash);
    }

    [Fact]
    public void Rollback_RestoresHash()
    {
        MoveJournal journal = new();
        ChainTracker tracker = new(3, journal, Bits);
        Place(tracker, Color.White, 0, 0);
        Place(tracker, Color.Black, 1, 0);
        ulong before = tracker.Hash;
        int mark = journal.Mark();

        Place(tracker, Color.Black, 0, 1);
        tracker.RemoveChain(0);
        journal.RollbackTo(mark);

        Assert.Equal(before, tracker.Hash);
    }

    // Catches: a table shorter than the board, whose missing keys would throw only on a far point mid-move.
    [Fact]
    public void Constructor_TableSmallerThanBoard_Throws()
    {
        Assert.Throws<ArgumentException>(() => new ChainTracker(4, new MoveJournal(), Bits));
    }

    [Fact]
    public void Load_HashEqualsHashFromScratch()
    {
        PositionSnapshot position = Diagram.Parse(
            "X.O",
            "XO.",
            "..O");

        GoGame game = new(RuleSet.CreateForTests(3), position, Bits);

        Assert.Equal(TestKeys.FromScratch(Bits, game.Tracker.Board), game.Tracker.Hash);
    }

    [Fact]
    public void FactoryGame_UsesDefaultTable()
    {
        GoGame game = (GoGame)new GoGameFactory().NewGame(RuleSet.CreateForTests(5));

        game.Play(new Point(2, 3));

        Assert.Equal(ZobristTable.Default.Key(RowMajor.Index(5, 2, 3), PointState.Black), game.Tracker.Hash);
    }

    // SK1: after every action, rejected moves rolled back and undos included.
    [SeededProperty]
    public Property RandomGames_IncrementalHashEqualsHashFromScratch()
    {
        Gen<(RandomGame, ZobristTable)> gen =
            from game in RandomGames.Games(9)
            from keys in Gen.Elements(ZobristTable.Default, TestKeys.TwoBit)
            select (game, keys);
        return Prop.ForAll(Arb.From(gen), scenario =>
        {
            (RandomGame game, ZobristTable keys) = scenario;
            GoGame engine = NewGame(game, keys);
            for (int step = 0; step < game.Actions.Length; step++)
            {
                RandomGames.Apply(engine, game.Actions[step]);
                ulong expected = TestKeys.FromScratch(keys, engine.Tracker.Board);
                Assert.True(expected == engine.Tracker.Hash, $"Step {step} ({game.Actions[step]}): hash {engine.Tracker.Hash}, from scratch {expected}.");
            }
        });
    }

    // The SK1 generator must reach captures by both colors and suicides, or the property never checks
    // the hash on their removals. Same seed as the property, so the counts describe the inputs it sees.
    [Fact]
    public void RandomGames_ProduceCapturesByBothColorsAndSuicides()
    {
        Rnd seed = new(SeededPropertyAttribute.Seed, SeededPropertyAttribute.Gamma);
        RandomGame[] games = RandomGames.Games(9).Sample(50, seed, SeededPropertyAttribute.DefaultMaxTest);
        int byBlack = 0;
        int byWhite = 0;
        int suicides = 0;
        foreach (RandomGame game in games)
        {
            GoGame engine = NewGame(game, ZobristTable.Default);
            foreach (Scenarios.EngineAction action in game.Actions)
            {
                if (RandomGames.Apply(engine, action) is (MoveResult result, Color color))
                {
                    byBlack += color == Color.Black && result.Captured > 0 ? 1 : 0;
                    byWhite += color == Color.White && result.Captured > 0 ? 1 : 0;
                    suicides += result.SelfCaptured > 0 ? 1 : 0;
                }
            }
        }

        _output.WriteLine($"Captures by Black {byBlack}, by White {byWhite}, suicides {suicides}.");
        Assert.True(byBlack > 0 && byWhite > 0 && suicides > 0, $"Black {byBlack}, White {byWhite}, suicides {suicides}.");
    }

    private static GoGame NewGame(RandomGame game, ZobristTable keys)
    {
        RuleSet rules = RuleSet.CreateForTests(game.Size, allowSuicide: game.AllowSuicide);
        return new GoGame(rules, new PositionSnapshot(game.Size, new PointState[game.Size * game.Size], Color.Black, 0, 0, 0), keys);
    }
}
