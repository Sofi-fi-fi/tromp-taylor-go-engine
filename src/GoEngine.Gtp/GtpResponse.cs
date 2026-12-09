using System.Globalization;
using System.Text;

namespace GoEngine.Gtp;

// What a handler returns; only Format writes the '=' or '?' marker.
internal readonly record struct GtpResponse(bool IsSuccess, string Text)
{
    public static GtpResponse Success(string text) => new(true, text);

    public static GtpResponse Failure(string message) => new(false, message);

    public string Format(int? id)
    {
        // The controller reads until the first empty line, so an empty line inside the text (e.g. from an
        // exception message) would cut the response short; such lines are dropped. A leading line break is
        // the exception: it leaves the marker alone on its line, as multi-line results like showboard want.
        string[] lines = Text.Replace("\r", "", StringComparison.Ordinal).Split('\n');

        var response = new StringBuilder();
        response.Append(IsSuccess ? '=' : '?');
        if (id is int value)
        {
            response.Append(value.ToString(CultureInfo.InvariantCulture));
        }

        string first = lines[0].TrimEnd();
        if (first.Length > 0)
        {
            response.Append(' ').Append(first);
        }

        foreach (string line in lines.Skip(1))
        {
            string trimmed = line.TrimEnd();
            if (trimmed.Length > 0)
            {
                response.Append('\n').Append(trimmed);
            }
        }

        return response.Append("\n\n").ToString();
    }
}
