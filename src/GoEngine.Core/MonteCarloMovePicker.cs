namespace GoEngine.Core;

/// <summary>Chooses a move by flat Monte Carlo playouts.</summary>
public sealed class MonteCarloMovePicker
{
    /// <summary>Creates a picker that loads playout games from <paramref name="factory"/>.</summary>
    public MonteCarloMovePicker(IGoEngineFactory factory, int playouts)
    {
        throw new NotImplementedException();
    }

    /// <summary>Chooses a move for <paramref name="color"/>, or <see langword="null"/> to pass.</summary>
    public Point? Choose(IGoEngine game, RuleSet rules, Color color, decimal komi, Random random)
    {
        throw new NotImplementedException();
    }

    internal static double Outcome(decimal blackArea, decimal whiteArea, decimal komi, Color color)
    {
        throw new NotImplementedException();
    }
}
