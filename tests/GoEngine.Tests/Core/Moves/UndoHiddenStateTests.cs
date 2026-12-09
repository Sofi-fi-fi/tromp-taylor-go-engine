using FsCheck;
using FsCheck.Fluent;
using GoEngine.Core;
using GoEngine.Tests.Core.Superko;
using GoEngine.Tests.Scenarios;
using GoEngine.Tests.Support;
using Xunit;
using Xunit.Abstractions;

namespace GoEngine.Tests.Core.Moves;

// UN1 and PP2 on Core's hidden state: the contract suites see only what IGoEngine exposes, so an undo that
// restores the board but leaves a hash, a history entry or a stale array behind passes them.
public class UndoHiddenStateTests
{
    private const int MaxSize = 9;

    private readonly ITestOutputHelper _output;

    public UndoHiddenStateTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [SeededProperty]
    public Property RandomGames_DefaultKeys_UndoRestoresHiddenState()
    {
        return Prop.ForAll(RandomGames.ArbitraryWithStart(MaxSize), game => UndoRestores(game, ZobristTable.Default));
    }

    [SeededProperty]
    public Property RandomGames_OneBitKeys_UndoRestoresHiddenState()
    {
        return Prop.ForAll(RandomGames.ArbitraryWithStart(MaxSize), game => UndoRestores(game, TestKeys.OneBit));
    }

    [SeededProperty]
    public Property RandomGames_DefaultKeys_UndoEqualsReplay()
    {
        return Prop.ForAll(RandomGames.ArbitraryWithStart(MaxSize), game => UndoEqualsReplay(game, ZobristTable.Default));
    }

    [SeededProperty]
    public Property RandomGames_OneBitKeys_UndoEqualsReplay()
    {
        return Prop.ForAll(RandomGames.ArbitraryWithStart(MaxSize), game => UndoEqualsReplay(game, TestKeys.OneBit));
    }

    // The properties must meet every rejection, captures by both colors and self-captures. Same seed and count.
    [Fact]
    public void RandomGames_ProduceEveryRejectionAndCaptureKind()
    {
        Rnd seed = new(SeededPropertyAttribute.Seed, SeededPropertyAttribute.Gamma);
        RandomGame[] games = RandomGames.GamesWithStart(MaxSize).Sample(50, seed, SeededPropertyAttribute.DefaultMaxTest);
        Dictionary<string, int> counts = [];
        foreach (RandomGame game in games)
        {
            GoGame core = RandomGames.StartCore(game, ZobristTable.Default);
            foreach (EngineAction action in game.Actions)
            {
                if (RandomGames.Apply(core, action) is (MoveResult result, Color color))
                {
                    Count(counts, result.Status.ToString());
                    if (result.Captured > 0)
                    {
                        Count(counts, $"Capture by {color}");
                    }

                    if (result.SelfCaptured > 0)
                    {
                        Count(counts, "SelfCapture");
                    }
                }
            }
        }

        string[] expected =
        [
            .. Enum.GetValues<MoveStatus>().Select(s => s.ToString()),
            "Capture by Black",
            "Capture by White",
            "SelfCapture",
        ];
        _output.WriteLine(string.Join(", ", counts.OrderBy(pair => pair.Key).Select(pair => $"{pair.Key} {pair.Value}")));
        Assert.All(expected, kind => Assert.True(counts.GetValueOrDefault(kind) > 0, $"No {kind}."));
    }

    // Each Undo, the random ones and the final ones down to the start, must restore the state recorded before
    // its action; a rejected action and an Undo with nothing to undo change nothing.
    private static void UndoRestores(RandomGame game, ZobristTable keys)
    {
        GoGame core = RandomGames.StartCore(game, keys);
        List<PointState[]> start = [Coloring(core)];

        // The state before each accepted action still in effect, and the coloring it added to the history
        // (null for a Pass).
        Stack<(HiddenState Before, PointState[]? Added)> accepted = new();

        for (int step = 0; step < game.Actions.Length; step++)
        {
            EngineAction action = game.Actions[step];
            string at = $"Step {step} ({action})";
            HiddenState before = HiddenState.Capture(core);
            if (action.Kind == ActionKind.Undo)
            {
                bool undone = core.Undo();
                Assert.True(undone == (accepted.Count > 0), $"{at}: Undo returned {undone} with {accepted.Count} to undo.");
                HiddenState.AssertSame(undone ? accepted.Pop().Before : before, HiddenState.Capture(core), at);
            }
            else
            {
                MoveResult result = RandomGames.Apply(core, action)!.Value.Result;
                if (result.IsOk)
                {
                    accepted.Push((before, action.Kind == ActionKind.Play ? Coloring(core) : null));
                }
                else
                {
                    HiddenState.AssertSame(before, HiddenState.Capture(core), $"{at} rejected {result.Status}");
                }
            }

            CheckInvariants(core, start, accepted, at);
        }

        while (accepted.Count > 0)
        {
            string at = $"Final undo with {accepted.Count} to undo";
            Assert.True(core.Undo(), $"{at}: Undo returned false.");
            HiddenState.AssertSame(accepted.Pop().Before, HiddenState.Capture(core), at);
            CheckInvariants(core, start, accepted, at);
        }

        HiddenState atStart = HiddenState.Capture(core);
        Assert.False(core.Undo(), "Undo past the start returned true.");
        HiddenState.AssertSame(atStart, HiddenState.Capture(core), "Undo past the start");
    }

