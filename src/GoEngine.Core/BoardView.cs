namespace GoEngine.Core;

// Read-only access to a Board, handed out by ChainTracker. A struct rather than an interface: an
// interface reference can be cast back to Board and written to, a struct holding it privately cannot.
internal readonly struct BoardView
{
    public BoardView(Board board)
    {
        throw new NotImplementedException();
    }

    public int Size => throw new NotImplementedException();

    public int PointCount => throw new NotImplementedException();

    public PointState this[int index] => throw new NotImplementedException();

    public int IndexOf(Point point)
    {
        throw new NotImplementedException();
    }

    public Point PointAt(int index)
    {
        throw new NotImplementedException();
    }

    public bool Contains(Point point)
    {
        throw new NotImplementedException();
    }

    public ReadOnlySpan<int> Neighbours(int index)
    {
        throw new NotImplementedException();
    }
}
