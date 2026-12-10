using System.Globalization;
using GoEngine.Core;
using GoEngine.Sgf;
using Xunit;

namespace GoEngine.Tests.Sgf;

public class SgfGameMapperTests
{
    public static TheoryData<decimal, string> KomiTexts => new()
    {
        { 7.5m, "7.5" },
        { 7.50m, "7.5" },
        { 6m, "6" },
        { 6.000m, "6" },
        { 0m, "0" },
        { -0.0m, "0" },
        { -3.25m, "-3.25" },
        { 0.125m, "0.125" },
        { 0.0000001m, "0.0000001" },
        { RuleSet.MaxAbsKomi, "361" },
        { -RuleSet.MaxAbsKomi, "-361" },
    };

    [Fact]
    public void ToRecord_EmptyRoot_UsesFf4AndRuleSetDefaults()
    {
        GameRecord record = Map("(;)");

        Assert.Equal(RuleSet.Create(19), record.Rules);
        Assert.Empty(record.Moves);
    }

    [Fact]
    public void ToRecord_SizeWithoutKomi_UsesRuleSetDefaultKomi()
    {
        Assert.Equal(RuleSet.Create(9), Map("(;SZ[9])").Rules);
    }

    [Fact]
    public void ToRecord_RootProperties_SetSizeAndKomi()
    {
        Assert.Equal(RuleSet.Create(13, 6.5m), Map("(;FF[4]GM[1]SZ[13]KM[6.5])").Rules);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ToRecord_AllowSuicide_IsTakenFromTheArgument(bool allowSuicide)
    {
        Assert.Equal(RuleSet.Create(9, allowSuicide: allowSuicide), Map("(;SZ[9])", allowSuicide).Rules);
    }

    [Theory]
    [InlineData(9)]
    [InlineData(13)]
    [InlineData(19)]
    public void ToRecord_SupportedSize_IsUsed(int size)
    {
        Assert.Equal(size, Map($"(;SZ[{size}])").Rules.Size);
    }

    [Theory]
    [InlineData("7.5", "7.5")]
    [InlineData("-3", "-3")]
    [InlineData("+0.5", "0.5")]
    [InlineData("0", "0")]
    [InlineData("361", "361")]
    [InlineData("-361", "-361")]
    [InlineData("0.125", "0.125")]
    public void ToRecord_Komi_IsParsedWithTheInvariantCulture(string text, string expected)
    {
        Assert.Equal(decimal.Parse(expected, CultureInfo.InvariantCulture), Map($"(;SZ[9]KM[{text}])").Rules.Komi);
    }

    [Fact]
    public void ToRecord_Komi_DoesNotDependOnTheCurrentCulture()
    {
        CultureInfo saved = CultureInfo.CurrentCulture;
        try
        {
            // A decimal comma culture: "7.5" must still be seven and a half.
            CultureInfo.CurrentCulture = new CultureInfo("uk-UA");
            Assert.Equal(7.5m, Map("(;SZ[9]KM[7.5])").Rules.Komi);
        }
        finally
        {
            CultureInfo.CurrentCulture = saved;
        }
    }

    [Fact]
    public void ToRecord_Moves_AreReadInOrderWithTheirColors()
    {
        GameRecord record = Map("(;SZ[9];B[cc];W[dd];W[ee];B[])");

        Assert.Equal(
            [
                new GameMove(Color.Black, new Point(2, 2)),
                new GameMove(Color.White, new Point(3, 3)),
                new GameMove(Color.White, new Point(4, 4)),
                new GameMove(Color.Black, null),
            ],
            record.Moves);
    }

    [Theory]
    [InlineData(9, "aa", 0, 0)]
    [InlineData(9, "ia", 8, 0)]
    [InlineData(9, "ai", 0, 8)]
    [InlineData(9, "ii", 8, 8)]
    [InlineData(9, "ba", 1, 0)]
    [InlineData(9, "ab", 0, 1)]
    [InlineData(19, "sa", 18, 0)]
    [InlineData(19, "as", 0, 18)]
    [InlineData(19, "ss", 18, 18)]
    public void ToRecord_Coordinates_FirstLetterIsColumnSecondIsRowFromTheTop(int size, string value, int x, int y)
    {
        Assert.Equal(new GameMove(Color.Black, new Point(x, y)), Assert.Single(Map($"(;SZ[{size}];B[{value}])").Moves));
    }

    [Theory]
    [InlineData(9, "")]
    [InlineData(9, "tt")]
    [InlineData(19, "")]
    [InlineData(19, "tt")]
    public void ToRecord_EmptyOrTt_IsAPass(int size, string value)
    {
        // RuleSet allows sizes up to 19 only, so "tt" (column and row 20) is a pass on every reachable board.
        GameRecord record = Map($"(;SZ[{size}];B[{value}];W[{value}])");

        Assert.Equal([new GameMove(Color.Black, null), new GameMove(Color.White, null)], record.Moves);
    }

    [Fact]
    public void ToRecord_MoveInRootNode_IsRead()
    {
        Assert.Equal(new GameMove(Color.Black, new Point(2, 2)), Assert.Single(Map("(;SZ[9]B[cc])").Moves));
    }

    [Fact]
    public void ToRecord_MainLine_FollowsTheFirstVariationAtEveryBranch()
    {
        GameRecord record = Map("(;SZ[9];B[aa](;W[bb](;B[cc];W[dd])(;B[ee]))(;W[ff];B[gg]))");

        Assert.Equal(
            [
                new GameMove(Color.Black, new Point(0, 0)),
                new GameMove(Color.White, new Point(1, 1)),
                new GameMove(Color.Black, new Point(2, 2)),
                new GameMove(Color.White, new Point(3, 3)),
            ],
            record.Moves);
    }

    [Fact]
    public void ToRecord_OtherVariations_AreNotRead()
    {
        // Setup and off-board moves outside the main line would be errors if they were read.
        GameRecord record = Map("(;SZ[9](;B[aa])(;AB[bb]HA[2])(;W[zz]SZ[13]))");

        Assert.Equal(new GameMove(Color.Black, new Point(0, 0)), Assert.Single(record.Moves));
    }

    [Fact]
    public void ToRecord_UnknownProperties_AreIgnored()
    {
        GameRecord record = Map("(;FF[4]CA[UTF-8]AP[x:1]PB[Black]PW[White]RE[B+R]RU[Japanese]C[hi];B[cc]C[move]N[n]TR[aa][bb];W[]BL[30])");

        Assert.Equal(RuleSet.Create(19), record.Rules);
        Assert.Equal([new GameMove(Color.Black, new Point(2, 2)), new GameMove(Color.White, null)], record.Moves);
    }

    [Fact]
    public void ToRecord_Gm1_IsAccepted()
    {
        Assert.Empty(Map("(;GM[1])").Moves);
    }

    [Theory]
    [InlineData("(;GM[2])")]
    [InlineData("(;GM[x])")]
    [InlineData("(;GM[])")]
    [InlineData("(;GM[1][1])")]
    public void ToRecord_GameOtherThanGo_Throws(string text)
    {
        AssertMappingError(text);
    }

    [Theory]
    [InlineData("(;SZ[19:13])")]
    [InlineData("(;SZ[13:13])")]
    [InlineData("(;SZ[abc])")]
    [InlineData("(;SZ[])")]
    [InlineData("(;SZ[ 9])")]
    [InlineData("(;SZ[9.0])")]
    [InlineData("(;SZ[9][9])")]
    public void ToRecord_SizeNotOneSquareNumber_Throws(string text)
    {
        // FF[4]: a square board is SZ[n]; SZ[n:n] is illegal and rectangular boards are not supported.
        AssertMappingError(text);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("8")]
    [InlineData("20")]
    [InlineData("52")]
    [InlineData("-9")]
    [InlineData("99999999999")]
    public void ToRecord_SizeOutsideRuleSetRange_Throws(string size)
    {
        AssertMappingError($"(;SZ[{size}])");
    }

    [Theory]
    [InlineData("8")]
    [InlineData("20")]
    public void ToRecord_SizeRejectedByRuleSet_WrapsItsException(string size)
    {
        SgfMappingException error = AssertMappingError($"(;SZ[{size}])");

        Assert.IsType<ArgumentOutOfRangeException>(error.InnerException);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("7,5")]
    [InlineData("1e2")]
    [InlineData(" 7.5")]
    [InlineData("7.5 ")]
    [InlineData("0x10")]
    [InlineData("99999999999999999999999999999999")]
    public void ToRecord_KomiNotANumber_Throws(string komi)
    {
        AssertMappingError($"(;SZ[9]KM[{komi}])");
    }

    [Fact]
    public void ToRecord_KomiWithSeveralValues_Throws()
    {
        AssertMappingError("(;SZ[9]KM[7.5][6.5])");
    }

    // The message is what a user gets about an unsupported file, so each error says what is wrong.
    [Theory]
    [InlineData("(;GM[2])", "GM[2] is not Go (GM[1]).")]
    [InlineData("(;SZ[9:9])", "SZ[9:9] is not a square board size.")]
    [InlineData("(;KM[x])", "KM[x] is not a number.")]
    [InlineData("(;KM[1][2])", "KM must have exactly one value.")]
    [InlineData("(;SZ[1])", "Unsupported rules: ")]
    [InlineData("(;SZ[19]HA[2])", "HA and AB must come together: only fixed handicap placement is supported.")]
    [InlineData("(;SZ[19]HA[x]AB[dp][pd])", "HA[x] is not a number.")]
    [InlineData("(;SZ[19]HA[1]AB[dp])", "Unsupported handicap: ")]
    [InlineData("(;SZ[19]HA[2]AB[dp][tt])", "AB[tt] is not a point.")]
    [InlineData("(;SZ[19]HA[2]AB[dd][pp])", "AB is not the fixed placement of HA[2]: free placement is not supported.")]
    [InlineData("(;SZ[19]HA[2]AB[dp][pd]B[aa])", "A node holds both setup and a move.")]
    [InlineData("(;B[aa]W[bb])", "A node holds both B and W.")]
    [InlineData("(;;AB[aa])", "AB is allowed only in the root node.")]
    [InlineData("(;;SZ[9])", "SZ is allowed only in the root node.")]
    [InlineData("(;AW[aa])", "AW (setup) is not supported.")]
    [InlineData("(;SZ[9];B[zz])", "[zz] is not a point on a 9x9 board.")]
    public void ToRecord_Error_MessageSaysWhatIsWrong(string text, string expected)
    {
        SgfMappingException error = AssertMappingError(text);

        Assert.StartsWith(expected, error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("362")]
    [InlineData("-361.5")]
    public void ToRecord_KomiRejectedByRuleSet_WrapsItsException(string komi)
    {
        SgfMappingException error = AssertMappingError($"(;SZ[9]KM[{komi}])");

        Assert.IsType<ArgumentOutOfRangeException>(error.InnerException);
    }

    [Theory]
    [InlineData("a")]
    [InlineData("abc")]
    [InlineData("ja")]
    [InlineData("aj")]
    [InlineData("jj")]
    [InlineData("ta")]
    [InlineData("Aa")]
    [InlineData("aA")]
    [InlineData("a1")]
    [InlineData("  ")]
    public void ToRecord_MoveNotAPointOnTheBoard_Throws(string value)
    {
        AssertMappingError($"(;SZ[9];B[{value}])");
    }

    [Theory]
    [InlineData("(;SZ[9];B[aa][bb])")]
    [InlineData("(;SZ[9];W[aa][])")]
    public void ToRecord_MoveWithSeveralValues_Throws(string text)
    {
        AssertMappingError(text);
    }

    [Fact]
    public void ToRecord_BlackAndWhiteMoveInOneNode_Throws()
    {
        // FF[4]: B and W must not be mixed in one node.
        AssertMappingError("(;SZ[9];B[aa]W[bb])");
    }

    [Theory]
    [InlineData("AB")]
    [InlineData("AW")]
    [InlineData("AE")]
    [InlineData("HA")]
    [InlineData("PL")]
    public void ToRecord_SetupOrHandicapInRoot_Throws(string identifier)
    {
        // Free setup is not supported; HA and AB only together as a fixed handicap (HandicapGameTests).
        AssertMappingError($"(;SZ[9]{identifier}[aa])");
    }

    [Theory]
    [InlineData("AB")]
    [InlineData("AW")]
    [InlineData("AE")]
    [InlineData("HA")]
    [InlineData("PL")]
    public void ToRecord_SetupOrHandicapLaterInMainLine_Throws(string identifier)
    {
        AssertMappingError($"(;SZ[9];B[cc](;W[dd];{identifier}[aa])(;W[ee]))");
    }

    [Theory]
    [InlineData("SZ[9]")]
    [InlineData("GM[1]")]
    [InlineData("KM[7.5]")]
    public void ToRecord_RootPropertyOutsideRoot_Throws(string property)
    {
        // Catches: a size or komi read after moves were already mapped with the old one.
        AssertMappingError($"(;SZ[9];B[cc];{property})");
    }

    [Fact]
    public void ToRecord_NullTree_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => SgfGameMapper.ToRecord(null!));
    }

