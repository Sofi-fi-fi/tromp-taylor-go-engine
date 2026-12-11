using GoEngine.Core;
using GoEngine.Reference;
using GoEngine.Tests.Support;
using Xunit;

namespace GoEngine.Tests.Core.Moves;

// Every legal 3x3 coloring through LoadedPositionCheck: with suicide forbidden and allowed (a single-stone suicide
// is then Superko against the loaded coloring), and loaded with no pass or one pass already made (a pass then
// ends the game).
public class Exhaustive3x3Tests
{
    private const int Size = 3;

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

        int count = ColoringEnumeration.Count(Size);
        for (int code = 0; code < count; code++)
        {
            ColoringEnumeration.Decode(code, coloring);
            PositionSnapshot position = new(Size, coloring, Color.Black, consecutivePasses, 0, 0);
            if (LoadedPositionCheck.Compare(reference, core, rules, position))
            {
                legal++;
            }
        }

        // Catches: a Reference that rejects legal colorings, which would silently shrink this test.
        Assert.Equal(ColoringEnumeration.Legal3x3, legal);
    }
}