    // After undoing k of the n accepted actions in effect, Core equals a fresh Core that replayed the first n - k,
    // for every k: the fresh one never saw a rejection or an undo, so leftovers of those show as a difference.
    private static void UndoEqualsReplay(RandomGame game, ZobristTable keys)
    {
        GoGame core = RandomGames.StartCore(game, keys);
        List<(ActionKind Kind, Point Point, Color Color)> inEffect = [];
        foreach (EngineAction action in game.Actions)
        {
            if (action.Kind == ActionKind.Undo)
            {
                if (core.Undo())
                {
                    inEffect.RemoveAt(inEffect.Count - 1);
                }
            }
            else if (RandomGames.Apply(core, action) is ({ IsOk: true }, Color color))
            {
                inEffect.Add((action.Kind, new Point(action.X, action.Y), color));
            }
        }

        // Replayed with the color that moved, which is the player to move when the action named none.
        GoGame fresh = RandomGames.StartCore(game, keys);
        List<HiddenState> replayed = [HiddenState.Capture(fresh)];
        foreach ((ActionKind kind, Point point, Color color) in inEffect)
        {
            MoveResult result = kind == ActionKind.Pass ? fresh.Pass(color) : fresh.Play(point, color);
            Assert.True(result.IsOk, $"Replay of {kind} {point} {color}: {result}.");
            replayed.Add(HiddenState.Capture(fresh));
        }

        int n = inEffect.Count;
        for (int k = 0; k <= n; k++)
        {
            if (k > 0)
            {
                Assert.True(core.Undo(), $"Undo {k} of {n} returned false.");
            }

            HiddenState.AssertSame(replayed[n - k], HiddenState.Capture(core), $"After undoing {k} of {n}");
        }

        Assert.False(core.Undo(), "Undo past the start returned true.");
    }

    private static void CheckInvariants(
        GoGame core, List<PointState[]> start, Stack<(HiddenState Before, PointState[]? Added)> accepted, string at)
    {
        IReadOnlyList<string> violations = CoreInvariants.Validate(
            CoreInvariants.Capture(core), [.. start, .. accepted.Select(a => a.Added).OfType<PointState[]>()]);
        Assert.True(violations.Count == 0, $"{at}: {string.Join("; ", violations)}");
    }

    private static PointState[] Coloring(GoGame core)
    {
        return core.Tracker.Board.Coloring.ToArray();
    }

    private static void Count(Dictionary<string, int> counts, string kind)
    {
        counts[kind] = counts.GetValueOrDefault(kind) + 1;
    }

    // Everything behind the contract, plus what the contract shows. History entries are sorted: the dictionary
    // behind them keeps lists emptied by rollback, so its order is not part of the state.
    private sealed record HiddenState(
        ChainTrackerState Tracker,
        ulong Hash,
        string[] History,
        int JournalLength,
        (Color ToMove, int Passes, int BlackRemoved, int WhiteRemoved) Fields,
        PositionSnapshot Snapshot,
        string[] Chains,
        string[] Liberties)
    {
        public static HiddenState Capture(GoGame core)
        {
            int size = core.Tracker.Board.Size;
            Point[] points = [.. Enumerable.Range(0, size * size).Select(i => new Point(i % size, i / size))];
            return new HiddenState(
                core.Tracker.CaptureState(),
                core.Tracker.Hash,
                [.. core.History.Entries
                    .Select(e => $"{e.Hash:X16} {string.Concat(e.Coloring.Select(c => (int)c))}")
                    .Order(StringComparer.Ordinal)],
                core.Journal.Mark(),
                (core.State.ToMove, core.State.ConsecutivePasses, core.State.BlackStonesRemoved, core.State.WhiteStonesRemoved),
                core.Snapshot(),
                [.. points.Select(p => Format(core.GetChain(p)))],
                [.. points.Select(p => Format(core.GetLiberties(p)))]);
        }

        public static void AssertSame(HiddenState expected, HiddenState actual, string at)
        {
            Assert.True(expected.Snapshot == actual.Snapshot, $"{at}: snapshot\n{expected.Snapshot}\nactual\n{actual.Snapshot}");
            Assert.True(expected.Fields == actual.Fields, $"{at}: game state {expected.Fields}, actual {actual.Fields}.");
            Assert.True(expected.Hash == actual.Hash, $"{at}: hash {expected.Hash:X16}, actual {actual.Hash:X16}.");
            Assert.True(
                expected.History.SequenceEqual(actual.History),
                $"{at}: superko history\n{string.Join("\n", expected.History)}\nactual\n{string.Join("\n", actual.History)}");
            Assert.True(expected.JournalLength == actual.JournalLength, $"{at}: journal length {expected.JournalLength}, actual {actual.JournalLength}.");
            Assert.True(expected.Chains.SequenceEqual(actual.Chains), $"{at}: chains differ.");
            Assert.True(expected.Liberties.SequenceEqual(actual.Liberties), $"{at}: liberty sets differ.");
            Assert.True(expected.Tracker.Equals(actual.Tracker), $"{at}: chain tracker arrays differ.");
        }

        private static string Format(IReadOnlySet<Point> points)
        {
            return string.Join(" ", points.OrderBy(p => p.Y).ThenBy(p => p.X).Select(p => $"{p.X},{p.Y}"));
        }
    }
}
