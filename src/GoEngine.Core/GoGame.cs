namespace GoEngine.Core;

/// <summary>The production <see cref="IGoEngine"/>, created through <see cref="GoGameFactory"/>.</summary>
public sealed class GoGame : IGoEngine
{
    private readonly RuleSet _rules;
    private readonly MoveJournal _journal = new();
    private readonly ChainTracker _tracker;
    private readonly GameState _state;
    private readonly MoveResolver _resolver;
    private readonly ZobristTable _keys;
    private readonly SuperkoHistory _history;
    private readonly AreaScorer _scorer;

    // Journal marks taken before each accepted Play or Pass; Undo rolls back to the latest. Empty after
    // loading, so Undo stops at the loaded position.
    private readonly Stack<int> _undoMarks = new();

    // The constructors stay internal: GoGameFactory is the one public way in, so callers depend on the
    // IGoEngineFactory contract only.
    internal GoGame(RuleSet rules, PositionSnapshot position)
        : this(rules, position, ZobristTable.Default)
    {
    }

    // Tests pass key tables with few bits, so colorings collide on almost every move.
    internal GoGame(RuleSet rules, PositionSnapshot position, ZobristTable keys)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(position);
        if (position.Size != rules.Size)
        {
            throw new ArgumentException("The position size differs from the rule set size.", nameof(position));
        }

        _rules = rules;
        _keys = keys;
        _tracker = new ChainTracker(rules.Size, _journal, keys);
        BoardView board = _tracker.Board;
        for (int i = 0; i < board.PointCount; i++)
        {
            PointState state = position[board.PointAt(i)];
            if (state != PointState.Empty)
            {
                _tracker.Place(i, state == PointState.Black ? Color.Black : Color.White);
            }
        }

        // A chain without liberties cannot arise in a game; accepting one would make every later
        // capture and suicide decision start from an impossible board.
        for (int i = 0; i < board.PointCount; i++)
        {
            if (board[i] != PointState.Empty && _tracker.LibertyCount(i) == 0)
            {
                Point p = board.PointAt(i);
                throw new ArgumentException($"The chain at ({p.X}, {p.Y}) has no liberties.", nameof(position));
            }
        }

        // The starting position, empty or loaded, is the first history entry: its own coloring may not recur.
        // Added before the journal is cleared, so Undo can never remove it.
        _history = new SuperkoHistory(_journal);
        _history.Add(_tracker.Hash, board.Coloring);

        // The load reuses Place, the one code path that keeps the union-find and liberty sets consistent, and
        // then drops its journal entries instead of having a second, unjournaled Place. Undo never goes back past
        // the loaded position, so those entries would only hold memory for the whole game.
        _journal.Clear();

        _state = new GameState(
            _journal, position.ToMove, position.ConsecutivePasses, position.BlackStonesRemoved, position.WhiteStonesRemoved);
        _resolver = new MoveResolver(_tracker, _state, rules);
        _scorer = new AreaScorer(board);
    }

    // For internal tests: the hidden state behind the contract, so a test can compare it exactly. Internal,
    // because these objects are mutable and a public caller could change the game behind its rules.
    internal MoveJournal Journal => _journal;

    internal ChainTracker Tracker => _tracker;

    internal GameState State => _state;

    internal SuperkoHistory History => _history;

    internal ZobristTable Keys => _keys;

    /// <inheritdoc/>
    public MoveResult Play(Point point)
    {
        return Play(point, _state.ToMove);
    }

    /// <inheritdoc/>
    public MoveResult Play(Point point, Color color)
    {
        ThrowIfUndefined(color);

        // The only rollback of a rejected move: MoveResolver may leave a rejected move's writes behind, so a new
        // rejection branch cannot forget to undo them.
        int mark = _journal.Mark();
        MoveResult result = _resolver.Play(point, color);

        // Superko last, as IGoEngine orders the checks, on the coloring after both removals: the resolver has
        // already played the move, captures and allowed suicide included, so the board is the coloring to judge.
        // Only an accepted Play is recorded; its entry is journaled, so Undo removes exactly it.
        BoardView board = _tracker.Board;
        if (result.IsOk)
        {
            if (_history.Contains(_tracker.Hash, board.Coloring))
            {
                result = MoveResult.Rejected(MoveStatus.Superko);
            }
            else
            {
                _history.Add(_tracker.Hash, board.Coloring);
            }
        }

        if (result.IsOk)
        {
            _undoMarks.Push(mark);
        }
        else
        {
            _journal.RollbackTo(mark);
        }

        return result;
    }

    /// <inheritdoc/>
    public MoveResult Pass()
    {
        return Pass(_state.ToMove);
    }

    /// <inheritdoc/>
    public MoveResult Pass(Color color)
    {
        ThrowIfUndefined(color);
        if (_state.IsOver)
        {
            return MoveResult.Rejected(MoveStatus.GameOver);
        }

        _undoMarks.Push(_journal.Mark());
        _state.RecordPass(color);
        return MoveResult.Success(0);
    }

    /// <inheritdoc/>
    public bool Undo()
    {
        if (_undoMarks.Count == 0)
        {
            return false;
        }

        _journal.RollbackTo(_undoMarks.Pop());
        return true;
    }

    /// <inheritdoc/>
    public ScoreResult Score()
    {
        return _scorer.Score(_rules.Komi);
    }

    /// <inheritdoc/>
    public PositionSnapshot Snapshot()
    {
        // Board indices and snapshot coloring share the RowMajor layout.
        BoardView board = _tracker.Board;
        PointState[] coloring = new PointState[board.PointCount];
        for (int i = 0; i < coloring.Length; i++)
        {
            coloring[i] = board[i];
        }

        return new PositionSnapshot(
            _rules.Size, coloring, _state.ToMove, _state.ConsecutivePasses, _state.BlackStonesRemoved, _state.WhiteStonesRemoved);
    }

    /// <inheritdoc/>
    public IReadOnlySet<Point> GetChain(Point point)
    {
        BoardView board = _tracker.Board;
        return new HashSet<Point>(_tracker.Members(IndexOf(point)).Select(board.PointAt));
    }

    /// <inheritdoc/>
    public IReadOnlySet<Point> GetLiberties(Point point)
    {
        BoardView board = _tracker.Board;
        return new HashSet<Point>(_tracker.Liberties(IndexOf(point)).Select(board.PointAt));
    }

    private static void ThrowIfUndefined(Color color)
    {
        if (!Enum.IsDefined(color))
        {
            throw new ArgumentOutOfRangeException(nameof(color), color, "Undefined color.");
        }
    }

    private int IndexOf(Point point)
    {
        // Board.IndexOf names its own parameter "point" too, so callers see the contract's ParamName.
        return _tracker.Board.IndexOf(point);
    }
}
