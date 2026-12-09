using System.Text;

namespace GoEngine.Sgf;

// Splits SGF text into tokens. A single loop over the characters: no recursion, so input of any
// size or nesting cannot overflow the stack (a StackOverflowException cannot be caught).
internal static class SgfLexer
{
    public static IReadOnlyList<SgfToken> Tokenize(string text)
    {
        return Tokenize(text, out _);
    }

    // end: the position just past the input, for errors such as an empty collection.
    public static IReadOnlyList<SgfToken> Tokenize(string text, out SgfPosition end)
    {
        ArgumentNullException.ThrowIfNull(text);

        var tokens = new List<SgfToken>();
        var cursor = new Cursor(text);
        while (!cursor.AtEnd)
        {
            char c = cursor.Current;
            SgfPosition start = cursor.Position;
            if (c is '(' or ')' or ';')
            {
                SgfTokenKind kind = c switch
                {
                    '(' => SgfTokenKind.OpenParen,
                    ')' => SgfTokenKind.CloseParen,
                    _ => SgfTokenKind.Semicolon,
                };
                cursor.Advance();
                tokens.Add(new SgfToken(kind, c.ToString(), start));
            }
            else if (c == '[')
            {
                tokens.Add(new SgfToken(SgfTokenKind.Value, ReadValue(cursor, start), start));
            }
            else if (char.IsAsciiLetterUpper(c))
            {
                int from = start.Offset;
                while (!cursor.AtEnd && char.IsAsciiLetterUpper(cursor.Current))
                {
                    cursor.Advance();
                }

                tokens.Add(new SgfToken(SgfTokenKind.Identifier, text[from..cursor.Position.Offset], start));
            }
            else if (char.IsWhiteSpace(c))
            {
                // FF[4]: "space, tab, carriage return, line feed, vertical tab and so on" between tokens.
                cursor.Advance();
            }
            else if (char.IsAsciiLetterLower(c))
            {
                // FF[4] identifiers are uppercase only; FF[3] files with lowercase letters in
                // identifiers (e.g. "White") are not supported.
                throw new SgfParseException(
                    $"Lowercase letter '{c}': property identifiers are uppercase in FF[4] (FF[3] lowercase is not supported).",
                    start);
            }
            else
            {
                throw new SgfParseException($"Unexpected character '{c}'.", start);
            }
        }

        end = cursor.Position;
        return tokens;
    }

    // Returns the value unescaped: "\" takes the next character literally, and "\" before a line
    // break (a soft line break) removes both. Other text, line breaks included, is kept as-is.
    // Known limitation: "\:" and a compose ":" both become ":", so compose values cannot be split
    // after this point. Fine for tree round-trip and for B/W/SZ/KM; compose types are not split here.
    private static string ReadValue(Cursor cursor, SgfPosition start)
    {
        cursor.Advance();
        var value = new StringBuilder();
        while (true)
        {
            if (cursor.AtEnd)
            {
                // Reported at the opening bracket, not at the end of input: that is where the
                // user has to look for the missing "]".
                throw new SgfParseException("Value is not closed with ']'.", start);
            }

            char c = cursor.Current;
            if (c == ']')
            {
                cursor.Advance();
                return value.ToString();
            }

            if (c == '\\')
            {
                cursor.Advance();
                if (cursor.AtEnd)
                {
                    continue;
                }

                if (!Cursor.IsLineBreak(cursor.Current))
                {
                    value.Append(cursor.Current);
                }

                cursor.Advance();
                continue;
            }

            int from = cursor.Position.Offset;
            cursor.Advance();
            value.Append(cursor.Text, from, cursor.Position.Offset - from);
        }
    }

    // Position tracking over the text. "\r\n", "\n\r", "\r" and "\n" each advance as one line break,
    // the same forms FF[4] lists for soft line breaks, so line numbers agree with them.
    private sealed class Cursor(string text)
    {
        private int line = 1;
        private int column = 1;

        public string Text { get; } = text;

        public int Offset { get; private set; }

        public bool AtEnd => Offset >= Text.Length;

        public char Current => Text[Offset];

        public SgfPosition Position => new(Offset, line, column);

        public static bool IsLineBreak(char c)
        {
            return c is '\r' or '\n';
        }

        public void Advance()
        {
            char c = Text[Offset];
            Offset++;
            if (!IsLineBreak(c))
            {
                column++;
                return;
            }

            char pair = c == '\r' ? '\n' : '\r';
            if (!AtEnd && Text[Offset] == pair)
            {
                Offset++;
            }

            line++;
            column = 1;
        }
    }
}
