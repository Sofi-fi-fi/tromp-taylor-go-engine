using FsCheck;
using FsCheck.Fluent;
using GoEngine.Core;
using GoEngine.Tests.Scenarios;

namespace GoEngine.Tests.Core.Superko;

// Start is a position to load, or null for the empty board. It may hold a chain without liberties, which both
// engines must refuse to load; the game then starts from the empty board.
public sealed record RandomGame(int Size, bool AllowSuicide, EngineAction[] Actions)
{
    public PositionSnapshot? Start { get; init; }
}

// Random games for the Core-internal superko properties: plays with and without a color, passes, undos and
// off-board points on dense boards, as in MovePropertyTests but up to 9x9.
internal static class RandomGames
{
    public static Gen<RandomGame> Games(int maxSize)
    {
        // One to three actions per point so boards fill up. Modes: no dominant color; one color plays 9 moves
        // in 10 (long chains, suicides); or one color dominates each half, so long chains form and are then
        // surrounded, which multi-stone captures by both colors need.
        return
            from size in Gen.Choose(RuleSet.MinTestSize, maxSize)
            from allowSuicide in Gen.Elements(false, true)
            from perPoint in Gen.Choose(1, 3)
            from mode in Gen.Choose(0, 4)
            let count = size * size * perPoint
            from first in Action(size, Dominant(mode, firstHalf: true)).ArrayOf(count / 2)
            from second in Action(size, Dominant(mode, firstHalf: false)).ArrayOf(count - (count / 2))
            select new RandomGame(size, allowSuicide, [.. first, .. second]);
    }

    public static Arbitrary<RandomGame> Arbitrary(int maxSize)
    {
        return Arb.From(Games(maxSize), Shrink);
    }

    // As Games, half of them from a loaded position: a random coloring a third to two thirds full, either
    // color to move, and one pass already made in some, so the first pass ends the game.
    public static Gen<RandomGame> GamesWithStart(int maxSize)
    {
        return
            from game in Games(maxSize)
            from loaded in Gen.Elements(false, true)
            from fill in Gen.Choose(1, 2)
            from points in Gen.Frequency(
                (3 - fill, Gen.Constant(PointState.Empty)),
                (fill, Gen.Elements(PointState.Black, PointState.White))).ArrayOf(game.Size * game.Size)
            from toMove in Gen.Elements(Color.Black, Color.White)
            from passes in Gen.Choose(0, 1)
            from removed in Gen.Choose(0, 5)
            select loaded ? game with { Start = new PositionSnapshot(game.Size, points, toMove, passes, removed, removed + 1) } : game;
    }

    public static Arbitrary<RandomGame> ArbitraryWithStart(int maxSize)
    {
        return Arb.From(GamesWithStart(maxSize), Shrink);
    }

    // Core loads the start, or starts from the empty board when the start has a chain without liberties.
    public static GoGame StartCore(RandomGame game, ZobristTable keys)
    {
        RuleSet rules = RuleSet.CreateForTests(game.Size, allowSuicide: game.AllowSuicide);
        PositionSnapshot empty = new(game.Size, new PointState[game.Size * game.Size], Color.Black, 0, 0, 0);
        try
        {
            return new GoGame(rules, game.Start ?? empty, keys);
        }
        catch (ArgumentException)
        {
            return new GoGame(rules, empty, keys);
        }
    }

    // The result and the color that moved, or null for an Undo.
    public static (MoveResult Result, Color Color)? Apply(IGoEngine engine, EngineAction action)
    {
        if (action.Kind == ActionKind.Undo)
        {
            engine.Undo();
            return null;
        }

        Color color = action.Color ?? engine.Snapshot().ToMove;
        Point point = new(action.X, action.Y);
        MoveResult result = action.Kind == ActionKind.Pass
            ? (action.Color is null ? engine.Pass() : engine.Pass(color))
            : (action.Color is null ? engine.Play(point) : engine.Play(point, color));
        return (result, color);
    }

    private static Color? Dominant(int mode, bool firstHalf)
    {
        return mode switch
        {
            1 => Color.Black,
            2 => Color.White,
            3 => firstHalf ? Color.Black : Color.White,
            4 => firstHalf ? Color.White : Color.Black,
            _ => null,
        };
    }

    private static Gen<EngineAction> Action(int size, Color? dominant)
    {
        Gen<Color?> color = dominant is Color d
            ? Gen.Frequency((9, Gen.Constant<Color?>(d)), (1, Gen.Constant<Color?>(d.Opposite())))
            : Gen.Elements<Color?>(null, null, Color.Black, Color.White);
        Gen<(int, int)> onBoard = from x in Gen.Choose(0, size - 1) from y in Gen.Choose(0, size - 1) select (x, y);
        Gen<(int, int)> anywhere = from x in Gen.Choose(-1, size) from y in Gen.Choose(-1, size) select (x, y);
        return
            from kind in Gen.Frequency(
                (36, Gen.Constant(ActionKind.Play)), (2, Gen.Constant(ActionKind.Pass)), (2, Gen.Constant(ActionKind.Undo)))
            from xy in Gen.Frequency((9, onBoard), (1, anywhere))
            from c in color
            select new EngineAction(kind, xy.Item1, xy.Item2, c);
    }

    // Smaller boards first (coordinates past the new edge become off-board points), then fewer actions.
    private static IEnumerable<RandomGame> Shrink(RandomGame game)
    {
        // The loaded position first, then a smaller board, which cannot keep it.
        if (game.Start is not null)
        {
            yield return game with { Start = null };
        }

        if (game.Size > RuleSet.MinTestSize)
        {
            yield return game with { Size = game.Size - 1, Start = null };
        }

        EngineAction[] actions = game.Actions;
        for (int chunk = actions.Length / 2; chunk >= 1; chunk /= 2)
        {
            for (int start = 0; start + chunk <= actions.Length; start += chunk)
            {
                yield return game with { Actions = [.. actions[..start], .. actions[(start + chunk)..]] };
            }
        }
    }
}
