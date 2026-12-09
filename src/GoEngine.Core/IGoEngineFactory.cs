namespace GoEngine.Core;

/// <summary>Creates <see cref="IGoEngine"/> games of one implementation.</summary>
public interface IGoEngineFactory
{
    /// <summary>Starts a game on an empty board with Black to move.</summary>
    IGoEngine NewGame(RuleSet rules);

    /// <summary>Starts a game from <paramref name="position"/>.</summary>
    IGoEngine Load(RuleSet rules, PositionSnapshot position);
}
