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
}
