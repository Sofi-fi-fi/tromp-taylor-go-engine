using GoEngine.Core;

namespace GoEngine.Tests.Gtp;

// Wraps the real engine and records what the adapter asks of it, so tests can check the exact Point and
// Color a GTP vertex and color map to without going through showboard.
internal sealed class RecordingFactory : IGoEngineFactory
{
    private readonly GoGameFactory _inner = new();

    public List<RuleSet> NewGames { get; } = [];

    // Point is null for a pass.
    public List<(Point? Point, Color Color, MoveStatus Status)> Moves { get; } = [];

    public bool FailNewGame { get; set; }

    // The engine the adapter plays on now: the last one created or loaded.
    public IGoEngine? Current { get; private set; }

    public IGoEngine NewGame(RuleSet rules)
    {
        if (FailNewGame)
        {
            throw new InvalidOperationException("factory failure");
        }

        NewGames.Add(rules);
        Current = new RecordingEngine(_inner.NewGame(rules), Moves);
        return Current;
    }

    public IGoEngine Load(RuleSet rules, PositionSnapshot position)
    {
        Current = new RecordingEngine(_inner.Load(rules, position), Moves);
        return Current;
    }

    private sealed class RecordingEngine(IGoEngine inner, List<(Point? Point, Color Color, MoveStatus Status)> moves)
        : IGoEngine
    {
        public MoveResult Play(Point point)
        {
            return Record(point, inner.Snapshot().ToMove, inner.Play(point));
        }

        public MoveResult Play(Point point, Color color)
        {
            return Record(point, color, inner.Play(point, color));
        }

        public MoveResult Pass()
        {
            return Record(null, inner.Snapshot().ToMove, inner.Pass());
        }

        public MoveResult Pass(Color color)
        {
            return Record(null, color, inner.Pass(color));
        }

        public bool Undo() => inner.Undo();

        public ScoreResult Score() => inner.Score();

        public PositionSnapshot Snapshot() => inner.Snapshot();

        public IReadOnlySet<Point> GetChain(Point point) => inner.GetChain(point);

        public IReadOnlySet<Point> GetLiberties(Point point) => inner.GetLiberties(point);

        private MoveResult Record(Point? point, Color color, MoveResult result)
        {
            moves.Add((point, color, result.Status));
            return result;
        }
    }
}
