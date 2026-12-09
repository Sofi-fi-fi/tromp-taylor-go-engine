using GoEngine.Core;

namespace GoEngine.Sgf;

public sealed class GameRecord
{
    public GameRecord(RuleSet rules, IEnumerable<GameMove> moves)
    {
        throw new NotImplementedException();
    }

    public RuleSet Rules => throw new NotImplementedException();

    public IReadOnlyList<GameMove> Moves => throw new NotImplementedException();

    public IReadOnlyList<MoveResult> Replay(IGoEngine engine)
    {
        throw new NotImplementedException();
    }
}
