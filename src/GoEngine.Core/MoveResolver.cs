namespace GoEngine.Core;

// Decides one Play: the rule checks in IGoEngine's order, captures and suicide.
// Place-and-rollback: the stone is placed and captures are made for real, and a rejected move leaves
// its writes for GoGame.Play to roll back. The capture rule is therefore coded once, and a rejection
// runs the same code as an undo, instead of predicting the outcome before applying it.
internal sealed class MoveResolver
{
    private readonly ChainTracker _tracker;
    private readonly GameState _state;
    private readonly RuleSet _rules;

    public MoveResolver(ChainTracker tracker, GameState state, RuleSet rules)
    {
        _tracker = tracker;
        _state = state;
        _rules = rules;
    }

    public MoveResult Play(Point point, Color color)
    {
        if (_state.IsOver)
        {
            return MoveResult.Rejected(MoveStatus.GameOver);
        }

        // Before IndexOf, which throws for an off-board point.
        if (!_tracker.Board.Contains(point))
        {
            return MoveResult.Rejected(MoveStatus.OutOfBounds);
        }

        int index = _tracker.Board.IndexOf(point);
        if (_tracker.Board[index] != PointState.Empty)
        {
            return MoveResult.Rejected(MoveStatus.Occupied);
        }

        _tracker.Place(index, color);

        // Opponent chains first: suicide is judged on the board after them. A removed chain's other
        // neighbours of the stone are empty by the time the loop reaches them, so a chain touching
        // the stone from several sides is removed and counted once.
        PointState opponent = color.Opposite().ToPointState();
        int captured = 0;
        foreach (int n in _tracker.Board.Neighbours(index))
        {
            if (_tracker.Board[n] == opponent && _tracker.LibertyCount(n) == 0)
            {
                captured += _tracker.RemoveChain(n);
            }
        }

        int selfCaptured = 0;
        if (_tracker.LibertyCount(index) == 0)
        {
            if (!_rules.AllowSuicide)
            {
                return MoveResult.Rejected(MoveStatus.Suicide);
            }

            selfCaptured = _tracker.RemoveChain(index);
        }

        // Positional superko, once implemented, goes here, on the coloring after both removals; a repeat is
        // rejected like Suicide, and GoGame.Play rolls it back.
        _state.RecordPlay(color, captured, selfCaptured);
        return selfCaptured > 0 ? MoveResult.SelfCapture(selfCaptured) : MoveResult.Success(captured);
    }
}
