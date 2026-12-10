using GoEngine.Core;

namespace GoEngine.Tests.Performance;

// Fixed inputs for the Core performance tests. RandomGames is not reused: it is an FsCheck generator for boards up
// to 9x9 with undos, off-board points and colour overrides, while these tests need plain legal games on 9x9 to 19x19.
internal static class PerformanceInputs
{
    // The seed of the property tests (SeededPropertyAttribute.Seed), so all fixed inputs share one seed.
    public const int Seed = 20261127;

    // A legal game: each move is a random empty point legal for the side to move, or a pass (null) when there is none,
    // because captures then open the board again; without the passes a 19x19 game ends after about 670 moves.
    // Stops early only when the game is over.
    public static List<Point?> Game(int size, int moves, int seed = Seed)
    {
        Random random = new(seed);
        IGoEngine engine = new GoGameFactory().NewGame(RuleSet.Create(size));
        List<Point?> game = [];
        while (game.Count < moves && !engine.Snapshot().IsOver)
        {
            PositionSnapshot position = engine.Snapshot();
            Point[] empty = [.. Points(size).Where(p => position[p] == PointState.Empty)];
            random.Shuffle(empty);
            Point? legal = empty.Cast<Point?>().FirstOrDefault(p => engine.Play(p!.Value).IsOk);
            if (legal is null)
            {
                engine.Pass();
            }

            game.Add(legal);
        }

        return game;
    }

    public static void Apply(IGoEngine engine, Point? move)
    {
        if (move is Point point)
        {
            engine.Play(point);
        }
        else
        {
            engine.Pass();
        }
    }

    public static IEnumerable<Point> Points(int size)
    {
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                yield return new Point(x, y);
            }
        }
    }

    public static PositionSnapshot Position(int size, Func<Point, PointState> color, Color toMove = Color.Black)
    {
        return new PositionSnapshot(size, [.. Points(size).Select(color)], toMove, 0, 0, 0);
    }
}
