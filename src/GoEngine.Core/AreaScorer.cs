namespace GoEngine.Core;

// Stub: area scoring is not implemented yet.
internal sealed class AreaScorer
{
    private readonly BoardView _board;

    public AreaScorer(BoardView board)
    {
        _board = board;
    }

    public int Visits { get; private set; }

    public ScoreResult Score(decimal komi)
    {
        throw new NotImplementedException($"Area scoring is not implemented yet ({_board.Size}, {Visits}, {komi}).");
    }
}
