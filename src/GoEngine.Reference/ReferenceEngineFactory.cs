using GoEngine.Core;

namespace GoEngine.Reference;

/// <summary>Creates <see cref="ReferenceEngine"/> games.</summary>
public sealed class ReferenceEngineFactory : IGoEngineFactory
{
    /// <inheritdoc/>
    public IGoEngine NewGame(RuleSet rules)
    {
        return new ReferenceEngine(rules);
    }

    /// <inheritdoc/>
    public IGoEngine Load(RuleSet rules, PositionSnapshot position)
    {
        return new ReferenceEngine(rules, position);
    }
}
