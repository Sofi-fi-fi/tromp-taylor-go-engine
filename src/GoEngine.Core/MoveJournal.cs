using System.Collections;

namespace GoEngine.Core;

// Undo log of every write made during moves: each helper records where the write goes and the old
// value first, then writes, so rolling back to a mark restores the exact earlier state, stale
// entries included. A rejected move and an undo are the same operation: roll back to a mark.
// Liberty sets are journaled one added or removed point at a time, not as whole-set copies, so a
// move costs entries in proportion to the points it touches.
internal sealed class MoveJournal
{
    private readonly List<Entry> _entries = [];

    private long _rolledBack;

    private enum Kind
    {
        Int,
        Long,
        Point,
        Slot,
        Added,
        Removed,
        Appended,
    }

    // Entries undone so far, for tests: an undo must revert what its move wrote, not more. The journal length cannot
    // show this, since an undo that rolls everything back and replays the game ends at the same length.
    public long RolledBack => _rolledBack;

    // A mark is the journal length: entries after it are the writes to undo.
    public int Mark()
    {
        return _entries.Count;
    }

    // Forgets every entry without undoing it: the current state becomes the earliest one a rollback reaches.
    public void Clear()
    {
        _entries.Clear();
    }

    // Undoes the writes since mark, newest first; a mark is invalid once rolled back past.
    public void RollbackTo(int mark)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(mark);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(mark, _entries.Count);

        for (int i = _entries.Count - 1; i >= mark; i--)
        {
            Entry e = _entries[i];
            switch (e.Kind)
            {
                case Kind.Int:
                    ((int[])e.Target)[e.Index] = (int)e.OldValue;
                    break;
                case Kind.Long:
                    ((ulong[])e.Target)[e.Index] = e.OldValue;
                    break;
                case Kind.Point:
                    ((Board)e.Target)[e.Index] = (PointState)e.OldValue;
                    break;
                case Kind.Slot:
                    ((HashSet<int>?[])e.Target)[e.Index] = e.OldSet;
                    break;
                case Kind.Added:
                    ((HashSet<int>)e.Target).Remove(e.Index);
                    break;
                case Kind.Appended:
                    // Entries are undone newest first, so the item this entry appended is still the last.
                    IList list = (IList)e.Target;
                    list.RemoveAt(list.Count - 1);
                    break;
                default:
                    ((HashSet<int>)e.Target).Add(e.Index);
                    break;
            }
        }

        _rolledBack += _entries.Count - mark;
        _entries.RemoveRange(mark, _entries.Count - mark);
    }

    public void Set(int[] array, int index, int value)
    {
        _entries.Add(new Entry(Kind.Int, array, index, (ulong)array[index], null));
        array[index] = value;
    }

    // For the 64-bit position hash.
    public void Set(ulong[] array, int index, ulong value)
    {
        _entries.Add(new Entry(Kind.Long, array, index, array[index], null));
        array[index] = value;
    }

    public void Set(Board board, int index, PointState value)
    {
        _entries.Add(new Entry(Kind.Point, board, index, (ulong)board[index], null));
        board[index] = value;
    }

    public void Set(HashSet<int>?[] slots, int index, HashSet<int>? value)
    {
        _entries.Add(new Entry(Kind.Slot, slots, index, 0, slots[index]));
        slots[index] = value;
    }

    // Only an effective add is recorded: undoing an add that changed nothing would remove a point
    // the set already had.
    public void Add(HashSet<int> set, int value)
    {
        if (set.Add(value))
        {
            _entries.Add(new Entry(Kind.Added, set, value, 0, null));
        }
    }

    public void Remove(HashSet<int> set, int value)
    {
        if (set.Remove(value))
        {
            _entries.Add(new Entry(Kind.Removed, set, value, 0, null));
        }
    }

    // For the superko history's colorings per hash.
    public void Append<T>(List<T> list, T item)
    {
        list.Add(item);
        _entries.Add(new Entry(Kind.Appended, list, 0, 0, null));
    }

    // Index is the array index, or the point added to or removed from a set. OldValue is 64-bit to hold the
    // hash; an int is stored sign-extended and the cast back to int restores it exactly.
    private readonly record struct Entry(Kind Kind, object Target, int Index, ulong OldValue, HashSet<int>? OldSet);
}
