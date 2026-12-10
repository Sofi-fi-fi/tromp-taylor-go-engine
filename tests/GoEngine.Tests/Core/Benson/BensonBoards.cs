using GoEngine.Core;
using GoEngine.Reference;

namespace GoEngine.Tests.Core.Benson;

// Position helpers for the Benson tests.
internal static class BensonBoards
{
    public static IEnumerable<Point> AllPoints(int size)
    {
        return Enumerable.Range(0, size * size).Select(i => new Point(i % size, i / size));
    }

    // Row by row, so two results compare as sequences and a failure lists the points in order.
    public static Point[] Sorted(IEnumerable<Point> points)
    {
        return [.. points.OrderBy(p => p.Y).ThenBy(p => p.X)];
    }

    // A legal position from random play through the Reference, decided by seed alone. Rejected moves are
    // skipped. One color gets most moves in some games, so it builds groups with eyes the other cannot fill.
    public static PositionSnapshot RandomPlay(int seed, int size)
    {
        Random random = new(seed);
        IGoEngine engine = new ReferenceEngineFactory().NewGame(RuleSet.CreateForTests(size));
        int blackPercent = random.Next(4) switch
        {
            0 => 50,
            1 => 80,
            2 => 20,
            _ => random.Next(101),
        };

        int moves = size * size * (1 + random.Next(3));
        for (int i = 0; i < moves; i++)
        {
            Color color = random.Next(100) < blackPercent ? Color.Black : Color.White;
            engine.Play(new Point(random.Next(size), random.Next(size)), color);
        }

        return engine.Snapshot();
    }
}
