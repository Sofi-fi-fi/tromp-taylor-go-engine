namespace GoEngine.Core;

/// <summary>Area score after the players agree which chains are dead and remove them.</summary>
/// <remarks>
/// Works on a snapshot, not an engine, so every engine's position is scored the same way. The removed stones
/// are not captures: the snapshot's removed-stone counters are not part of the score.
/// </remarks>
public static class DeadStoneMarker
{
    /// <summary>Scores <paramref name="position"/> with the chains of <paramref name="deadStones"/> removed.</summary>
    /// <param name="rules">Its <see cref="RuleSet.Size"/> equals the size of <paramref name="position"/>; its komi is used.</param>
    /// <param name="position">The position to score; not changed.</param>
    /// <param name="deadStones">
    /// Stones on the board forming whole chains, of either color; duplicates are ignored, and an empty collection
    /// gives the ordinary area score.
    /// </param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">
    /// The sizes differ, or a point of <paramref name="deadStones"/> breaks its rule; the message names the first.
    /// </exception>
    public static ScoreResult Score(RuleSet rules, PositionSnapshot position, IReadOnlyCollection<Point> deadStones)
    {
        throw new NotImplementedException();
    }
}