    [Fact]
    public void ToTree_Record_WritesRootPropertiesAndMoves()
    {
        GameRecord record = new(
            RuleSet.Create(9, 6.5m),
            [new GameMove(Color.Black, new Point(2, 2)), new GameMove(Color.White, null), new GameMove(Color.White, new Point(3, 4))]);

        Assert.Equal("(;FF[4]GM[1]SZ[9]KM[6.5];B[cc];W[];W[de])", SgfWriter.Write(SgfGameMapper.ToTree(record)));
    }

    [Fact]
    public void ToTree_NoMoves_WritesOnlyTheRoot()
    {
        GameRecord record = new(RuleSet.Create(19), []);

        Assert.Equal("(;FF[4]GM[1]SZ[19]KM[7.5])", SgfWriter.Write(SgfGameMapper.ToTree(record)));
    }

    [Fact]
    public void ToTree_AllowSuicide_IsNotWritten()
    {
        // FF[4] has no property for it; ToRecord takes it as an argument instead.
        GameRecord record = new(RuleSet.Create(9, allowSuicide: true), []);

        Assert.Equal("(;FF[4]GM[1]SZ[9]KM[7.5])", SgfWriter.Write(SgfGameMapper.ToTree(record)));
    }

    [Theory]
    [InlineData(0, 0, "aa")]
    [InlineData(18, 0, "sa")]
    [InlineData(0, 18, "as")]
    [InlineData(18, 18, "ss")]
    [InlineData(1, 0, "ba")]
    public void ToTree_Coordinates_WriteColumnThenRow(int x, int y, string value)
    {
        GameRecord record = new(RuleSet.Create(19), [new GameMove(Color.Black, new Point(x, y))]);

        Assert.Equal($"(;FF[4]GM[1]SZ[19]KM[7.5];B[{value}])", SgfWriter.Write(SgfGameMapper.ToTree(record)));
    }

