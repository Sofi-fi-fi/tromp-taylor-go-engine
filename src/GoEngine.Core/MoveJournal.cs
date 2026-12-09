namespace GoEngine.Core;

// Undo log of every write made during moves: each write records where it went and the old value
// first, so rolling back to a mark restores the exact earlier state.
internal sealed class MoveJournal
{
    public int Mark()
    {
        throw new NotImplementedException();
    }

    public void RollbackTo(int mark)
    {
        throw new NotImplementedException();
    }
}
