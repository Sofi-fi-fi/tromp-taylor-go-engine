namespace GoEngine.Core;

/// <summary>Area score after the players agree which chains are dead and remove them.</summary>
/// <remarks>
/// Works on a snapshot, not an engine, so every engine's position is scored the same way. The removed stones
/// are not captures: the snapshot's removed-stone counters are not part of the score.
/// </remarks>
public static class DeadStoneMarker
{
    /// <summary>Throws exactly what <see cref="Score"/> throws for the same arguments, without scoring.</summary>
    public static void Validate(RuleSet rules, PositionSnapshot position, IReadOnlyCollection<Point> deadStones)
    {
        throw new NotImplementedException();
    }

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
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(position);
        ArgumentNullException.ThrowIfNull(deadStones);
        if (rules.Size != position.Size)
        {
            throw new ArgumentException($"The position is {position.Size}x{position.Size}, the rules {rules.Size}x{rules.Size}.", nameof(position));
        }

        // A tracker of its own: chains come from the one chain implementation, and the removal below never
        // touches an engine or the snapshot.
        ChainTracker tracker = new(position.Size);
        BoardView board = tracker.Board;
        tracker.Load(position);

        // The whole set first, so a chain is judged whole however its stones are spread over the collection;
        // then the points in collection order, so the message names the first bad one.
        HashSet<int> marked = [.. deadStones.Where(p => board.Contains(p) && position[p] != PointState.Empty).Select(board.IndexOf)];
        foreach (Point p in deadStones)
        {
            if (!board.Contains(p))
            {
                throw new ArgumentException($"The point ({p.X}, {p.Y}) is off the board.", nameof(deadStones));
            }

            int index = board.IndexOf(p);
            if (board[index] == PointState.Empty)
            {
                throw new ArgumentException($"The point ({p.X}, {p.Y}) is empty.", nameof(deadStones));
            }

            if (!tracker.Members(index).All(marked.Contains))
            {
                throw new ArgumentException($"The chain at ({p.X}, {p.Y}) is only partly marked.", nameof(deadStones));
            }
        }

        // Not captures: nothing here reads or writes removed-stone counters.
        foreach (int index in marked)
        {
            if (board[index] != PointState.Empty)
            {
                tracker.RemoveChain(index);
            }
        }

        // The same scorer as the engines, so marking adds removal only and no second scoring rule.
        return new AreaScorer(board).Score(rules.Komi);
    }
}
