namespace GoEngine.Core;

/// <summary>Creates <see cref="GoGame"/> games.</summary>
public sealed class GoGameFactory : IGoEngineFactory
{
    /// <inheritdoc/>
    public IGoEngine NewGame(RuleSet rules)
    {
        throw new NotImplementedException();
    }

    /// <inheritdoc/>
    public IGoEngine Load(RuleSet rules, PositionSnapshot position)
    {
        throw new NotImplementedException();
    }
}
