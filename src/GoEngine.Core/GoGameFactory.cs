namespace GoEngine.Core;

// Creates GoGame games. Internal for the same reason as GoGame, and made public with it in stage 8.
internal sealed class GoGameFactory : IGoEngineFactory
{
    public IGoEngine NewGame(RuleSet rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return new GoGame(rules, new PositionSnapshot(rules.Size, new PointState[rules.Size * rules.Size], Color.Black, 0, 0, 0));
    }

    public IGoEngine Load(RuleSet rules, PositionSnapshot position)
    {
        return new GoGame(rules, position);
    }
}
