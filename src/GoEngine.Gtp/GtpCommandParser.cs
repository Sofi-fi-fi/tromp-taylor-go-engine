using System.Globalization;
using System.Text;

namespace GoEngine.Gtp;

internal static class GtpCommandParser
{
    // Returns null when the line is skipped (empty after preprocessing).
    public static GtpCommand? Parse(string line)
    {
        string[] tokens = Preprocess(line).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0)
        {
            return null;
        }

        if (TryParseId(tokens[0], out int id))
        {
            if (tokens.Length == 1)
            {
                return new GtpCommand(id, "", []);
            }

            return new GtpCommand(id, tokens[1], tokens[2..]);
        }

        return new GtpCommand(null, tokens[0], tokens[1..]);
    }

    private static string Preprocess(string line)
    {
        var text = new StringBuilder(line.Length);
        foreach (char c in line)
        {
            if (c == '#')
            {
                break;
            }

            if (c == '\t')
            {
                text.Append(' ');
            }
            else if (!char.IsControl(c))
            {
                // LF is a control character too; the host splits lines on it, so dropping a stray one is safe.
                // char.IsControl also covers C1 (U+0080-U+009F): spec 3.1 says "control characters" without
                // limiting them to ASCII, and none of them can be meaningful in a command.
                text.Append(c);
            }
        }

        return text.ToString();
    }

    private static bool TryParseId(string token, out int id)
    {
        id = 0;
        // ASCII digits only: int.TryParse would accept a sign, and char.IsDigit would accept other scripts' digits.
        // A number above int.MaxValue fails the parse and becomes the command name: it could not be echoed back.
        return token.All(char.IsAsciiDigit)
            && int.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out id);
    }
}
