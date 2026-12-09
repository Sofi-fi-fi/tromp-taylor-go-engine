using FsCheck;
using FsCheck.Fluent;
using GoEngine.Core;

namespace GoEngine.Tests.Core.Chains;

// Pick selects among the currently empty (place) or occupied (remove) points, so every
// operation is valid whatever the board looks like by then.
public readonly record struct TrackerOperation(bool Remove, int Pick, Color Color);

// Random place/remove sequences shared by the tracker properties.
internal static class TrackerOperations
{
    public static Arbitrary<(int Size, TrackerOperation[] Operations)> Scenarios()
    {
        // Three placements per removal, so boards fill up and removals hit real chains.
        Gen<TrackerOperation> operation =
            from kind in Gen.Choose(0, 3)
            from pick in Gen.Choose(0, 1000)
            from color in Gen.Elements(Color.Black, Color.White)
            select new TrackerOperation(kind == 0, pick, color);

        Gen<(int, TrackerOperation[])> gen =
            from size in Gen.Choose(RuleSet.MinTestSize, RuleSet.MaxSize)
            from operations in operation.ArrayOf()
            select (size, operations);
        return Arb.From(gen);
    }

    // Dense boards (PP1/R4): the operation count grows with the board area (half to twice it), removals
    // are rare or absent in some cases, and in some cases one color plays 19 stones in 20, so long
    // chains of 50+ stones form on large boards instead of being cut up at random.
    public static Gen<(int Size, TrackerOperation[] Operations)> DenseGen(int maxSize)
    {
        return
            from size in Gen.Choose(RuleSet.MinTestSize, maxSize)
            from halves in Gen.Choose(1, 4)
            from removeWeight in Gen.Elements(0, 1, 3)
            from dominant in Gen.Elements<Color?>(null, Color.Black, Color.White)
            from operations in DenseOperation(removeWeight, dominant).ArrayOf(size * size * halves / 2)
            select (size, operations);
    }

    public static Arbitrary<(int Size, TrackerOperation[] Operations)> DenseScenarios(int maxSize)
    {
        return Arb.From(DenseGen(maxSize), Shrink);
    }

    // R8: a failure shrinks to a smaller board and fewer operations. Picks are taken modulo the
    // candidates, so any subsequence is still a valid scenario on any size.
    public static IEnumerable<(int Size, TrackerOperation[] Operations)> Shrink(
        (int Size, TrackerOperation[] Operations) scenario)
    {
        (int size, TrackerOperation[] operations) = scenario;
        if (size > RuleSet.MinTestSize)
        {
            yield return (RuleSet.MinTestSize, operations);
            yield return (size - 1, operations);
        }

        for (int chunk = operations.Length / 2; chunk >= 1; chunk /= 2)
        {
            for (int start = 0; start + chunk <= operations.Length; start += chunk)
            {
                yield return (size, [.. operations[..start], .. operations[(start + chunk)..]]);
            }
        }
    }

    public static void Apply(ChainTracker tracker, TrackerOperation op)
    {
        int[] candidates = [.. Enumerable.Range(0, tracker.Board.PointCount)
            .Where(i => (tracker.Board[i] == PointState.Empty) != op.Remove)];
        if (candidates.Length == 0)
        {
            return;
        }

        int index = candidates[op.Pick % candidates.Length];
        if (op.Remove)
        {
            tracker.RemoveChain(index);
        }
        else
        {
            tracker.Place(index, op.Color);
        }
    }

    private static Gen<TrackerOperation> DenseOperation(int removeWeight, Color? dominant)
    {
        Gen<Color> color = dominant is Color d
            ? Gen.Frequency((19, Gen.Constant(d)), (1, Gen.Constant(d.Opposite())))
            : Gen.Elements(Color.Black, Color.White);
        Gen<bool> remove = Gen.Frequency((removeWeight, Gen.Constant(true)), (6, Gen.Constant(false)));
        return
            from isRemove in remove
            from pick in Gen.Choose(0, 1000)
            from c in color
            select new TrackerOperation(isRemove, pick, c);
    }
}
