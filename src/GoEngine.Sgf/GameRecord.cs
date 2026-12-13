using GoEngine.Core;

namespace GoEngine.Sgf;

/// <summary>
/// A game as SGF stores it: the rules, the start position (a fixed handicap or a setup) and the moves of
/// the main line, compared by value.
/// </summary>
/// <remarks>
/// Moves are not checked against the rules (occupied points, superko): <see cref="Replay"/> lets
/// the engine judge them. A class, not a positional record, which would compare the move list by reference.
/// </remarks>
public sealed class GameRecord : IEquatable<GameRecord>
{
    /// <param name="rules">The rules of the game.</param>
    /// <param name="moves">Moves with a defined color and, unless a pass, a point on the board.</param>
    /// <param name="handicap">
    /// <c>0</c> for none, otherwise a stone count <see cref="Core.Handicap.FixedPoints"/> accepts for the board size.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">A move or the handicap breaks these rules.</exception>
    public GameRecord(RuleSet rules, IEnumerable<GameMove> moves, int handicap = 0)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(moves);

        GameMove[] copy = CopyMoves(rules, moves);

        if (handicap != 0)
        {
            try
            {
                _ = Core.Handicap.FixedPoints(rules.Size, handicap);
            }
            catch (ArgumentOutOfRangeException e)
            {
                // A record that cannot be written or replayed must not exist; the caller's argument is named.
                throw new ArgumentOutOfRangeException(nameof(handicap), handicap, e.Message);
            }
        }

        Rules = rules;
        Moves = Array.AsReadOnly(copy);
        Handicap = handicap;
    }

    /// <param name="rules">The rules of the game.</param>
    /// <param name="setup">
    /// The position before the first move: the size of <paramref name="rules"/>, no passes, no removed
    /// stones, and a liberty for every chain.
    /// </param>
    /// <param name="moves">Moves with a defined color and, unless a pass, a point on the board.</param>
    /// <exception cref="ArgumentException"><paramref name="setup"/> breaks these rules.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A move breaks these rules.</exception>
    public GameRecord(RuleSet rules, PositionSnapshot setup, IEnumerable<GameMove> moves)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(moves);

        GameMove[] copy = CopyMoves(rules, moves);

        if (setup.Size != rules.Size)
        {
            throw new ArgumentException($"The setup is not {rules.Size}x{rules.Size}.", nameof(setup));
        }

        // A start position has no history: passes and removed stones would belong to moves SGF does not hold.
        if (setup.ConsecutivePasses != 0 || setup.BlackStonesRemoved != 0 || setup.WhiteStonesRemoved != 0)
        {
            throw new ArgumentException("A setup has no passes and no removed stones.", nameof(setup));
        }

        try
        {
            // One implementation of the liberty rule, in Core: loading checks that every chain has a liberty.
            _ = new GoGameFactory().Load(rules, setup);
        }
        catch (ArgumentException e)
        {
            throw new ArgumentException(e.Message, nameof(setup), e);
        }

        Rules = rules;
        Moves = Array.AsReadOnly(copy);

        // An empty board with Black to move is a new game; storing it as null gives a record one
        // representation, so it equals the record without a setup and SGF round trips compare equal.
        Setup = setup == new GoGameFactory().NewGame(rules).Snapshot() ? null : setup;
    }

    /// <summary>The rules of the game.</summary>
    public RuleSet Rules { get; }

    /// <summary>
    /// The position before the first move; <see langword="null"/> for an empty board with Black to move
    /// or a fixed <see cref="Handicap"/>, which never applies together with a setup.
    /// </summary>
    public PositionSnapshot? Setup { get; }

    /// <summary>The moves in playing order.</summary>
    public IReadOnlyList<GameMove> Moves { get; }

    /// <summary>Fixed handicap stones placed before the first move; <c>0</c> for none.</summary>
    public int Handicap { get; }

    /// <summary>
    /// A new game for <see cref="Rules"/>, or its <see cref="Setup"/> or handicap position loaded, ready for
    /// <see cref="Replay"/>.
    /// </summary>
    public IGoEngine CreateEngine(IGoEngineFactory factory)
    {
        ArgumentNullException.ThrowIfNull(factory);

        // Loaded, so the start position is the engine's first superko entry and Undo stops there.
        if (Setup is not null)
        {
            return factory.Load(Rules, Setup);
        }

        return Handicap == 0
            ? factory.NewGame(Rules)
            : factory.Load(Rules, Core.Handicap.CreatePosition(Rules, Handicap));
    }

    /// <summary>
    /// Plays every move with its own color on <paramref name="engine"/>, stopping after the first
    /// rejected one.
    /// </summary>
    /// <remarks>
    /// The engine's own komi, suicide rule and position apply; whether they match the record is left to the
    /// caller. <see cref="CreateEngine"/> gives an engine that does.
    /// </remarks>
    /// <param name="engine">An engine for a board of <see cref="Rules"/>' size.</param>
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
        return other is not null
            && Rules.Equals(other.Rules)
            && Handicap == other.Handicap
            && Setup == other.Setup
            && Moves.SequenceEqual(other.Moves);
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
        hash.Add(Handicap);
        hash.Add(Setup);
        foreach (GameMove move in Moves)
        {
            hash.Add(move);
        }

        return hash.ToHashCode();
    }

    private static GameMove[] CopyMoves(RuleSet rules, IEnumerable<GameMove> moves)
    {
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

        return copy;
    }
}
