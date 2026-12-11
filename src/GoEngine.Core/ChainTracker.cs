using System.Collections.Frozen;

namespace GoEngine.Core;

// Chains and liberties of the stones on a board, kept up to date stone by stone. A chain is what
// Tromp's rules call a string: stones of one color connected through that color.
// Placement only colors a point and updates chains: deciding captures and suicide is
// MoveResolver's job, so a chain is allowed to reach zero liberties here.
// All state is the board coloring plus four per-point arrays, the liberty sets and the position hash. Every write to
// them goes through the MoveJournal, which records the old value first; no code here assigns them
// directly, so rolling the journal back to a mark restores the state exactly.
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

    // Zobrist hash of the coloring, in a one-slot array because the journal records array writes. Changed only
    // by SetPoint, together with the board point, so it always equals the hash from scratch of the coloring.
    private readonly ulong[] _hash = new ulong[1];

    private readonly ZobristTable _keys;

    private readonly MoveJournal _journal;

    public ChainTracker(int size)
        : this(size, new MoveJournal())
    {
    }

    public ChainTracker(int size, MoveJournal journal)
        : this(size, journal, ZobristTable.Default)
    {
    }

    // The board starts empty, whose hash from scratch is 0 (the XOR of no keys), so _hash needs no initial
    // computation; a loaded position is placed stone by stone and hashed through SetPoint like any move.
    public ChainTracker(int size, MoveJournal journal, ZobristTable keys)
    {
        _journal = journal;
        _board = new Board(size);
        int count = _board.PointCount;

        // Checked here: a missing key would otherwise throw only when a move reaches a far point.
        if (keys.PointCount < count)
        {
            throw new ArgumentException($"The key table covers {keys.PointCount} points, the board has {count}.", nameof(keys));
        }

        _keys = keys;
        _parent = new int[count];
        _stoneCount = new int[count];
        _next = new int[count];
        _liberties = new HashSet<int>?[count];
    }

    // Read-only, so no caller can change a color behind the chain bookkeeping.
    public BoardView Board => new(_board);

    public ulong Hash => _hash[0];

    public void Place(int index, Color color)
    {
        if (_board[index] != PointState.Empty)
        {
            throw new InvalidOperationException($"Point {index} is already occupied.");
        }

        PointState own = color.ToPointState();
        SetPoint(index, own);
        _journal.Set(_parent, index, index);
        _journal.Set(_stoneCount, index, 1);
        _journal.Set(_next, index, index);
        _journal.Set(_liberties, index, []);

        int root = index;
        foreach (int n in _board.Neighbours(index))
        {
            PointState state = _board[n];
            if (state == PointState.Empty)
            {
                // Into the current root's set: after a union the new stone's own set is dropped.
                _journal.Add(LibertySet(root), n);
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
                _journal.Remove(LibertySet(Root(n)), index);
            }
        }

        // The point was a liberty of every own chain just joined.
        _journal.Remove(LibertySet(root), index);
    }

    // Through Place, the one code path that keeps the union-find and liberty sets consistent, so every
    // write is journaled like a move's. A chain without liberties is placed as given: deciding whether it is
    // acceptable is the caller's job, through FirstChainWithoutLiberties.
    public void Load(PositionSnapshot position)
    {
        // Checked here: a smaller snapshot would load only part of the board without any error.
        if (position.Size != _board.Size)
        {
            throw new ArgumentException($"The position is {position.Size}x{position.Size}, the board {_board.Size}x{_board.Size}.", nameof(position));
        }

        for (int i = 0; i < _board.PointCount; i++)
        {
            PointState state = position[_board.PointAt(i)];
            if (state != PointState.Empty)
            {
                Place(i, state == PointState.Black ? Color.Black : Color.White);
            }
        }
    }

    // The point in board order whose chain has no liberties, so callers' messages name the same point.
    public int? FirstChainWithoutLiberties()
    {
        for (int i = 0; i < _board.PointCount; i++)
        {
            if (_board[i] != PointState.Empty && LibertyCount(i) == 0)
            {
                return i;
            }
        }

        return null;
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

    // In Core because it reads the private arrays; the checker that validates its result lives in the tests.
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
            SetPoint(current, PointState.Empty);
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
                    _journal.Add(LibertySet(Root(n)), current);
                }
            }

            current = _next[current];
        }
        while (current != index);

        // Parent, stone count and ring entries of freed points are left stale; every read checks
        // the board first. A later Place overwrites them through the journal, so undo restores them.
        _journal.Set(_liberties, root, null);
        return removed;
    }

    // Joins two distinct roots; the larger chain's root stays root and keeps its liberty set.
    private int Union(int a, int b)
    {
        (int large, int small) = _stoneCount[a] >= _stoneCount[b] ? (a, b) : (b, a);

        _journal.Set(_parent, small, large);
        _journal.Set(_stoneCount, large, _stoneCount[large] + _stoneCount[small]);

        // Point by point instead of UnionWith, so only the points the large set lacked are recorded.
        HashSet<int> largeSet = LibertySet(large);
        foreach (int liberty in LibertySet(small))
        {
            _journal.Add(largeSet, liberty);
        }

        _journal.Set(_liberties, small, null);

        // Read both successors before writing either: the swap joins the two rings.
        int largeNext = _next[large];
        _journal.Set(_next, large, _next[small]);
        _journal.Set(_next, small, largeNext);

        return large;
    }

    // The only board write: the hash changes by the keys of the old and the new state, both journaled, so a
    // rollback restores the hash with the coloring.
    private void SetPoint(int index, PointState value)
    {
        _journal.Set(_hash, 0, _hash[0] ^ _keys.Key(index, _board[index]) ^ _keys.Key(index, value));
        _journal.Set(_board, index, value);
    }

    // Every caller passes a root, which always has a set; a null here means corrupted bookkeeping.
    private HashSet<int> LibertySet(int root)
    {
        return _liberties[root] ?? throw new InvalidOperationException($"Point {root} has no liberty set.");
    }
}
