using GoEngine.Sgf;
using Xunit;

namespace GoEngine.Tests.Sgf;

public class SgfLexerTests
{
    // The four line-break forms FF[4] accepts; each counts as one line break.
    public static TheoryData<string> LineBreaks => new() { "\r\n", "\n\r", "\r", "\n" };

    [Fact]
    public void Tokenize_EmptyInput_ReturnsNoTokens()
    {
        Assert.Empty(SgfLexer.Tokenize(""));
    }

    [Fact]
    public void Tokenize_Punctuation_ReturnsOneTokenEach()
    {
        AssertTokens("(;)", (SgfTokenKind.OpenParen, "("), (SgfTokenKind.Semicolon, ";"), (SgfTokenKind.CloseParen, ")"));
    }

    [Fact]
    public void Tokenize_Identifier_ReturnsWholeRunOfLetters()
    {
        AssertTokens("FF", (SgfTokenKind.Identifier, "FF"));
    }

    [Fact]
    public void Tokenize_Value_ReturnsTextWithoutBrackets()
    {
        AssertTokens("[abc]", (SgfTokenKind.Value, "abc"));
    }

    [Fact]
    public void Tokenize_EmptyValue_ReturnsEmptyText()
    {
        AssertTokens("[]", (SgfTokenKind.Value, ""));
    }

    [Fact]
    public void Tokenize_SmallGame_ReturnsTokensInOrder()
    {
        AssertTokens(
            "(;FF[4]AB[aa][bb];B[cc])",
            (SgfTokenKind.OpenParen, "("),
            (SgfTokenKind.Semicolon, ";"),
            (SgfTokenKind.Identifier, "FF"),
            (SgfTokenKind.Value, "4"),
            (SgfTokenKind.Identifier, "AB"),
            (SgfTokenKind.Value, "aa"),
            (SgfTokenKind.Value, "bb"),
            (SgfTokenKind.Semicolon, ";"),
            (SgfTokenKind.Identifier, "B"),
            (SgfTokenKind.Value, "cc"),
            (SgfTokenKind.CloseParen, ")"));
    }

    [Fact]
    public void Tokenize_WhitespaceBetweenTokens_IsSkipped()
    {
        AssertTokens(
            " (\t;\r\nFF \n[4]\v\f) ",
            (SgfTokenKind.OpenParen, "("),
            (SgfTokenKind.Semicolon, ";"),
            (SgfTokenKind.Identifier, "FF"),
            (SgfTokenKind.Value, "4"),
            (SgfTokenKind.CloseParen, ")"));
    }

    [Fact]
    public void Tokenize_WhitespaceInsideValue_IsKept()
    {
        AssertTokens("[ a\t\r\nb ]", (SgfTokenKind.Value, " a\t\r\nb "));
    }

    [Fact]
    public void Tokenize_SgfPunctuationInsideValue_IsPlainText()
    {
        AssertTokens("[(;)[AB]", (SgfTokenKind.Value, "(;)[AB"));
    }

