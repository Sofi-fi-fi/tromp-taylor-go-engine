namespace GoEngine.Core;

// Turn, pass count and removed-stone counters, written through the MoveJournal like the tracker,
// so one rollback restores the whole game. Kept in one int array because the journal records
// array writes; the slots below name the entries.
internal sealed class GameState
{
    private const int ToMoveSlot = 0;
    private const int PassesSlot = 1;
    private const int BlackRemovedSlot = 2;
    private const int WhiteRemovedSlot = 3;

    private readonly MoveJournal _journal;
    private readonly int[] _values;

    public GameState(MoveJournal journal, Color toMove, int consecutivePasses, int blackStonesRemoved, int whiteStonesRemoved)
    {
        _journal = journal;
        _values = [(int)toMove, consecutivePasses, blackStonesRemoved, whiteStonesRemoved];
    }

    public Color ToMove => (Color)_values[ToMoveSlot];

    public int ConsecutivePasses => _values[PassesSlot];

    public int BlackStonesRemoved => _values[BlackRemovedSlot];

    public int WhiteStonesRemoved => _values[WhiteRemovedSlot];

    public bool IsOver => ConsecutivePasses == PositionSnapshot.PassesToEndGame;

    // Captured stones are the opponent's, self-captured ones the mover's own.
    public void RecordPlay(Color color, int captured, int selfCaptured)
    {
        (int black, int white) = color == Color.Black ? (selfCaptured, captured) : (captured, selfCaptured);
        Add(BlackRemovedSlot, black);
        Add(WhiteRemovedSlot, white);
        _journal.Set(_values, PassesSlot, 0);
        _journal.Set(_values, ToMoveSlot, (int)color.Opposite());
    }

    public void RecordPass(Color color)
    {
        _journal.Set(_values, PassesSlot, ConsecutivePasses + 1);
        _journal.Set(_values, ToMoveSlot, (int)color.Opposite());
    }

    // A zero count writes nothing, so the journal holds only real changes.
    private void Add(int slot, int count)
    {
        if (count != 0)
        {
            _journal.Set(_values, slot, _values[slot] + count);
        }
    }
}
