using FsCheck;
using FsCheck.Fluent;
using GoEngine.Core;
using GoEngine.Reference;
using GoEngine.Tests.Support;
using Xunit;

namespace GoEngine.Tests.Core.Chains;

// Design §5: union-find chains and liberties equal a full flood fill (Reference).
public class ChainDifferentialTests
{
    // 3x3 colourings without a liberty-less chain, counted by an independent brute-force script.
    private const int ValidThreeByThreeColorings = 12675;

    private static readonly PointState[] States = [PointState.Empty, PointState.Black, PointState.White];

    [SeededProperty]
    public Property RandomColoring_ChainsAndLibertiesMatchReference()
    {
        return Prop.ForAll(Colorings(), coloring =>
        {
            int size = (int)Math.Sqrt(coloring.Length);
            if (!TryLoadReference(size, coloring, out IGoEngine? reference))
            {
                return Prop.Discard<bool>().ToProperty();
            }

            AssertSameChains(size, coloring, reference);
            return true.ToProperty();
        });
    }

    [Fact]
    public void Every3x3Coloring_ChainsAndLibertiesMatchReference()
    {
        const int size = 3;
        PointState[] coloring = new PointState[size * size];
        int compared = 0;

        for (int code = 0; code < 19683; code++)
        {
            for (int i = 0, rest = code; i < coloring.Length; i++, rest /= 3)
            {
                coloring[i] = States[rest % 3];
            }

            if (TryLoadReference(size, coloring, out IGoEngine? reference))
            {
                AssertSameChains(size, coloring, reference);
                compared++;
            }
        }

        // Catches: a Reference that rejects valid colourings, which would silently shrink this test.
        Assert.Equal(ValidThreeByThreeColorings, compared);
    }

    // Empty points are weighted up on some boards so that fewer colourings are discarded.
    private static Arbitrary<PointState[]> Colorings()
    {
        Gen<PointState[]> gen =
            from size in Gen.Choose(RuleSet.MinTestSize, 9)
            from emptyWeight in Gen.Choose(1, 4)
            from points in Gen.Frequency(
                    (emptyWeight, Gen.Constant(PointState.Empty)),
                    (1, Gen.Constant(PointState.Black)),
                    (1, Gen.Constant(PointState.White)))
                .ArrayOf(size * size)
            select points;
        return Arb.From(gen);
    }

    private static bool TryLoadReference(int size, PointState[] coloring, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out IGoEngine? reference)
    {
        PositionSnapshot position = new(size, coloring, Color.Black, 0, 0, 0);
        try
        {
            reference = new ReferenceEngine(RuleSet.CreateForTests(size), position);
            return true;
        }
        catch (ArgumentException)
        {
            // Reference refuses a chain without liberties: such a position cannot arise in a game.
            reference = null;
            return false;
        }
    }

    private static void AssertSameChains(int size, PointState[] coloring, IGoEngine reference)
    {
        // Shuffled, not row order, so merges happen in many orders. The seed comes from the
        // colouring itself, so the order is fixed per colouring and needs no shared state.
        int seed = coloring.Aggregate(17, (hash, state) => unchecked((hash * 31) + (int)state));
        int[] order = [.. Enumerable.Range(0, coloring.Length)];
        new Random(seed).Shuffle(order);

        ChainTracker tracker = new(size);
        foreach (int i in order)
        {
            if (coloring[i] != PointState.Empty)
            {
                tracker.Place(i, coloring[i] == PointState.Black ? Color.Black : Color.White);
            }
        }

        for (int i = 0; i < coloring.Length; i++)
        {
            Point p = tracker.Board.PointAt(i);
            Assert.True(
                reference.GetChain(p).SetEquals(tracker.Members(i).Take(coloring.Length + 1).Select(tracker.Board.PointAt)),
                $"Chain differs at ({p.X}, {p.Y}) on {Describe(size, coloring)}.");
            Assert.True(
                reference.GetLiberties(p).SetEquals(tracker.Liberties(i).Select(tracker.Board.PointAt)),
                $"Liberties differ at ({p.X}, {p.Y}) on {Describe(size, coloring)}.");
        }
    }

    private static string Describe(int size, PointState[] coloring)
    {
        return string.Join("/", coloring.Chunk(size).Select(row => string.Concat(row.Select(s => ".XO"[(int)s]))));
    }
}
