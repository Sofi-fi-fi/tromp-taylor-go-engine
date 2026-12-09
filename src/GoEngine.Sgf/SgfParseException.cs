using System.Globalization;

namespace GoEngine.Sgf;

/// <summary>The text is not valid SGF FF[4]; the only exception the parser throws for bad input.</summary>
public sealed class SgfParseException : Exception
{
    internal SgfParseException(string message, SgfPosition position)
        : base(string.Create(
            CultureInfo.InvariantCulture,
            $"{message} At line {position.Line}, column {position.Column} (offset {position.Offset})."))
    {
        Offset = position.Offset;
        Line = position.Line;
        Column = position.Column;
    }

    /// <summary>0-based offset of the error in UTF-16 code units.</summary>
    public int Offset { get; }

    /// <summary>1-based line of the error.</summary>
    public int Line { get; }

    /// <summary>1-based column of the error.</summary>
    public int Column { get; }
}
