using GoEngine.Core;
using GoEngine.Reference;

namespace GoEngine.Tests.Core.Benson;

// Public: theory parameters of public test classes use it.
public enum OracleVerdict
{
    Capturable,
    NotCapturable,
    Unknown,
}

// Brute-force check for Benson's analyzer: can the opponent capture a chain if its owner only passes?
// Breadth-first search over the colorings reachable by opponent placements alone; the owner never moves and
// passes do not change the coloring. Each placement is judged by the Reference engine loaded on that coloring
// (explicit color, suicide forbidden), so the oracle shares no rule code with Core.
// Superko is ignored: the Reference only knows the loaded coloring, so the search may reach colorings a real
// game forbids. That only gives the opponent more sequences, so "not capturable" stays sound.
internal sealed class PassAliveOracle
{
    public const int MaxSize = 4;

    public const int DefaultStateBudget = 200_000;

    private readonly HashSet<Point> _ownerStones;
    private readonly HashSet<Point> _capturable;

    private PassAliveOracle(HashSet<Point> ownerStones, HashSet<Point> capturable, bool budgetHit, int statesExpanded)
    {
        _ownerStones = ownerStones;
        _capturable = capturable;
        BudgetHit = budgetHit;
        StatesExpanded = statesExpanded;
    }

    // Owner stones the opponent can capture; complete only if the budget was not hit.
    public IReadOnlySet<Point> Capturable => _capturable;

    // The search stopped with colorings left to expand: stones not in Capturable are then unknown, never alive.
    public bool BudgetHit { get; }

    public int StatesExpanded { get; }

    public static PassAliveOracle Analyze(PositionSnapshot position, Color owner, int stateBudget = DefaultStateBudget)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(position.Size, MaxSize);
        ArgumentOutOfRangeException.ThrowIfLessThan(stateBudget, 1);

        int size = position.Size;
        Color opponent = owner.Opposite();
        PointState own = owner.ToPointState();
        RuleSet rules = RuleSet.CreateForTests(size, allowSuicide: false);
        ReferenceEngineFactory factory = new();
        Point[] points = [.. Enumerable.Range(0, size * size).Select(i => new Point(i % size, i / size))];

        PointState[] start = Read(position, points);
        HashSet<Point> ownerStones = [.. points.Where((_, i) => start[i] == own)];
        HashSet<Point> capturable = [];
        HashSet<ulong> visited = [Key(start)];
        Queue<PointState[]> queue = new([start]);
        int expanded = 0;

        // Stops early once every owner stone is capturable: more colorings cannot change the answer.
        while (queue.Count > 0 && capturable.Count < ownerStones.Count)
        {
            if (expanded == stateBudget)
            {
                return new PassAliveOracle(ownerStones, capturable, budgetHit: true, expanded);
            }

            PointState[] coloring = queue.Dequeue();
            expanded++;

            // Throws for a start with a chain without liberties; later colorings come from legal moves.
            IGoEngine engine = factory.Load(rules, new PositionSnapshot(size, coloring, opponent, 0, 0, 0));
            for (int i = 0; i < points.Length; i++)
            {
                if (coloring[i] != PointState.Empty || !engine.Play(points[i], opponent).IsOk)
                {
                    continue;
                }

                PointState[] next = Read(engine.Snapshot(), points);
                engine.Undo();
                if (!visited.Add(Key(next)))
                {
                    continue;
                }

                // Owner stones never come back, since the owner never plays, so one missing stone is enough.
                foreach (Point stone in ownerStones)
                {
                    if (next[RowMajor.Index(size, stone.X, stone.Y)] != own)
                    {
                        capturable.Add(stone);
                    }
                }

                queue.Enqueue(next);
            }
        }

        return new PassAliveOracle(ownerStones, capturable, budgetHit: false, expanded);
    }

    public OracleVerdict Verdict(Point stone)
    {
        if (!_ownerStones.Contains(stone))
        {
            throw new ArgumentException($"{stone} is not a stone of the analysed color.", nameof(stone));
        }

        if (_capturable.Contains(stone))
        {
            return OracleVerdict.Capturable;
        }

        return BudgetHit ? OracleVerdict.Unknown : OracleVerdict.NotCapturable;
    }

    private static PointState[] Read(PositionSnapshot position, Point[] points)
    {
        return [.. points.Select(p => position[p])];
    }

    // Base 3 over at most 16 points: below 3^16, so a ulong holds every coloring without collisions.
    private static ulong Key(PointState[] coloring)
    {
        ulong key = 0;
        for (int i = coloring.Length - 1; i >= 0; i--)
        {
            key = (key * 3) + (ulong)coloring[i];
        }

        return key;
    }
}
