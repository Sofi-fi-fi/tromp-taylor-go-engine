using GoEngine.Core;
using GoEngine.Reference;
using GoEngine.Tests.Support;
using Xunit;

namespace GoEngine.Tests.Core.Moves;

// Every legal 3x3 coloring, each color on every point and a pass for each color, Core against the
// Reference: with suicide forbidden and allowed (a single-stone suicide is then Superko against the loaded
// coloring), and loaded with no pass or one pass already made (a pass then ends the game). Each loaded coloring
// is scored by both engines too.
public class Exhaustive3x3Tests
{
    private const int Size = 3;

    // 3x3 colorings without a liberty-less chain, counted by an independent brute-force script.
    private const int LegalColorings = 12675;

    private static readonly PointState[] States = [PointState.Empty, PointState.Black, PointState.White];

    private static readonly Point[] AllPoints = [.. Enumerable.Range(0, Size * Size).Select(i => new Point(i % Size, i / Size))];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EveryMoveOnEveryLegalColoring_MatchesReference(bool allowSuicide)
    {
        Run(allowSuicide, 0);
    }

    // Heavy: about 11 s more, and no bug-lab defect is caught here but not without a pass. A pass ending the
    // game stays in the fast suite through MoveSequenceTests.
    [Theory]
    [Trait(TestCategory.Name, TestCategory.Heavy)]
    [InlineData(false)]
    [InlineData(true)]
    public void EveryMoveOnEveryLegalColoringAfterOnePass_MatchesReference(bool allowSuicide)
    {
        Run(allowSuicide, 1);
    }

    private static void Run(bool allowSuicide, int consecutivePasses)
    {
        RuleSet rules = RuleSet.CreateForTests(Size, allowSuicide: allowSuicide);
        GoGameFactory core = new();
        ReferenceEngineFactory reference = new();
        PointState[] coloring = new PointState[Size * Size];
        int legal = 0;

        for (int code = 0; code < 19683; code++)
        {
            for (int i = 0, rest = code; i < coloring.Length; i++, rest /= 3)
            {
                coloring[i] = States[rest % 3];
            }

            PositionSnapshot position = new(Size, coloring, Color.Black, consecutivePasses, 0, 0);
            IGoEngine? expected = TryLoad(reference, rules, position);
            IGoEngine? actual = TryLoad(core, rules, position);

            // Catches: a Core load that accepts a chain without liberties, or rejects a legal coloring.
            Assert.True((expected is null) == (actual is null), $"Load differs on {Diagram.Format(position)}.");
            if (expected is null || actual is null)
            {
                continue;
            }

            legal++;
            ScoreResult expectedScore = expected.Score();
            ScoreResult actualScore = actual.Score();
            Assert.True(expectedScore == actualScore, $"Score on {Diagram.Format(position)}: Reference {expectedScore}, Core {actualScore}.");

            foreach (Color color in new[] { Color.Black, Color.White })
            {
                foreach (Point p in AllPoints)
                {
                    Compare(expected, actual, e => e.Play(p, color), $"Play{p} {color} on {Diagram.Format(position)}");
                }

                Compare(expected, actual, e => e.Pass(color), $"Pass {color} on {Diagram.Format(position)}");
            }
        }

        // Catches: a Reference that rejects legal colorings, which would silently shrink this test.
        Assert.Equal(LegalColorings, legal);
    }

    // Both engines make the move, are compared, and undo it, so the next move starts from the loaded position.
    private static void Compare(IGoEngine expected, IGoEngine actual, Func<IGoEngine, MoveResult> move, string what)
    {
        MoveResult expectedResult = move(expected);
        MoveResult actualResult = move(actual);
        Assert.True(expectedResult == actualResult, $"{what}: Reference {expectedResult}, Core {actualResult}.");

        PositionSnapshot expectedSnapshot = expected.Snapshot();
        PositionSnapshot actualSnapshot = actual.Snapshot();
        Assert.True(expectedSnapshot == actualSnapshot, $"{what}: Reference\n{expectedSnapshot}\nCore\n{actualSnapshot}");
        foreach (Point p in AllPoints)
        {
            Assert.True(expected.GetChain(p).SetEquals(actual.GetChain(p)), $"{what}: GetChain{p} differs.");
            Assert.True(expected.GetLiberties(p).SetEquals(actual.GetLiberties(p)), $"{what}: GetLiberties{p} differs.");
        }

        if (expectedResult.IsOk)
        {
            Assert.True(expected.Undo() && actual.Undo(), $"{what}: Undo failed.");
        }
    }

    private static IGoEngine? TryLoad(IGoEngineFactory factory, RuleSet rules, PositionSnapshot position)
    {
        try
        {
            return factory.Load(rules, position);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
