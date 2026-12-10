using GoEngine.Sgf;
using Xunit;
using static GoEngine.Tests.Sgf.Trees;

namespace GoEngine.Tests.Sgf;

public class SgfParserTests
{
    private const int DeepNesting = 100_000;

    [Fact]
    public void Parse_SingleGameTree_ReturnsItsNodesInOrder()
    {
        SgfCollection expected = new(
            T([N(P("FF", "4"), P("SZ", "9")), N(P("B", "cc")), N(P("W", "dd"))]));

        Assert.Equal(expected, SgfParser.Parse("(;FF[4]SZ[9];B[cc];W[dd])"));
    }

    [Fact]
    public void Parse_SeveralGameTrees_ReturnsAllInOrder()
    {
        SgfCollection expected = new(T([N(P("A", "1"))]), T([N(P("B", "2"))]), T([N(P("C", "3"))]));

        Assert.Equal(expected, SgfParser.Parse("(;A[1])(;B[2])\n(;C[3])"));
    }

    [Fact]
    public void Parse_NodesWithoutProperties_AreKept()
    {
        SgfCollection expected = new(T([N(), N(P("B", "aa")), N()]));

        Assert.Equal(expected, SgfParser.Parse("(;;B[aa];)"));
    }

    [Fact]
    public void Parse_PropertyWithSeveralValues_KeepsValuesInOrder()
    {
        SgfCollection expected = new(T([N(P("AB", "aa", "bb", "cc"))]));

        Assert.Equal(expected, SgfParser.Parse("(;AB[aa][bb] \n[cc])"));
    }

    [Fact]
    public void Parse_PropertiesInNode_KeepTheirOrder()
    {
        SgfCollection expected = new(T([N(P("SZ", "9"), P("FF", "4"), P("GM", "1"))]));

        Assert.Equal(expected, SgfParser.Parse("(;SZ[9]FF[4]GM[1])"));
    }

    [Fact]
    public void Parse_SameIdentifierInDifferentNodes_IsAllowed()
    {
        SgfCollection expected = new(T([N(P("B", "aa")), N(P("B", "bb"))]));

        Assert.Equal(expected, SgfParser.Parse("(;B[aa];B[bb])"));
    }

    [Fact]
    public void Parse_Values_AreStoredUnescaped()
    {
        SgfCollection expected = new(T([N(P("C", "a]b\\cd"))]));

        Assert.Equal(expected, SgfParser.Parse("(;C[a\\]b\\\\c\\\nd])"));
    }

    [Fact]
    public void Parse_WhitespaceBetweenTokens_IsSkipped()
    {
        SgfCollection expected = new(T([N(P("A", "1")), N(P("B", "2"))], T([N(P("C", "3"))])));

        Assert.Equal(expected, SgfParser.Parse(" \r\n( ;A[1]\t; B [2] (\n;C[3] ) ) \n"));
    }

    [Fact]
    public void Parse_VariationsOneLevelDeep_AreKept()
    {
        SgfCollection expected = new(
            T([N(P("A", "1")), N(P("B", "2"))], T([N(P("C", "3"))]), T([N(P("D", "4")), N(P("E", "5"))])));

        Assert.Equal(expected, SgfParser.Parse("(;A[1];B[2](;C[3])(;D[4];E[5]))"));
    }

    [Fact]
    public void Parse_VariationsTwoLevelsDeep_AreKept()
    {
        SgfCollection expected = new(
            T(
                [N(P("A", "1"))],
                T([N(P("B", "2"))], T([N(P("C", "3"))]), T([N(P("D", "4"))])),
                T([N(P("E", "5"))])));

        Assert.Equal(expected, SgfParser.Parse("(;A[1](;B[2](;C[3])(;D[4]))(;E[5]))"));
    }

    [Fact]
    public void Parse_VariationsThreeLevelsDeep_AreKept()
    {
        SgfCollection expected = new(
            T(
                [N(P("A", "1"))],
                T(
                    [N(P("B", "2"))],
                    T([N(P("C", "3"))], T([N(P("D", "4"))]), T([N(P("E", "5"))])),
                    T([N(P("F", "6"))])),
                T([N(P("G", "7"))])));

        Assert.Equal(expected, SgfParser.Parse("(;A[1](;B[2](;C[3](;D[4])(;E[5]))(;F[6]))(;G[7]))"));
    }

    [Fact]
    public void Parse_VariationAfterSequence_IsNotMergedIntoTheSequence()
    {
        // Catches: a single variation flattened into its parent's sequence.
        SgfCollection parsed = SgfParser.Parse("(;A[1](;B[2]))");

        Assert.Equal(new SgfCollection(T([N(P("A", "1"))], T([N(P("B", "2"))]))), parsed);
        Assert.NotEqual(new SgfCollection(T([N(P("A", "1")), N(P("B", "2"))])), parsed);
    }

    [Theory]
    [InlineData("", 0, 1, 1)]
    [InlineData("  \n ", 4, 2, 2)]
    public void Parse_EmptyCollection_ThrowsAtEndOfInput(string input, int offset, int line, int column)
    {
        AssertParseError(input, offset, line, column);
    }

