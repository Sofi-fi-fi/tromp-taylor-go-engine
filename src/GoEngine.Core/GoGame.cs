namespace GoEngine.Core;

/// <summary>The production <see cref="IGoEngine"/>; created through <see cref="GoGameFactory"/>.</summary>
public sealed class GoGame : IGoEngine
{
    internal GoGame(RuleSet rules, PositionSnapshot position)
    {
        throw new NotImplementedException();
    }

    /// <inheritdoc/>
    public MoveResult Play(Point point)
    {
        throw new NotImplementedException();
    }

    /// <inheritdoc/>
    public MoveResult Play(Point point, Color color)
    {
        throw new NotImplementedException();
    }

    /// <inheritdoc/>
    public MoveResult Pass()
    {
        throw new NotImplementedException();
    }

    /// <inheritdoc/>
    public MoveResult Pass(Color color)
    {
        throw new NotImplementedException();
    }

    /// <inheritdoc/>
    public bool Undo()
    {
        throw new NotImplementedException();
    }

    /// <inheritdoc/>
    public ScoreResult Score()
    {
        throw new NotImplementedException();
    }

    /// <inheritdoc/>
    public PositionSnapshot Snapshot()
    {
        throw new NotImplementedException();
    }

    /// <inheritdoc/>
    public IReadOnlySet<Point> GetChain(Point point)
    {
        throw new NotImplementedException();
    }

    /// <inheritdoc/>
    public IReadOnlySet<Point> GetLiberties(Point point)
    {
        throw new NotImplementedException();
    }
}
