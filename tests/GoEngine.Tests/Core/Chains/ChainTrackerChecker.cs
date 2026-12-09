using System.Numerics;
using GoEngine.Core;

namespace GoEngine.Tests.Core.Chains;

// Structural invariants of a ChainTrackerState. A test oracle like the Reference, so it lives in the tests and
// does not count towards Core lines, coverage or mutation score. Neighbours come from coordinates, not from
// Board.Neighbours: an oracle must not share the production table it checks.
// Every array value is range-checked before use, so a corrupted state is reported, never thrown on.
internal static class ChainTrackerChecker
{
    public static IReadOnlyList<string> Validate(ChainTrackerState state)
    {
        List<string> violations = [];
        int size = state.Size;
        int count = size * size;

        // Root of every stone by parent links, or -1 where the walk fails, and the stones on that path.
        int[] roots = new int[count];
        int[] depths = new int[count];
        for (int i = 0; i < count; i++)
        {
            roots[i] = -1;
            PointState color = state.Points[i];
            if (color == PointState.Empty)
            {
                if (state.Liberties[i] is not null)
                {
                    violations.Add($"Empty point {i} has a liberty set.");
                }

                continue;
            }

            roots[i] = FindRoot(state, i, count, violations, out depths[i]);
            bool isRoot = state.Parent[i] == i;
            if (isRoot && state.Liberties[i] is null)
            {
                violations.Add($"Root {i} has no liberty set.");
            }
            else if (!isRoot && state.Liberties[i] is not null)
            {
                violations.Add($"Non-root {i} has a liberty set.");
            }
        }

        for (int root = 0; root < count; root++)
        {
            if (state.Points[root] != PointState.Empty && state.Parent[root] == root)
            {
                CheckChain(state, root, roots, depths, violations);
            }
        }

        return violations;
    }

    // Each step must stay on a stone of the start's color; more than count steps means a cycle.
    private static int FindRoot(ChainTrackerState state, int start, int count, List<string> violations, out int depth)
    {
        int current = start;
        for (int steps = 0; steps <= count; steps++)
        {
            int parent = state.Parent[current];
            if (parent == current)
            {
                depth = steps + 1;
                return current;
            }

            if (parent < 0 || parent >= count || state.Points[parent] != state.Points[start])
            {
                violations.Add($"Parent link from {current} (chain of {start}) leaves its color.");
                depth = 0;
                return -1;
            }

            current = parent;
        }

        violations.Add($"Parent links from {start} reach no root.");
        depth = 0;
        return -1;
    }

    private static void CheckChain(ChainTrackerState state, int root, int[] roots, int[] depths, List<string> violations)
    {
        int size = state.Size;
        int count = size * size;
        HashSet<int> chain = FloodFill(state, root);

        foreach (int member in chain)
        {
            if (roots[member] != root)
            {
                violations.Add($"Stone {member} is connected to root {root} but its parent links lead to {roots[member]}.");
            }
        }

        // Union by size keeps a tree of n stones at most floor(log2 n) + 1 stones deep. Checked here because a
        // union that hangs the larger chain under the smaller stays correct and only shows as slow play.
        int depth = chain.Where(m => roots[m] == root).Max(m => depths[m]);
        int limit = BitOperations.Log2((uint)chain.Count) + 1;
        if (depth > limit)
        {
            violations.Add($"Tree of root {root} is {depth} stones deep, limit for {chain.Count} stones is {limit}.");
        }

        // The ring may be broken; stop after count steps or at an out-of-range or empty point.
        List<int> ring = [];
        int current = root;
        do
        {
            ring.Add(current);
            current = state.Next[current];
        }
        while (current != root && current >= 0 && current < count && state.Points[current] != PointState.Empty
            && ring.Count <= count);

        if (current != root)
        {
            violations.Add($"Ring from root {root} does not return to it.");
        }

        if (ring.Count != state.StoneCount[root])
        {
            violations.Add($"Ring from root {root} has {ring.Count} members, stone count is {state.StoneCount[root]}.");
        }

        if (!chain.SetEquals(ring) || ring.Count != chain.Count)
        {
            violations.Add($"Ring from root {root} differs from its flood fill.");
        }

        if (state.Liberties[root] is int[] liberties)
        {
            HashSet<int> expected = [.. chain.SelectMany(p => Neighbours(size, p)).Where(n => state.Points[n] == PointState.Empty)];
            if (!expected.SetEquals(liberties) || liberties.Length != expected.Count)
            {
                violations.Add($"Liberties of root {root} differ from a recount.");
            }
        }
    }

    private static HashSet<int> FloodFill(ChainTrackerState state, int start)
    {
        HashSet<int> chain = [start];
        Stack<int> pending = new([start]);
        while (pending.Count > 0)
        {
            foreach (int n in Neighbours(state.Size, pending.Pop()))
            {
                if (state.Points[n] == state.Points[start] && chain.Add(n))
                {
                    pending.Push(n);
                }
            }
        }

        return chain;
    }

    private static IEnumerable<int> Neighbours(int size, int index)
    {
        int x = index % size;
        int y = index / size;
        (int X, int Y)[] candidates = [(x, y - 1), (x - 1, y), (x + 1, y), (x, y + 1)];
        return candidates
            .Where(c => c.X >= 0 && c.X < size && c.Y >= 0 && c.Y < size)
            .Select(c => c.Y * size + c.X);
    }
}