    [Theory]
    [InlineData("(;FF)", 2, 1, 3)]
    [InlineData("(;FF;B[aa])", 2, 1, 3)]
    [InlineData("(;B[aa]\n  FF)", 10, 2, 3)]
    [InlineData("(;B[aa]FF(;W[bb]))", 7, 1, 8)]
    public void Parse_PropertyWithoutValue_ThrowsAtIdentifier(string input, int offset, int line, int column)
    {
        AssertParseError(input, offset, line, column);
    }

    [Theory]
    [InlineData("()", 1, 1, 2)]
    [InlineData("((;A[b]))", 1, 1, 2)]
    [InlineData("(;A[b](\n))", 8, 2, 1)]
    public void Parse_TreeWithoutNode_ThrowsWhereTheNodeShouldStart(string input, int offset, int line, int column)
    {
        AssertParseError(input, offset, line, column);
    }

    [Theory]
    [InlineData("(;A[b]", 0, 1, 1)]
    [InlineData("(;A[b](;C[d])", 0, 1, 1)]
    [InlineData("(;A[b](;C[d]", 6, 1, 7)]
    [InlineData("(;A[b])\n(", 8, 2, 1)]
    public void Parse_UnclosedTree_ThrowsAtInnermostUnclosedParenthesis(string input, int offset, int line, int column)
    {
        AssertParseError(input, offset, line, column);
    }

    [Theory]
    [InlineData("(;A[b]))", 7, 1, 8)]
    [InlineData(")", 0, 1, 1)]
    [InlineData(";A[b]", 0, 1, 1)]
    [InlineData("A[b]", 0, 1, 1)]
    [InlineData("[b]", 0, 1, 1)]
    [InlineData("(;A[b]);", 7, 1, 8)]
    [InlineData("(;A[b])[c]", 7, 1, 8)]
    public void Parse_TokenOutsideGameTree_ThrowsAtThatToken(string input, int offset, int line, int column)
    {
        AssertParseError(input, offset, line, column);
    }

    [Theory]
    [InlineData("(;[b])", 2, 1, 3)]
    [InlineData("([b])", 1, 1, 2)]
    [InlineData("(A[b])", 1, 1, 2)]
    [InlineData("(;A[b](;C[d]);E[f])", 13, 1, 14)]
    [InlineData("(;A[b](;C[d])E[f])", 13, 1, 14)]
    [InlineData("(;A[b](;C[d])[e])", 13, 1, 14)]
    public void Parse_TokenOutOfPlaceInGameTree_ThrowsAtThatToken(string input, int offset, int line, int column)
    {
        AssertParseError(input, offset, line, column);
    }

    [Theory]
    [InlineData("(;B[aa]B[bb])", 7, 1, 8)]
    [InlineData("(;B[aa]W[bb]\nB[cc])", 13, 2, 1)]
    public void Parse_DuplicateIdentifierInNode_ThrowsAtSecondOccurrence(string input, int offset, int line, int column)
    {
        AssertParseError(input, offset, line, column);
    }

    [Theory]
    [InlineData("(;fF[4])", 2, 1, 3)]
    [InlineData("(;C[abc", 3, 1, 4)]
    public void Parse_LexerError_ThrowsSgfParseExceptionWithPosition(string input, int offset, int line, int column)
    {
        AssertParseError(input, offset, line, column);
    }

    // The message is what a user gets about a broken file, so each error says what is wrong.
    [Theory]
    [InlineData("  ", "The collection is empty: expected '('.")]
    [InlineData("(", "Game tree is not closed with ')'.")]
    [InlineData("(;A[1]", "Game tree is not closed with ')'.")]
    [InlineData("(;A[1](;B[2])C[3])", "Unexpected 'C': expected '(' or ')'.")]
    [InlineData("(;A[1]);", "Unexpected ';': expected '('.")]
    [InlineData("()", "Unexpected ')': a game tree starts with a node ';'.")]
    [InlineData("(;A[1]A[2])", "Property A appears twice in one node.")]
    [InlineData("(;A)", "Property A has no value.")]
    public void Parse_Error_MessageSaysWhatIsWrong(string input, string expected)
    {
        SgfParseException error = Assert.Throws<SgfParseException>(() => SgfParser.Parse(input));

        Assert.StartsWith(expected, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Parse_DeepNesting_ParsesWithoutOverflowingTheStack()
    {
        string text = string.Concat(Enumerable.Repeat("(;A[x]", DeepNesting)) + new string(')', DeepNesting);

        SgfCollection parsed = SgfParser.Parse(text);

        Assert.Equal(DeepNesting, Depth(Assert.Single(parsed.GameTrees)));
    }

    [Fact]
    public void Parse_DeepNestingUnclosed_ThrowsAtInnermostParenthesis()
    {
        string text = string.Concat(Enumerable.Repeat("(;", DeepNesting));

        AssertParseError(text, 2 * (DeepNesting - 1), 1, (2 * (DeepNesting - 1)) + 1);
    }

    private static void AssertParseError(string input, int offset, int line, int column)
    {
        SgfParseException error = Assert.Throws<SgfParseException>(() => SgfParser.Parse(input));

        Assert.Equal((offset, line, column), (error.Offset, error.Line, error.Column));
    }
}
