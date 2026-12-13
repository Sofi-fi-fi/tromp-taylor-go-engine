namespace GoEngine.Core;

/// <summary>Creates <see cref="IGoEngine"/> games of one implementation.</summary>
/// <remarks>
/// A loaded position stands in for a game whose history is unknown: its coloring is the first
/// superko entry, <see cref="IGoEngine.Undo"/> stops at it (returns <see langword="false"/>), and a
/// position with <see cref="PositionSnapshot.PassesToEndGame"/> passes is a finished game. Whether a real game
/// could have led to its passes and removed-stone counts is left to the caller.
/// </remarks>
public interface IGoEngineFactory
{
    /// <summary>Starts a game on an empty board with Black to move.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="rules"/> is <see langword="null"/>.</exception>
    IGoEngine NewGame(RuleSet rules);

    /// <summary>Starts a game from <paramref name="position"/>.</summary>
    /// <param name="rules">The rules; their size must equal the position's.</param>
    /// <param name="position">A position in which every chain has a liberty, as no game can produce one without.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The sizes differ, or a chain has no liberty.</exception>
    IGoEngine Load(RuleSet rules, PositionSnapshot position);
}
