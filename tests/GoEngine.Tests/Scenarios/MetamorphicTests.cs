using FsCheck;
using FsCheck.Fluent;
using GoEngine.Core;
using GoEngine.Tests.Core.Superko;
using GoEngine.Tests.Support;
using Xunit;

namespace GoEngine.Tests.Scenarios;

// The rules know no orientation and no favourite color: a game moved by a board symmetry, or played with the
// colors exchanged, must give the same results on the transformed board. Unlike the differential tests this
// needs no second engine, so it also catches a bug both engines share. Engines come from the factory unwrapped.
public abstract class MetamorphicTests : EngineContractTests
{
    private const int MaxSize = 9;

    // SC2: under each of the 8 symmetries. Virtual, so a slow engine can move it out of the fast suite.
    [SeededProperty]
    public virtual Property RandomGames_UnderEverySymmetry_GiveTransformedResults()
    {
        return Prop.ForAll(RandomGames.ArbitraryWithStart(MaxSize), game =>
        {
            foreach (BoardSymmetry symmetry in BoardSymmetry.All)
            {
                RunTransformed(game, $"Symmetry {symmetry}", symmetry.Apply, p => symmetry.Apply(p, game.Size), c => c, s => s);
            }
        });
    }

    // SC3: the swapped game plays every move with the swapped explicit color; the areas swap, neutral stays.
    [SeededProperty]
    public Property RandomGames_WithColorsSwapped_GiveSwappedResults()
    {
        return Prop.ForAll(RandomGames.ArbitraryWithStart(MaxSize), game =>
        {
            RunTransformed(
                game,
                "Color swap",
                ColorSwap.Apply,
                p => p,
                ColorSwap.Apply,
                s => new ScoreResult(s.WhiteArea, s.BlackArea, s.NeutralPoints, s.Komi));
        });
    }

    private void RunTransformed(
        RandomGame game,
        string what,
        Func<PositionSnapshot, PositionSnapshot> position,
        Func<Point, Point> point,
        Func<Color, Color> color,
        Func<ScoreResult, ScoreResult> score)
    {
        RuleSet rules = RuleSet.CreateForTests(game.Size, allowSuicide: game.AllowSuicide);
        PositionSnapshot empty = new(game.Size, new PointState[game.Size * game.Size], Color.Black, 0, 0, 0);
        PositionSnapshot start = game.Start ?? empty;

        // A start with a chain without liberties is refused under any transformation: both games then start empty.
        (IGoEngine original, IGoEngine transformed) = TryLoad(rules, start) is IGoEngine loaded
            ? (loaded, Factory.Load(rules, position(start)))
            : (Factory.Load(rules, empty), Factory.Load(rules, position(empty)));
        Compare(original, transformed, position, score, $"{what}, start");

        for (int step = 0; step < game.Actions.Length; step++)
        {
            EngineAction action = game.Actions[step];
            string at = $"{what}, step {step} ({action})";
            if (action.Kind == ActionKind.Undo)
            {
                bool expected = original.Undo();
                Assert.True(expected == transformed.Undo(), $"{at}: Undo differs, original {expected}.");
            }
            else
            {
                // The transformed game always names the color, transformed from the one that moved in the original.
                (MoveResult expected, Color moved) = RandomGames.Apply(original, action)!.Value;
                Point p = point(new Point(action.X, action.Y));
                MoveResult actual = action.Kind == ActionKind.Pass
                    ? transformed.Pass(color(moved))
                    : transformed.Play(p, color(moved));
                Assert.True(expected == actual, $"{at}: original {expected}, transformed {actual}.");
            }

            Compare(original, transformed, position, score, at);
        }
    }

    private static void Compare(
        IGoEngine original,
        IGoEngine transformed,
        Func<PositionSnapshot, PositionSnapshot> position,
        Func<ScoreResult, ScoreResult> score,
        string at)
    {
        PositionSnapshot expected = position(original.Snapshot());
        PositionSnapshot actual = transformed.Snapshot();
        Assert.True(expected == actual, $"{at}: expected\n{expected}\ntransformed\n{actual}");

        ScoreResult expectedScore = score(original.Score());
        ScoreResult actualScore = transformed.Score();
        Assert.True(expectedScore == actualScore, $"{at}: score expected {expectedScore}, transformed {actualScore}.");
    }

    private IGoEngine? TryLoad(RuleSet rules, PositionSnapshot position)
    {
        try
        {
            return Factory.Load(rules, position);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
