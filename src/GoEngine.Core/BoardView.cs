namespace GoEngine.Core;

// Read-only access to a Board, handed out by ChainTracker. A struct rather than an interface: an
// interface reference can be cast back to Board and written to, a struct holding it privately cannot.
internal readonly struct BoardView
{
    private readonly Board _board;

    public BoardView(Board board)
    {
        _board = board;
    }

    public int Size => _board.Size;

    public int PointCount => _board.PointCount;

    public ReadOnlySpan<PointState> Coloring => _board.Coloring;

    public PointState this[int index] => _board[index];

    public int IndexOf(Point point)
    {
        return _board.IndexOf(point);
    }

    public Point PointAt(int index)
    {
        return _board.PointAt(index);
    }

    public bool Contains(Point point)
    {
        return _board.Contains(point);
    }

    public ReadOnlySpan<int> Neighbours(int index)
    {
        return _board.Neighbours(index);
    }
}
