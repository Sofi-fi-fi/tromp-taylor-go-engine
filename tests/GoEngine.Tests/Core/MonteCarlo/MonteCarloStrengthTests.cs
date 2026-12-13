using GoEngine.Core;
using GoEngine.Tests.Support;
using Xunit;

namespace GoEngine.Tests.Core.MonteCarlo;

public class MonteCarloStrengthTests
{
    private const int Size = 5;

    private const int Games = 50;

    // Measured: 50 wins of 50 with each color. A player no better than random wins about 25.
    private const int MinWins = 40;

    private const int Playouts = 200;

    private const int MoveCap = 10 * Size * Size;

    // Small, so that komi does not decide games between players of different strength.
    private const decimal Komi = 0.5m;

    private static readonly GoGameFactory Factory = new();

    // Heavy: 50 full games per color, about 8 s in all.
    [Theory]
    [InlineData(Color.Black)]
    [InlineData(Color.White)]
    [Trait(TestCategory.Name, TestCategory.Heavy)]
    public void MonteCarlo_BeatsTheRandomPlayer(Color monteCarlo)
    {
        int wins = Enumerable.Range(0, Games).Count(seed => Winner(monteCarlo, seed) == monteCarlo);

        Assert.True(wins >= MinWins, $"Monte Carlo as {monteCarlo} won {wins} of {Games}, expected at least {MinWins}");
    }

    private static Color? Winner(Color monteCarlo, int seed)
    {
        RuleSet rules = RuleSet.CreateForTests(Size, komi: Komi);
        IGoEngine game = Factory.NewGame(rules);
        var strong = new MonteCarloMovePicker(Factory, Playouts);
        var randomPlayer = new MonteCarloMovePicker(Factory, 0);
        var random = new Random(seed);
        Color mover = Color.Black;
        int passes = 0;
        for (int moves = 0; passes < 2 && moves < MoveCap; moves++)
        {
            MonteCarloMovePicker picker = mover == monteCarlo ? strong : randomPlayer;
            Point? choice = picker.Choose(game, rules, mover, Komi, random);
            MoveResult result = choice is { } point ? game.Play(point, mover) : game.Pass(mover);

            Assert.True(result.IsOk, $"seed {seed}, move {moves}: {mover} {choice} gave {result.Status}");
            passes = choice is null ? passes + 1 : 0;
            mover = mover.Opposite();
        }

        return game.Score().Winner;
    }
}
