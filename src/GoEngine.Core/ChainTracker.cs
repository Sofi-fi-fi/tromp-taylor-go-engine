using System.Collections.Frozen;

namespace GoEngine.Core;

// Chains and liberties of the stones on a board, kept up to date stone by stone. A chain is what
// Tromp's rules call a string: stones of one color connected through that color.
// Placement only colors a point and updates chains: deciding captures and suicide is
// MoveResolver's job, so a chain is allowed to reach zero liberties here.
// All state is the board coloring plus four per-point arrays, changed only by Place (color and
// arrays), Union (arrays) and RemoveChain (color of the removed stones, liberty sets of the
// neighbouring chains, and the removed chain's own liberty set), so a later undo journal can
// record exactly those writes.
internal sealed class ChainTracker
{
    private readonly Board _board;

    // Union-find parent; a root is its own parent. Only meaningful for occupied points.
    private readonly int[] _parent;

    // Stone count of the chain, for union by stone count; only meaningful at a root.
    private readonly int[] _stoneCount;

    // Circular linked list of chain members, so a whole chain can be walked (and later removed)
    // without scanning the board. Two rings merge by swapping one successor in each.
    private readonly int[] _next;

    // Liberty set of the chain; only non-null at a root. A set, not a counter, because one empty
    // point can touch the same chain from several sides and must count once.
    private readonly HashSet<int>?[] _liberties;

    public ChainTracker(int size, MoveJournal journal)
        : this(size)
    {
        _ = journal;
    }

    public ChainTracker(int size)
    {
        _board = new Board(size);
        int count = _board.PointCount;
        _parent = new int[count];
        _stoneCount = new int[count];
        _next = new int[count];
        _liberties = new HashSet<int>?[count];
    }

    // Read-only, so no caller can change a color behind the chain bookkeeping.
    public BoardView Board => new(_board);

    public void Place(int index, Color color)
    {
        if (_board[index] != PointState.Empty)
        {
            throw new InvalidOperationException($"Point {index} is already occupied.");
        }

        PointState own = color.ToPointState();
        _board[index] = own;
        _parent[index] = index;
        _stoneCount[index] = 1;
        _next[index] = index;
        _liberties[index] = [];

        int root = index;
        foreach (int n in _board.Neighbours(index))
        {
            PointState state = _board[n];
            if (state == PointState.Empty)
            {
                // Into the current root's set: after a union the new stone's own set is dropped.
                LibertySet(root).Add(n);
            }
            else if (state == own)
            {
                // Several neighbours may belong to one chain; joining it again would corrupt
                // its stone count and split its member ring.
                int other = Root(n);
                if (other != root)
                {
                    root = Union(root, other);
                }
            }
            else
            {
                LibertySet(Root(n)).Remove(index);
            }
        }

        // The point was a liberty of every own chain just joined.
        LibertySet(root).Remove(index);
    }

    // No path compression: it would rewrite parents on reads, and undo would have to reverse
    // those hidden writes. Union by stone count alone keeps trees at most log2(N*N) deep.
    public int Root(int index)
    {
        if (_board[index] == PointState.Empty)
        {
            throw new InvalidOperationException($"Point {index} has no stone.");
        }

        while (_parent[index] != index)
        {
            index = _parent[index];
        }

        return index;
    }

    public IEnumerable<int> Members(int index)
    {
        if (_board[index] == PointState.Empty)
        {
            yield break;
        }

        int current = index;
        do
        {
            yield return current;
            current = _next[current];
        }
        while (current != index);
    }

    // A copy, so a kept result never changes; the move path uses LibertyCount and copies nothing.
    public IReadOnlySet<int> Liberties(int index)
    {
        if (_board[index] == PointState.Empty)
        {
            return FrozenSet<int>.Empty;
        }

        return new HashSet<int>(LibertySet(Root(index)));
    }

    public int LibertyCount(int index)
    {
        return _board[index] == PointState.Empty ? 0 : LibertySet(Root(index)).Count;
    }

    public ChainTrackerState CaptureState()
    {
        PointState[] points = new PointState[_board.PointCount];
        for (int i = 0; i < points.Length; i++)
        {
            points[i] = _board[i];
        }

        return new ChainTrackerState(
            _board.Size,
            points,
            [.. _parent],
            [.. _stoneCount],
            [.. _next],
            [.. _liberties.Select(set => set is null ? null : set.Order().ToArray())]);
    }

    // Removes the whole chain containing index and returns its stone count.
    public int RemoveChain(int index)
    {
        int root = Root(index);

        // Two walks of the ring, which stays intact: first empty every stone, then give the
        // freed points to the neighbours. Emptying first means a removed neighbour is skipped,
        // and the liberty sets add each freed point to a chain once however many removed
        // stones it touches.
        int removed = 0;
        int current = index;
        do
        {
            _board[current] = PointState.Empty;
            removed++;
            current = _next[current];
        }
        while (current != index);

        do
        {
            foreach (int n in _board.Neighbours(current))
            {
                if (_board[n] != PointState.Empty)
                {
                    LibertySet(Root(n)).Add(current);
                }
            }

            current = _next[current];
        }
        while (current != index);

        // Parent, stone count and ring entries of freed points are left stale; every read checks
        // the board first. Undo journal: Place overwrites a point's parent, stone count, next and
        // liberties, so save the old values before it does, or undoing a capture cannot restore them.
        _liberties[root] = null;
        return removed;
    }

    // Joins two distinct roots; the larger chain's root stays root and keeps its liberty set.
    private int Union(int a, int b)
    {
        (int large, int small) = _stoneCount[a] >= _stoneCount[b] ? (a, b) : (b, a);

        _parent[small] = large;
        _stoneCount[large] += _stoneCount[small];
        LibertySet(large).UnionWith(LibertySet(small));
        _liberties[small] = null;
        (_next[large], _next[small]) = (_next[small], _next[large]);

        return large;
    }

    // Every caller passes a root, which always has a set; a null here means corrupted bookkeeping.
    private HashSet<int> LibertySet(int root)
    {
        return _liberties[root] ?? throw new InvalidOperationException($"Point {root} has no liberty set.");
    }
}