    [Theory]
    [MemberData(nameof(KomiTexts))]
    public void ToTree_Komi_IsWrittenInvariantAndWithoutTrailingZeros(decimal komi, string text)
    {
        GameRecord record = new(RuleSet.Create(9, komi), []);

        Assert.Equal($"(;FF[4]GM[1]SZ[9]KM[{text}])", SgfWriter.Write(SgfGameMapper.ToTree(record)));
    }

    [Fact]
    public void ToTree_Komi_DoesNotDependOnTheCurrentCulture()
    {
        CultureInfo saved = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("uk-UA");
            GameRecord record = new(RuleSet.Create(9, -6.5m), []);

            Assert.Equal("(;FF[4]GM[1]SZ[9]KM[-6.5])", SgfWriter.Write(SgfGameMapper.ToTree(record)));
        }
        finally
        {
            CultureInfo.CurrentCulture = saved;
        }
    }

    [Fact]
    public void ToTree_NullRecord_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => SgfGameMapper.ToTree(null!));
    }

    private static GameRecord Map(string text, bool allowSuicide = false)
    {
        return SgfGameMapper.ToRecord(Assert.Single(SgfParser.Parse(text).GameTrees), allowSuicide);
    }

    private static SgfMappingException AssertMappingError(string text)
    {
        SgfGameTree tree = Assert.Single(SgfParser.Parse(text).GameTrees);

        return Assert.Throws<SgfMappingException>(() => SgfGameMapper.ToRecord(tree));
    }
}
