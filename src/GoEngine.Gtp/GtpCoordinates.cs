using System.Globalization;
using GoEngine.Core;

namespace GoEngine.Gtp;

// Colors and vertices as spec 2.11 and 3.2.1 define them. GTP rows count from the bottom and Point.Y from
// the top, so Point.Y = size - row.
internal static class GtpCoordinates
{
    // Spec 2.11: A-T on 19x19, extended with U-Z up to 25x25; I is never used.
    public const string Columns = "ABCDEFGHJKLMNOPQRSTUVWXYZ";

    private const int MaxRow = 25;

    public static bool TryParseColor(string text, out Color color)
    {
        color = Color.Black;
        if (Is(text, "b") || Is(text, "black"))
        {
            return true;
        }

        color = Color.White;
        return Is(text, "w") || Is(text, "white");
    }

    // vertex is null for "pass". A well-formed vertex may lie outside a smaller board: the spec defines
    // vertices up to Z25, so such a vertex is a valid argument and the move it names is illegal.
    public static bool TryParseVertex(string text, int size, out Point? vertex)
    {
        vertex = null;
        if (Is(text, "pass"))
        {
            return true;
        }

        if (text.Length is < 2 or > 3 || !char.IsAsciiLetter(text[0]))
        {
            return false;
        }

        int column = Columns.IndexOf(char.ToUpperInvariant(text[0]), StringComparison.Ordinal);
        string digits = text[1..];
        // No sign, no leading zero: one spelling per vertex, as in the spec's examples.
        if (column < 0 || digits[0] == '0' || !digits.All(char.IsAsciiDigit))
        {
            return false;
        }

        int row = int.Parse(digits, NumberStyles.None, CultureInfo.InvariantCulture);
        if (row > MaxRow)
        {
            return false;
        }

        vertex = new Point(column, size - row);
        return true;
    }

    public static string FormatVertex(Point point, int size)
    {
        return Columns[point.X] + (size - point.Y).ToString(CultureInfo.InvariantCulture);
    }

    // ASCII only: OrdinalIgnoreCase may fold a non-ASCII letter such as U+017F to an ASCII one.
    private static bool Is(string text, string expected)
    {
        return text.All(char.IsAscii) && string.Equals(text, expected, StringComparison.OrdinalIgnoreCase);
    }
}
