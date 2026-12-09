using System.Collections.ObjectModel;

namespace GoEngine.Sgf;

internal static class SgfLists
{
    // A private copy behind a read-only wrapper: the caller's list can change later and the
    // returned list cannot be cast back to a mutable array.
    public static ReadOnlyCollection<T> Copy<T>(IEnumerable<T> items, string paramName)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(items, paramName);
        T[] copy = items.ToArray();
        if (Array.IndexOf(copy, null) >= 0)
        {
            throw new ArgumentNullException(paramName, "The list contains null.");
        }

        return Array.AsReadOnly(copy);
    }
}