    [Theory]
    [InlineData(@"[\]]", "]")]
    [InlineData(@"[\\]", @"\")]
    [InlineData(@"[\x]", "x")]
    [InlineData(@"[\:]", ":")]
    [InlineData(@"[a\]b]", "a]b")]
    [InlineData(@"[\\\]]", @"\]")]
    [InlineData(@"[\]\\]", @"]\")]
    public void Tokenize_Escape_YieldsTheEscapedCharacter(string input, string expected)
    {
        AssertTokens(input, (SgfTokenKind.Value, expected));
    }

    [Fact]
    public void Tokenize_EscapedBackslashBeforeBracket_EndsTheValue()
    {
        // Catches: treating every "\]" as escaped without tracking the preceding backslash.
        AssertTokens(@"[a\\][b]", (SgfTokenKind.Value, @"a\"), (SgfTokenKind.Value, "b"));
    }

    [Theory]
    [MemberData(nameof(LineBreaks))]
    public void Tokenize_SoftLineBreak_IsRemoved(string lineBreak)
    {
        AssertTokens("[a\\" + lineBreak + "b]", (SgfTokenKind.Value, "ab"));
    }

    [Theory]
    [MemberData(nameof(LineBreaks))]
    public void Tokenize_SoftLineBreak_RemovesOnlyOneLineBreak(string lineBreak)
    {
        // Catches: "\r\n" or "\n\r" removed as two breaks, or a second break swallowed with the first.
        AssertTokens("[a\\" + lineBreak + lineBreak + "b]", (SgfTokenKind.Value, "a" + lineBreak + "b"));
    }

    [Theory]
    [MemberData(nameof(LineBreaks))]
    public void Tokenize_UnescapedLineBreakInValue_IsKeptAsIs(string lineBreak)
    {
        AssertTokens("[a" + lineBreak + "b]", (SgfTokenKind.Value, "a" + lineBreak + "b"));
    }

    [Fact]
    public void Tokenize_Tokens_CarryOffsetLineAndColumn()
    {
        IReadOnlyList<SgfToken> tokens = SgfLexer.Tokenize("(;\n  FF[4])");

        Assert.Equal(
            new[]
            {
                new SgfPosition(0, 1, 1),
                new SgfPosition(1, 1, 2),
                new SgfPosition(5, 2, 3),
                new SgfPosition(7, 2, 5),
                new SgfPosition(10, 2, 8),
            },
            tokens.Select(t => t.Position));
    }

    [Theory]
    [MemberData(nameof(LineBreaks))]
    public void Tokenize_LineBreakBetweenTokens_StartsOneNewLine(string lineBreak)
    {
        SgfToken semicolon = SgfLexer.Tokenize("(" + lineBreak + ";")[1];

        Assert.Equal(new SgfPosition(1 + lineBreak.Length, 2, 1), semicolon.Position);
    }

    [Theory]
    [MemberData(nameof(LineBreaks))]
    public void Tokenize_LineBreakInsideValue_StartsOneNewLine(string lineBreak)
    {
        SgfToken semicolon = SgfLexer.Tokenize("[a" + lineBreak + "bc];")[1];

        Assert.Equal(new SgfPosition(5 + lineBreak.Length, 2, 4), semicolon.Position);
    }

    [Fact]
    public void Tokenize_SoftLineBreak_StillCountsAsNewLine()
    {
        SgfToken semicolon = SgfLexer.Tokenize("[a\\\nb];")[1];

        Assert.Equal(new SgfPosition(6, 2, 3), semicolon.Position);
    }

    [Theory]
    [InlineData("(;C[abc", 3, 1, 4)]
    [InlineData("(;\nC[ab\ncd", 4, 2, 2)]
    [InlineData("(;C[ab\\", 3, 1, 4)]
    [InlineData("(;C[ab\\]", 3, 1, 4)]
    [InlineData("[", 0, 1, 1)]
    public void Tokenize_EndOfInputInsideValue_ThrowsAtOpeningBracket(string input, int offset, int line, int column)
    {
        SgfParseException error = Assert.Throws<SgfParseException>(() => SgfLexer.Tokenize(input));

        Assert.Equal((offset, line, column), (error.Offset, error.Line, error.Column));
    }

    [Theory]
    [InlineData("(;FF[4]x)", 7, 1, 8)]
    [InlineData("(;FF[4]1)", 7, 1, 8)]
    [InlineData("(;FF[4]])", 7, 1, 8)]
    [InlineData("(;FF[4]!)", 7, 1, 8)]
    [InlineData("(;FF[4]Ä)", 7, 1, 8)]
    [InlineData("(;Ff[4])", 3, 1, 4)]
    [InlineData("(;\n  b[aa])", 5, 2, 3)]
    [InlineData("(;FF[a\nb]\r\n\\)", 11, 3, 1)]
    public void Tokenize_UnexpectedCharacter_ThrowsAtThatCharacter(string input, int offset, int line, int column)
    {
        SgfParseException error = Assert.Throws<SgfParseException>(() => SgfLexer.Tokenize(input));

        Assert.Equal((offset, line, column), (error.Offset, error.Line, error.Column));
    }

    [Fact]
    public void Tokenize_Error_MessageNamesLineAndColumn()
    {
        SgfParseException error = Assert.Throws<SgfParseException>(() => SgfLexer.Tokenize("(;\n  b[aa])"));

        Assert.Contains("line 2, column 3", error.Message, StringComparison.Ordinal);
    }

    // The message is what a user gets about a broken file, so each error says what is wrong.
    [Theory]
    [InlineData("(;b[aa])", "Lowercase letter 'b': property identifiers are uppercase in FF[4]")]
    [InlineData("(;!)", "Unexpected character '!'.")]
    [InlineData("(;A[1", "Value is not closed with ']'.")]
    public void Tokenize_Error_MessageSaysWhatIsWrong(string input, string expected)
    {
        SgfParseException error = Assert.Throws<SgfParseException>(() => SgfLexer.Tokenize(input));

        Assert.StartsWith(expected, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Tokenize_Null_Throws()
    {
        ArgumentNullException error = Assert.Throws<ArgumentNullException>(() => SgfLexer.Tokenize(null!));

        Assert.Equal("text", error.ParamName);
    }

    private static void AssertTokens(string input, params (SgfTokenKind Kind, string Text)[] expected)
    {
        Assert.Equal(expected, SgfLexer.Tokenize(input).Select(t => (t.Kind, t.Text)));
    }
}
