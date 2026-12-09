namespace GoEngine.Core;

// Benson's algorithm (1976): the chains of one color that the opponent cannot capture even if their owner
// only passes. It reads a position, not a GoGame, so the answer depends on the coloring alone, not on the
// history or the player to move. Chains come from ChainTracker, so there is one chain implementation.
//
// For color c: X is the chains of c; R is the c-enclosed regions, maximal 4-connected sets of points that are
// not c (empty points and opponent stones together). A region is vital to a chain if every empty point of the
// region is a liberty of that chain. Repeat until nothing changes: (1) remove from X every chain with fewer
// than two vital regions still in R; (2) remove from R every region that borders a chain no longer in X.
// The chains left in X are pass-alive.
internal static class BensonAnalyzer
{
    public static IReadOnlySet<Point> PassAliveStones(PositionSnapshot position, Color color)
    {
        return Analyze(position, color, BoardOrder).Stones;
    }

    // order gets the chain roots in board order and returns the order in which step (1) examines them, a
    // permutation of its argument. Tests pass shuffles: the result must not depend on it.
    internal static BensonAnalysis Analyze(
        PositionSnapshot position,
        Color color,
        Func<IReadOnlyList<int>, IReadOnlyList<int>> order)
    {
        ArgumentNullException.ThrowIfNull(position);
        ArgumentNullException.ThrowIfNull(order);
        PointState own = color.ToPointState();

        ChainTracker tracker = Load(position);
        IReadOnlyList<int> roots = ChainRoots(tracker, own);
        int[] examined = [.. order(roots)];
        if (examined.Length != roots.Count || !examined.ToHashSet().SetEquals(roots))
        {
            throw new ArgumentException("The order must be a permutation of the chain roots.", nameof(order));
        }

        List<Region> regions = Regions(tracker, own);
        Dictionary<int, List<int>> vitalRegions = roots.ToDictionary(root => root, _ => new List<int>());
        for (int id = 0; id < regions.Count; id++)
        {
            foreach (int root in regions[id].VitalTo)
            {
                vitalRegions[root].Add(id);
            }
        }

        HashSet<int> alive = [.. roots];
        bool[] removedRegion = new bool[regions.Count];
        int iterations = 0;
        int examinations = 0;
        bool chainRemoved;

        // A region goes only in the iteration that removed a chain it borders, so an iteration without chain
        // removals changes nothing and ends the loop. Each earlier iteration removes a chain: at most chains + 1.
        do
        {
            iterations++;
            chainRemoved = false;

            // Step (1) reads R and step (2) alone changes it, so within one step the chains may be examined in
            // any order: removing one cannot change the vital count of another.
            foreach (int root in examined)
            {
                if (!alive.Contains(root))
                {
                    continue;
                }

                examinations++;
                if (vitalRegions[root].Count(id => !removedRegion[id]) < 2)
                {
                    alive.Remove(root);
                    chainRemoved = true;
                }
            }

            for (int id = 0; id < regions.Count; id++)
            {
                if (removedRegion[id])
                {
                    continue;
                }

                examinations++;
                if (regions[id].Borders.Any(root => !alive.Contains(root)))
                {
                    removedRegion[id] = true;
                }
            }
        }
        while (chainRemoved);

        BoardView board = tracker.Board;
        HashSet<Point> stones = [];
        foreach (int root in alive)
        {
            foreach (int member in tracker.Members(root))
            {
                stones.Add(board.PointAt(member));
            }
        }

        return new BensonAnalysis(stones, roots.Count, regions.Count, iterations, examinations);
    }

    private static IReadOnlyList<int> BoardOrder(IReadOnlyList<int> roots)
    {
        return roots;
    }

    // As the engines' load: a chain without liberties cannot arise in a game, and below it would leave an
    // opponent region with no empty point.
    private static ChainTracker Load(PositionSnapshot position)
    {
        ChainTracker tracker = new(position.Size);
        BoardView board = tracker.Board;
        for (int i = 0; i < board.PointCount; i++)
        {
            PointState state = position[board.PointAt(i)];
            if (state != PointState.Empty)
            {
                tracker.Place(i, state == PointState.Black ? Color.Black : Color.White);
            }
        }

        for (int i = 0; i < board.PointCount; i++)
        {
            if (board[i] != PointState.Empty && tracker.LibertyCount(i) == 0)
            {
                Point p = board.PointAt(i);
                throw new ArgumentException($"The chain at ({p.X}, {p.Y}) has no liberties.", nameof(position));
            }
        }

        return tracker;
    }

    // Each chain once, in the board order of its first stone.
    private static List<int> ChainRoots(ChainTracker tracker, PointState own)
    {
        BoardView board = tracker.Board;
        HashSet<int> seen = [];
        List<int> roots = [];
        for (int i = 0; i < board.PointCount; i++)
        {
            if (board[i] == own && seen.Add(tracker.Root(i)))
            {
                roots.Add(tracker.Root(i));
            }
        }

        return roots;
    }

    private static List<Region> Regions(ChainTracker tracker, PointState own)
    {
        BoardView board = tracker.Board;
        bool[] seen = new bool[board.PointCount];
        List<Region> regions = [];
        Stack<int> pending = new();
        HashSet<int> adjacent = [];

        for (int start = 0; start < board.PointCount; start++)
        {
            if (board[start] == own || seen[start])
            {
                continue;
            }

            HashSet<int> borders = [];

            // Per chain root: how many empty points of the region it touches. A chain is vital when it touches
            // all of them, which a liberty is: an empty point next to the chain.
            Dictionary<int, int> touched = [];
            int empties = 0;
            seen[start] = true;
            pending.Push(start);
            while (pending.Count > 0)
            {
                int p = pending.Pop();
                adjacent.Clear();
                foreach (int n in board.Neighbours(p))
                {
                    if (board[n] == own)
                    {
                        adjacent.Add(tracker.Root(n));
                    }
                    else if (!seen[n])
                    {
                        seen[n] = true;
                        pending.Push(n);
                    }
                }

                borders.UnionWith(adjacent);
                if (board[p] == PointState.Empty)
                {
                    empties++;
                    foreach (int root in adjacent)
                    {
                        touched[root] = touched.GetValueOrDefault(root) + 1;
                    }
                }
            }

            // A region without empty points would be opponent stones alone, a chain without liberties, which
            // Load rejects. Were one to get here, it would be vital to every chain it borders (zero of zero
            // empty points), the literal reading of the definition.
            int[] vitalTo = [.. borders.Where(root => touched.GetValueOrDefault(root) == empties)];
            regions.Add(new Region([.. borders], vitalTo));
        }

        return regions;
    }

    private sealed record Region(int[] Borders, int[] VitalTo);
}
