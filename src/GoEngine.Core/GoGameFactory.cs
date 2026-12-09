namespace GoEngine.Core;

/// <summary>Creates <see cref="GoGame"/> games.</summary>
public sealed class GoGameFactory : IGoEngineFactory
{
    /// <inheritdoc/>
    public IGoEngine NewGame(RuleSet rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return new GoGame(rules, new PositionSnapshot(rules.Size, new PointState[rules.Size * rules.Size], Color.Black, 0, 0, 0));
    }

    /// <inheritdoc/>
    public IGoEngine Load(RuleSet rules, PositionSnapshot position)
    {
        return new GoGame(rules, position);
    }
}
