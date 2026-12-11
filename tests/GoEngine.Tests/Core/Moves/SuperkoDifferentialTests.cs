using FsCheck;
using FsCheck.Fluent;
using GoEngine.Core;
using GoEngine.Reference;
using GoEngine.Tests.Core.Superko;
using GoEngine.Tests.Scenarios;
using GoEngine.Tests.Support;
using Xunit;
using Xunit.Abstractions;

namespace GoEngine.Tests.Core.Moves;

// Random games, Core against the Reference after every action (snapshot, chains, liberties and score), with
// Core's internal invariants checked too.
// Run with the default keys and with 1-bit keys, where colorings collide on almost every move, so a superko
// decision taken on the hash alone differs from the Reference.
public class SuperkoDifferentialTests
{
    private const int MaxSize = 7;

    private readonly ITestOutputHelper _output;

    public SuperkoDifferentialTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [SeededProperty]
    public Property RandomGames_DefaultKeys_MatchReference()
    {
        return Prop.ForAll(RandomGames.ArbitraryWithStart(MaxSize), game => Run(game, ZobristTable.Default));
    }

    [SeededProperty]
    public Property RandomGames_OneBitKeys_MatchReference()
    {
        return Prop.ForAll(RandomGames.ArbitraryWithStart(MaxSize), game => Run(game, TestKeys.OneBit));
    }

    // Heavy: boards up to 19x19, so games of up to 1083 actions; the fast suite keeps MaxSize.
    [SeededProperty]
    [Trait(TestCategory.Name, TestCategory.Heavy)]
    public Property LongGamesOnLargeBoards_DefaultKeys_MatchReference()
    {
        return Prop.ForAll(RandomGames.ArbitraryWithStart(RuleSet.MaxSize), game => Run(game, ZobristTable.Default));
    }

    // The properties must meet both rejections they are about. Same seed and count as the properties.
    [Fact]
    public void RandomGames_ProduceSuperkoAndSuicideRejections()
    {
        Rnd seed = new(SeededPropertyAttribute.Seed, SeededPropertyAttribute.Gamma);
        RandomGame[] games = RandomGames.GamesWithStart(MaxSize).Sample(SeededPropertyAttribute.DefaultMaxTest, seed, SeededPropertyAttribute.DefaultMaxTest);
        Dictionary<MoveStatus, int> counts = [];
        int loaded = 0;
        foreach (RandomGame game in games)
        {
            (_, IGoEngine core, bool wasLoaded) = Start(game, ZobristTable.Default);
            loaded += wasLoaded ? 1 : 0;
            foreach (EngineAction action in game.Actions)
            {
                if (RandomGames.Apply(core, action) is (MoveResult result, _))
                {
                    counts[result.Status] = counts.GetValueOrDefault(result.Status) + 1;
                }
            }
        }

        int superko = counts.GetValueOrDefault(MoveStatus.Superko);
        int suicide = counts.GetValueOrDefault(MoveStatus.Suicide);
        _output.WriteLine($"{games.Length} games, {loaded} from a loaded position; Superko {superko}, Suicide {suicide}.");
        Assert.True(superko > 0 && suicide > 0 && loaded > 0, $"Superko {superko}, Suicide {suicide}, loaded {loaded}.");
    }

    private static void Run(RandomGame game, ZobristTable keys)
    {
        (IGoEngine reference, IGoEngine engine, _) = Start(game, keys);
        GoGame core = (GoGame)engine;

        // Colorings the history must hold: the start, then one per accepted Play still in effect; null for a
        // Pass, which adds none but is undone like a Play.
        List<PointState[]> start = [Coloring(core.Snapshot())];
        Stack<PointState[]?> accepted = new();
        Compare(reference, core, start, accepted, "Start");

        for (int step = 0; step < game.Actions.Length; step++)
        {
            EngineAction action = game.Actions[step];
            string at = $"Step {step} ({action})";
            if (action.Kind == ActionKind.Undo)
            {
                bool expected = reference.Undo();
                Assert.True(expected == core.Undo(), $"{at}: Undo differs, Reference {expected}.");
                if (expected)
                {
                    accepted.Pop();
                }
            }
            else
            {
                MoveResult expected = RandomGames.Apply(reference, action)!.Value.Result;
                MoveResult actual = RandomGames.Apply(core, action)!.Value.Result;
                Assert.True(expected == actual, $"{at}: Reference {expected}, Core {actual}.");
                if (actual.IsOk)
                {
                    accepted.Push(action.Kind == ActionKind.Play ? Coloring(core.Snapshot()) : null);
                }
            }

            Compare(reference, core, start, accepted, at);
        }
    }

    // Both engines load the start, or both refuse it and start from the empty board.
    private static (IGoEngine Reference, IGoEngine Core, bool Loaded) Start(RandomGame game, ZobristTable keys)
    {
        RuleSet rules = RuleSet.CreateForTests(game.Size, allowSuicide: game.AllowSuicide);
        PositionSnapshot empty = new(game.Size, new PointState[game.Size * game.Size], Color.Black, 0, 0, 0);
        PositionSnapshot start = game.Start ?? empty;
        IGoEngine? reference = TryLoad(() => new ReferenceEngineFactory().Load(rules, start));
        IGoEngine? core = TryLoad(() => new GoGame(rules, start, keys));
        Assert.True((reference is null) == (core is null), $"Load differs on {Diagram.Format(start)}.");
        return reference is not null && core is not null
            ? (reference, core, game.Start is not null)
            : (new ReferenceEngineFactory().Load(rules, empty), new GoGame(rules, empty, keys), false);
    }

    private static IGoEngine? TryLoad(Func<IGoEngine> load)
    {
        try
        {
            return load();
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    internal static void Compare(IGoEngine reference, GoGame core, List<PointState[]> start, Stack<PointState[]?> accepted, string at)
    {
        PositionSnapshot expected = reference.Snapshot();
        PositionSnapshot actual = core.Snapshot();
        Assert.True(expected == actual, $"{at}: Reference\n{expected}\nCore\n{actual}");
        for (int i = 0; i < expected.Size * expected.Size; i++)
        {
            Point p = new(i % expected.Size, i / expected.Size);
            Assert.True(reference.GetChain(p).SetEquals(core.GetChain(p)), $"{at}: GetChain{p} differs.");
            Assert.True(reference.GetLiberties(p).SetEquals(core.GetLiberties(p)), $"{at}: GetLiberties{p} differs.");
        }

        ScoreResult expectedScore = reference.Score();
        ScoreResult actualScore = core.Score();
        Assert.True(expectedScore == actualScore, $"{at}: Score: Reference {expectedScore}, Core {actualScore}.");

        IReadOnlyList<string> violations = CoreInvariants.Validate(CoreInvariants.Capture(core), [.. start, .. accepted.OfType<PointState[]>()]);
        Assert.True(violations.Count == 0, $"{at}: {string.Join("; ", violations)}");
    }

    internal static PointState[] Coloring(PositionSnapshot snapshot)
    {
        return [.. Enumerable.Range(0, snapshot.Size * snapshot.Size).Select(i => snapshot[new Point(i % snapshot.Size, i / snapshot.Size)])];
    }
}
