namespace GoEngine.Core;

/// <summary>Area score after the players agree which chains are dead and remove them.</summary>
/// <remarks>
/// Works on a snapshot, not an engine, so every engine's position is scored the same way. The removed stones
/// are not captures: the snapshot's removed-stone counters are not part of the score.
/// </remarks>
public static class DeadStoneMarker
{
    /// <summary>
    /// Checks a marking against the parameter rules of <see cref="Score"/> without scoring it: throws exactly what
    /// <see cref="Score"/> throws.
    /// </summary>
    /// <remarks>
    /// Checked in this order: <see langword="null"/> arguments, size, a chain without liberties, suicide, then each
    /// point in collection order (off the board, empty, partly marked, pass-alive).
    /// </remarks>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">An argument breaks its rule; the message names the first bad point.</exception>
    public static void Validate(RuleSet rules, PositionSnapshot position, IReadOnlyCollection<Point> deadStones)
    {
        Load(rules, position, deadStones);
    }

    /// <summary>Scores <paramref name="position"/> with the chains of <paramref name="deadStones"/> removed.</summary>
    /// <remarks>
    /// Pass-alive chains are found with Benson's algorithm, whose result holds only when suicide is forbidden.
    /// </remarks>
    /// <param name="rules">
    /// Its <see cref="RuleSet.Size"/> equals the size of <paramref name="position"/>; its komi is used. Suicide
    /// is forbidden unless <paramref name="deadStones"/> is empty.
    /// </param>
    /// <param name="position">The position to score, without a chain without liberties; not changed.</param>
    /// <param name="deadStones">
    /// Stones on the board forming whole chains, of either color, none of them pass-alive (capturable by no
    /// sequence of opponent moves while their owner passes); duplicates are ignored, and an empty collection
    /// gives the ordinary area score.
    /// </param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">An argument breaks its rule; the message names the first bad point.</exception>
    public static ScoreResult Score(RuleSet rules, PositionSnapshot position, IReadOnlyCollection<Point> deadStones)
    {
        (ChainTracker tracker, HashSet<int> marked) = Load(rules, position, deadStones);
        BoardView board = tracker.Board;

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

    // The checks of Validate, in its documented order; returns the loaded tracker and the marked points so Score
    // does not load the position twice.
    private static (ChainTracker Tracker, HashSet<int> Marked) Load(
        RuleSet rules, PositionSnapshot position, IReadOnlyCollection<Point> deadStones)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(position);
        ArgumentNullException.ThrowIfNull(deadStones);
        if (rules.Size != position.Size)
        {
            throw new ArgumentException($"The position is {position.Size}x{position.Size}, the rules {rules.Size}x{rules.Size}.", nameof(position));
        }

        // A tracker of its own: chains come from the one chain implementation, and the removal in Score never
        // touches an engine or the snapshot.
        ChainTracker tracker = new(position.Size);
        BoardView board = tracker.Board;
        tracker.Load(position);

        // Refused as the engines' load refuses it: no game reaches such a chain, and Benson's analysis needs
        // every chain to have a liberty.
        if (tracker.FirstChainWithoutLiberties() is int bare)
        {
            Point p = board.PointAt(bare);
            throw new ArgumentException($"The chain at ({p.X}, {p.Y}) has no liberties.", nameof(position));
        }

        // Benson's algorithm assumes the opponent cannot play suicide; with suicide allowed a chain it calls
        // pass-alive can be captured, so the guard below would refuse markings that are correct.
        if (deadStones.Count > 0 && rules.AllowSuicide)
        {
            throw new ArgumentException(
                "Dead stones cannot be marked with suicide allowed: Benson's result holds only when suicide is forbidden.",
                nameof(rules));
        }

        // A pass-alive chain cannot be captured even if its owner only passes, so it cannot be dead. Judged on
        // the position as given, once per color, so one marked chain never makes another markable.
        HashSet<Point> passAlive = deadStones.Count == 0
            ? []
            : [.. BensonAnalyzer.PassAliveStones(position, Color.Black), .. BensonAnalyzer.PassAliveStones(position, Color.White)];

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

            if (passAlive.Contains(p))
            {
                throw new ArgumentException($"The chain at ({p.X}, {p.Y}) is unconditionally alive and cannot be marked dead.", nameof(deadStones));
            }
        }

        return (tracker, marked);
    }
}
