using GoEngine.Sgf;
using Xunit;
using static GoEngine.Tests.Sgf.Trees;

namespace GoEngine.Tests.Sgf;

public class SgfWriterTests
{
    private const int DeepNesting = 100_000;

    [Fact]
    public void Write_SmallGame_WritesCompactText()
    {
        SgfGameTree tree = T(
            [N(P("FF", "4"), P("GM", "1"), P("SZ", "9"), P("KM", "7.5")), N(P("B", "cc")), N(P("W", "dd"))]);

        Assert.Equal("(;FF[4]GM[1]SZ[9]KM[7.5];B[cc];W[dd])", SgfWriter.Write(tree));
    }

    [Fact]
    public void Write_NodesWithoutProperties_WritesSemicolonsOnly()
    {
        Assert.Equal("(;;B[aa];)", SgfWriter.Write(T([N(), N(P("B", "aa")), N()])));
    }

    [Fact]
    public void Write_PropertyWithSeveralValues_WritesEachInBrackets()
    {
        Assert.Equal("(;AB[aa][bb][cc])", SgfWriter.Write(T([N(P("AB", "aa", "bb", "cc"))])));
    }

    [Fact]
    public void Write_EmptyValue_WritesEmptyBrackets()
    {
        Assert.Equal("(;B[])", SgfWriter.Write(T([N(P("B", ""))])));
    }

    [Fact]
    public void Write_Variations_WritesThemAfterTheSequence()
    {
        SgfGameTree tree = T(
            [N(P("A", "1")), N(P("B", "2"))],
            T([N(P("C", "3"))]),
            T([N(P("D", "4")), N(P("E", "5"))]));

        Assert.Equal("(;A[1];B[2](;C[3])(;D[4];E[5]))", SgfWriter.Write(tree));
    }

    [Fact]
    public void Write_VariationsThreeLevelsDeep_WritesAllLevels()
    {
        SgfGameTree tree = T(
            [N(P("A", "1"))],
            T(
                [N(P("B", "2"))],
                T([N(P("C", "3"))], T([N(P("D", "4"))]), T([N(P("E", "5"))])),
                T([N(P("F", "6"))])),
            T([N(P("G", "7"))]));

        Assert.Equal("(;A[1](;B[2](;C[3](;D[4])(;E[5]))(;F[6]))(;G[7]))", SgfWriter.Write(tree));
    }

    [Fact]
    public void Write_Collection_WritesGameTreesOneAfterAnother()
    {
        SgfCollection collection = new(T([N(P("A", "1"))]), T([N(P("B", "2"))]));

        Assert.Equal("(;A[1])(;B[2])", SgfWriter.Write(collection));
    }

    [Theory]
    [InlineData(@"\", @"\\")]
    [InlineData("]", @"\]")]
    [InlineData(@"\]", @"\\\]")]
    [InlineData(@"]\", @"\]\\")]
    [InlineData("]abc", @"\]abc")]
    [InlineData("abc]", @"abc\]")]
    [InlineData(@"\abc", @"\\abc")]
    [InlineData(@"abc\", @"abc\\")]
    [InlineData("a]]b", @"a\]\]b")]
    [InlineData(@"a\\b", @"a\\\\b")]
    public void Write_BackslashAndClosingBracket_AreEscaped(string value, string written)
    {
        Assert.Equal("(;C[" + written + "])", SgfWriter.Write(T([N(P("C", value))])));
    }

    [Theory]
    [InlineData("[")]
    [InlineData(":")]
    [InlineData("(;)")]
    [InlineData("a\r\nb\n\rc\rd\ne")]
    [InlineData(" \t ")]
    public void Write_OtherCharacters_AreWrittenAsIs(string value)
    {
        Assert.Equal("(;C[" + value + "])", SgfWriter.Write(T([N(P("C", value))])));
    }

    [Fact]
    public void Write_ValueWithEscapes_ParsesBackToTheSameValue()
    {
        // Catches: a trailing backslash written unescaped, which would escape the closing bracket.
        SgfGameTree tree = T([N(P("C", @"a\"), P("D", @"]\]"), P("E", "x\\\ny"))]);

        Assert.Equal(new SgfCollection(tree), SgfParser.Parse(SgfWriter.Write(tree)));
    }

    [Fact]
    public void Write_DeepNesting_WritesWithoutOverflowingTheStack()
    {
        string expected = string.Concat(Enumerable.Repeat("(;A[x]", DeepNesting)) + new string(')', DeepNesting);

        Assert.Equal(expected, SgfWriter.Write(Nested(DeepNesting)));
    }

    [Fact]
    public void Write_NullArgument_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => SgfWriter.Write((SgfCollection)null!));
        Assert.Throws<ArgumentNullException>(() => SgfWriter.Write((SgfGameTree)null!));
    }
}
