namespace GoEngine.Core;

// Mutable colouring of a square board. Points are int indices in RowMajor layout, the same as
// PositionSnapshot. Ints rather than Point keep ChainTracker's union-find arrays flat and indexable.
internal sealed class Board : IEquatable<Board>
{
    // Neighbour lists depend only on the size, so they are built once per size and shared by all
    // boards: Clone copies only the colouring, and the hot path does no bounds arithmetic.
    private static readonly int[][][] NeighbourTable = BuildNeighbourTable();

    private readonly PointState[] _points;
    private readonly int[][] _neighbours;

    public Board(int size)
    {
        // The same range as RuleSet.CreateForTests: a board exists for every rule set and no other.
        ArgumentOutOfRangeException.ThrowIfLessThan(size, RuleSet.MinTestSize);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(size, RuleSet.MaxSize);

        Size = size;
        _points = new PointState[size * size];
        _neighbours = NeighbourTable[size];
    }

    private Board(Board source)
    {
        Size = source.Size;
        _points = [.. source._points];
        _neighbours = source._neighbours;
    }

    public int Size { get; }

    public int PointCount => _points.Length;

    public PointState this[int index]
    {
        get => _points[index];
        set => _points[index] = value;
    }

    // Checked, so a wrong index can never silently name another point; callers that must report an
    // off-board move (MoveResolver) ask Contains first.
    public int IndexOf(Point point)
    {
        if (!Contains(point))
        {
            throw new ArgumentOutOfRangeException(nameof(point), point, "The point is outside the board.");
        }

        return RowMajor.Index(Size, point.X, point.Y);
    }

    public bool Contains(Point point)
    {
        return point.X >= 0 && point.X < Size && point.Y >= 0 && point.Y < Size;
    }

    public Point PointAt(int index)
    {
        return new Point(index % Size, index / Size);
    }

    // A span, so callers cannot change the shared list.
    public ReadOnlySpan<int> Neighbours(int index)
    {
        return _neighbours[index];
    }

    public Board Clone()
    {
        return new Board(this);
    }

    public bool Equals(Board? other)
    {
        return other is not null
            && Size == other.Size
            && _points.AsSpan().SequenceEqual(other._points);
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj)
    {
        return Equals(obj as Board);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(Size);
        foreach (PointState state in _points)
        {
            hash.Add(state);
        }

        return hash.ToHashCode();
    }

    private static int[][][] BuildNeighbourTable()
    {
        int[][][] table = new int[RuleSet.MaxSize + 1][][];
        for (int size = RuleSet.MinTestSize; size <= RuleSet.MaxSize; size++)
        {
            table[size] = new int[size * size][];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    List<int> neighbours = new(4);
                    if (y > 0)
                    {
                        neighbours.Add(RowMajor.Index(size, x, y - 1));
                    }

                    if (x > 0)
                    {
                        neighbours.Add(RowMajor.Index(size, x - 1, y));
                    }

                    if (x < size - 1)
                    {
                        neighbours.Add(RowMajor.Index(size, x + 1, y));
                    }

                    if (y < size - 1)
                    {
                        neighbours.Add(RowMajor.Index(size, x, y + 1));
                    }

                    table[size][RowMajor.Index(size, x, y)] = [.. neighbours];
                }
            }
        }

        return table;
    }
}
