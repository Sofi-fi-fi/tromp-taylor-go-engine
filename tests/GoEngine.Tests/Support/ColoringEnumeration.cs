using GoEngine.Core;

namespace GoEngine.Tests.Support;

// Every colouring of a board, numbered by a base-3 code: digit i is point i in PositionSnapshot order.
// Which colourings are legal stays with the callers.
internal static class ColoringEnumeration
{
    // 3x3 colourings without a liberty-less chain, counted by an independent brute-force script.
    public const int Legal3x3 = 12675;

    private static readonly PointState[] States = [PointState.Empty, PointState.Black, PointState.White];

    public static int Count(int size)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(size);
        int count = 1;
        for (int i = 0; i < size * size; i++)
        {
            count = checked(count * 3);
        }

        return count;
    }

    // Fills coloring, whose length gives the number of points, so one array serves a whole enumeration.
    public static void Decode(int code, PointState[] coloring)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(code);
        int rest = code;
        for (int i = 0; i < coloring.Length; i++, rest /= 3)
        {
            coloring[i] = States[rest % 3];
        }

        if (rest != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(code), code, $"Too large for {coloring.Length} points.");
        }
    }
}
