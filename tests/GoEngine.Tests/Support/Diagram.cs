using GoEngine.Core;

namespace GoEngine.Tests.Support;

internal static class Diagram
{
    public static PositionSnapshot Parse(params string[] rows)
    {
        return Parse(rows, Color.Black);
    }

    public static PositionSnapshot Parse(
        string[] rows,
        Color toMove = Color.Black,
        int consecutivePasses = 0,
        int blackStonesRemoved = 0,
        int whiteStonesRemoved = 0)
    {
        int size = rows.Length;
        PointState[] coloring = new PointState[size * size];
        for (int y = 0; y < size; y++)
        {
            if (rows[y].Length != size)
            {
                throw new ArgumentException($"Row {y} has {rows[y].Length} points, expected {size}.", nameof(rows));
            }

            for (int x = 0; x < size; x++)
            {
                // Row index is Y, column index is X: the same p.Y * size + p.X layout as PositionSnapshot.
                coloring[y * size + x] = rows[y][x] switch
                {
                    '.' => PointState.Empty,
                    'X' => PointState.Black,
                    'O' => PointState.White,
                    char c => throw new ArgumentException($"Unknown point '{c}' at ({x}, {y}).", nameof(rows)),
                };
            }
        }

        return new PositionSnapshot(size, coloring, toMove, consecutivePasses, blackStonesRemoved, whiteStonesRemoved);
    }

    // One line for failure messages: the rows of Parse joined by '/'.
    public static string Format(int size, IReadOnlyList<PointState> coloring)
    {
        return string.Join('/', coloring.Chunk(size).Select(row => new string([.. row.Select(Symbol)])));
    }

    public static string Format(PositionSnapshot position)
    {
        return Format(position.Size, [.. Enumerable.Range(0, position.Size * position.Size)
            .Select(i => position[new Point(i % position.Size, i / position.Size)])]);
    }

    private static char Symbol(PointState state)
    {
        switch (state)
        {
            case PointState.Empty:
                return '.';
            case PointState.Black:
                return 'X';
            case PointState.White:
                return 'O';
            default:
                throw new ArgumentOutOfRangeException(nameof(state), state, "Undefined point state.");
        }
    }
}
