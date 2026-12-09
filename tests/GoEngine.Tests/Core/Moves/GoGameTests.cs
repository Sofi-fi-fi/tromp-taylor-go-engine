using GoEngine.Core;
using GoEngine.Tests.Support;
using Xunit;

namespace GoEngine.Tests.Core.Moves;

public class GoGameTests
{
    // Catches: load writes kept in the journal, which Undo never reaches and which grow memory for the whole game.
    [Fact]
    public void Load_LeavesJournalEmpty()
    {
        PositionSnapshot position = Diagram.Parse(
            "XX.O.",
            "X..O.",
            ".....",
            "..XO.",
            ".....");

        GoGame game = new(RuleSet.CreateForTests(5), position);

        Assert.Equal(0, game.Journal.Mark());
    }
}
