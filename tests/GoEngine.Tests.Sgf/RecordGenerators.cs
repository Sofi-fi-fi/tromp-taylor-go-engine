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
