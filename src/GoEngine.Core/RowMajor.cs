namespace GoEngine.Core;

// The one place that fixes the row-major layout shared by Board and PositionSnapshot, so a
// snapshot converts to a board without remapping.
internal static class RowMajor
{
    public static int Index(int size, int x, int y)
    {
        return y * size + x;
    }
}
