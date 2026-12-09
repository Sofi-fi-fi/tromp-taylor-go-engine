using FsCheck;
using FsCheck.Fluent;
using GoEngine.Core;
using GoEngine.Tests.Core.Superko;
using GoEngine.Tests.Support;
using Xunit;

namespace GoEngine.Tests.Core.Scoring;

public class ScorePropertyTests
{
    private const int MaxSize = 9;

    // SC1: every point counts exactly once, for Black, for White or for no one.
    [SeededProperty]
    public Property RandomGames_AreasAndNeutralCoverTheBoard()
    {
        return Prop.ForAll(RandomGames.ArbitraryWithStart(MaxSize), game =>
        {
            GoGame core = RandomGames.StartCore(game, ZobristTable.Default);
            AssertCoversBoard(core, game.Size, "Start");
            for (int step = 0; step < game.Actions.Length; step++)
            {
                RandomGames.Apply(core, game.Actions[step]);
                AssertCoversBoard(core, game.Size, $"Step {step} ({game.Actions[step]})");
            }
        });
    }

    private static void AssertCoversBoard(GoGame core, int size, string at)
    {
        ScoreResult score = core.Score();
        int total = score.BlackArea + score.WhiteArea + score.NeutralPoints;
        Assert.True(total == size * size, $"{at}: {score} covers {total} of {size * size} points.");
    }
}
