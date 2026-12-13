using FsCheck;
using FsCheck.Fluent;
using GoEngine.Core;
using GoEngine.Sgf;

namespace GoEngine.Tests.Sgf;

internal static class RecordGenerators
{
    // Quarters give scales 0-2 (7, 7.25, 7.5); hundredths keep trailing zeros such as 7.50.
    public static Gen<decimal> Komi =>
        Gen.OneOf(
            Gen.Choose(-4 * 361, 4 * 361).Select(k => k / 4m),
            Gen.Choose(-100 * 361, 100 * 361).Select(k => k / 100m));

    // Moves need not be legal: occupied points and repeated colors are part of what a record may hold.
    // Handicap only on the sizes with fixed star points, half of the time there.
    public static Gen<GameRecord> Record =>
        from size in Gen.Choose(RuleSet.MinSize, RuleSet.MaxSize)
        from komi in Komi
        from allowSuicide in Gen.Elements(false, true)
        from handicap in size is 9 or 13 or 19
            ? Gen.Frequency((1, Gen.Constant(0)), (1, Gen.Choose(2, 9)))
            : Gen.Constant(0)
        from count in Gen.Choose(0, 40)
        from moves in Move(size).ArrayOf(count)
        select new GameRecord(RuleSet.Create(size, komi, allowSuicide), moves, handicap);

    // Records with a Setup. Rectangles painted over each other, because independent points would rarely form the
    // blocks a compressed list is about; Core decides which colorings are positions. Sizes from RuleSet.MinSize:
    // smaller boards are internal to Core.
    public static Gen<GameRecord> SetupRecord =>
        (from size in Gen.Choose(RuleSet.MinSize, RuleSet.MaxSize)
         from count in Gen.Choose(0, 12)
         from blocks in Block(size).ArrayOf(count)
         from toMove in Gen.Elements(Color.Black, Color.White)
         from moveCount in Gen.Choose(0, 5)
         from moves in Move(size).ArrayOf(moveCount)
         select (Rules: RuleSet.Create(size), Setup: Paint(size, blocks, toMove), Moves: moves))
        .Where(r => IsPosition(r.Rules, r.Setup))
        .Select(r => new GameRecord(r.Rules, r.Setup, r.Moves))
        .Where(r => r.Setup is not null);

    private static Gen<(Point First, int Width, int Height, PointState State)> Block(int size)
    {
        return
            from x in Gen.Choose(0, size - 1)
            from y in Gen.Choose(0, size - 1)
            from width in Gen.Choose(1, 5)
            from height in Gen.Choose(1, 5)
            from state in Gen.Elements(PointState.Black, PointState.White, PointState.Empty)
            select (new Point(x, y), width, height, state);
    }

    private static PositionSnapshot Paint(
        int size, (Point First, int Width, int Height, PointState State)[] blocks, Color toMove)
    {
        var coloring = new PointState[size * size];
        foreach ((Point first, int width, int height, PointState state) in blocks)
        {
            // Cut at the board edge, so blocks also touch the right and bottom edges.
            for (int y = first.Y; y < Math.Min(size, first.Y + height); y++)
            {
                for (int x = first.X; x < Math.Min(size, first.X + width); x++)
                {
                    coloring[(y * size) + x] = state;
                }
            }
        }

        return new PositionSnapshot(size, coloring, toMove, 0, 0, 0);
    }

    private static bool IsPosition(RuleSet rules, PositionSnapshot setup)
    {
        try
        {
            _ = new GoGameFactory().Load(rules, setup);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static Gen<GameMove> Move(int size)
    {
        return
            from color in Gen.Elements(Color.Black, Color.White)
            from pass in Gen.Frequency((1, Gen.Constant(true)), (9, Gen.Constant(false)))
            from x in Gen.Choose(0, size - 1)
            from y in Gen.Choose(0, size - 1)
            select new GameMove(color, pass ? null : new Point(x, y));
    }
}
