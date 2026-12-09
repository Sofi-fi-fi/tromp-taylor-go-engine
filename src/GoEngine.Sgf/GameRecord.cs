using GoEngine.Core;

namespace GoEngine.Sgf;

/// <summary>A game as SGF stores it: the rules and the moves of the main line, compared by value.</summary>
/// <remarks>
/// Moves are not checked against the rules (occupied points, superko): <see cref="Replay"/> lets
/// the engine judge them. A class, not a positional record, which would compare the move list by reference.
/// </remarks>
public sealed class GameRecord : IEquatable<GameRecord>
{
    /// <param name="rules">The rules of the game.</param>
    /// <param name="moves">Moves with a defined color and, unless a pass, a point on the board.</param>
    /// <exception cref="ArgumentOutOfRangeException">A move breaks these rules.</exception>
    public GameRecord(RuleSet rules, IEnumerable<GameMove> moves)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(moves);

        GameMove[] copy = moves.ToArray();
        foreach (GameMove move in copy)
        {
            if (!Enum.IsDefined(move.Color))
            {
                throw new ArgumentOutOfRangeException(nameof(moves), move.Color, "Undefined color.");
            }

            // An off-board point has no SGF coordinate, so such a record could not be written.
            if (move.Point is Point point
                && (point.X < 0 || point.X >= rules.Size || point.Y < 0 || point.Y >= rules.Size))
            {
                throw new ArgumentOutOfRangeException(nameof(moves), point, "The point is outside the board.");
            }
        }

        Rules = rules;
        Moves = Array.AsReadOnly(copy);
    }

    /// <summary>The rules of the game.</summary>
    public RuleSet Rules { get; }

    /// <summary>The moves in playing order.</summary>
    public IReadOnlyList<GameMove> Moves { get; }

    /// <summary>
    /// Plays every move with its own color on <paramref name="engine"/>, stopping after the first
    /// rejected one.
    /// </summary>
    /// <param name="engine">An engine for a board of <see cref="Rules"/>' size, usually a new game.</param>
    /// <returns>One result per move played, the rejected one last if any.</returns>
    /// <exception cref="ArgumentException">The engine's board has another size.</exception>
    public IReadOnlyList<MoveResult> Replay(IGoEngine engine)
    {
        ArgumentNullException.ThrowIfNull(engine);
        // Only the size is visible through IGoEngine; komi and the suicide rule are the caller's.
        if (engine.Snapshot().Size != Rules.Size)
        {
            throw new ArgumentException($"The engine's board is not {Rules.Size}x{Rules.Size}.", nameof(engine));
        }

        var results = new List<MoveResult>(Moves.Count);
        foreach (GameMove move in Moves)
        {
            MoveResult result = move.Point is Point point ? engine.Play(point, move.Color) : engine.Pass(move.Color);
            results.Add(result);
            if (!result.IsOk)
            {
                break;
            }
        }

        return results;
    }

    /// <inheritdoc/>
    public bool Equals(GameRecord? other)
    {
        return other is not null && Rules.Equals(other.Rules) && Moves.SequenceEqual(other.Moves);
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj)
    {
        return Equals(obj as GameRecord);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Rules);
        foreach (GameMove move in Moves)
        {
            hash.Add(move);
        }

        return hash.ToHashCode();
    }
}
