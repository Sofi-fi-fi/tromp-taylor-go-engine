namespace GoEngine.Core;

// Turn, pass count and removed-stone counters, written through the MoveJournal like the tracker,
// so one rollback restores the whole game.
internal sealed class GameState
{
    public GameState(MoveJournal journal, Color toMove, int consecutivePasses, int blackStonesRemoved, int whiteStonesRemoved)
    {
        throw new NotImplementedException();
    }

    public Color ToMove => throw new NotImplementedException();

    public int ConsecutivePasses => throw new NotImplementedException();

    public int BlackStonesRemoved => throw new NotImplementedException();

    public int WhiteStonesRemoved => throw new NotImplementedException();

    public bool IsOver => throw new NotImplementedException();

    public void RecordPlay(Color color, int captured, int selfCaptured)
    {
        throw new NotImplementedException();
    }

    public void RecordPass(Color color)
    {
        throw new NotImplementedException();
    }
}
