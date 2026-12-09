using Xunit;

namespace GoEngine.Tests.Gtp;

public class GtpScoreAndBoardTests
{
    [Fact]
    public void FinalScore_FreshEngine_UsesDefaultKomi()
    {
        // The default komi is RuleSet.Create's default, 7.5.
        Assert.Equal("=1 W+7.5\n\n", new GtpSession(null).Run("1 final_score"));
    }

    [Fact]
    public void FinalScore_Draw_IsZero()
    {
        var session = new GtpSession();
        session.Setup("komi 0");

        Assert.Equal("= 0\n\n", session.Run("final_score"));
    }

    [Fact]
    public void FinalScore_BlackAhead_IsBPlusMargin()
    {
        // Black's one stone reaches all 81 points.
        var session = new GtpSession();
        session.Setup("komi 0.5", "play b e5");

        Assert.Equal("= B+80.5\n\n", session.Run("final_score"));
    }

    [Theory]
    [InlineData("361", "0")]
    [InlineData("361.5", "W+0.5")]
    [InlineData("361.50", "W+0.5")]
    [InlineData("1000", "W+639")]
    [InlineData("1000.000", "W+639")]
    public void FinalScore_KomiBeyondBlackArea_IsNotClamped(string komi, string score)
    {
        // Black's one stone reaches all 361 points of 19x19; clamping komi to 361 would turn W+639 into a draw.
        var session = new GtpSession(19);
        session.Setup("komi " + komi, "play b k10");

        Assert.Equal($"= {score}\n\n", session.Run("final_score"));
    }

    [Fact]
    public void FinalScore_WholeMargin_HasNoDecimalPoint()
    {
        var session = new GtpSession();
        session.Setup("komi 0", "play w e5");

        Assert.Equal("= W+81\n\n", session.Run("final_score"));
    }

    [Theory]
    [InlineData("7.50", "W+7.5")]
    [InlineData("7.00", "W+7")]
    [InlineData("7.0500", "W+7.05")]
    public void FinalScore_KomiWithTrailingZeros_PrintsWithout(string komi, string score)
    {
        // Catches: decimal keeps the scale it was parsed with, so 7.50 prints as 7.50 by default.
        var session = new GtpSession();
        session.Setup("komi " + komi);

        Assert.Equal($"= {score}\n\n", session.Run("final_score"));
    }

    [Theory]
    [InlineData("0.0000001", "W+0.0000001")]
    [InlineData("-0.0000001", "B+0.0000001")]
    [InlineData("0.0000000000000000000000000001", "W+0.0000000000000000000000000001")]
    public void FinalScore_TinyKomi_HasNoExponent(string komi, string score)
    {
        // Catches: G29 prints 0.0000001m as 1E-07. The last case is decimal's smallest step, scale 28.
        var session = new GtpSession();
        session.Setup("komi " + komi);

        Assert.Equal($"= {score}\n\n", session.Run("final_score"));
    }

    [Theory]
    [InlineData("7.50", "B+73.5")]
    [InlineData("80.50", "B+0.5")]
    [InlineData("81.00", "0")]
    [InlineData("81.0000001", "W+0.0000001")]
    public void FinalScore_ScaledKomiWithStones_HasNoTrailingZeros(string komi, string score)
    {
        // Black's one stone reaches all 81 points of 9x9; margin = 81 - komi.
        var session = new GtpSession();
        session.Setup("komi " + komi, "play b e5");

        Assert.Equal($"= {score}\n\n", session.Run("final_score"));
    }

    [Fact]
    public void FinalScore_WithArgument_IsSyntaxError()
    {
        Assert.Equal("? syntax error\n\n", new GtpSession(null).Run("final_score x"));
    }

    [Fact]
    public void Showboard_SmallPosition_DrawsColumnsRowsAndStones()
    {
        var session = new GtpSession();
        session.Setup("play b c3", "play w d4");

        string expected =
            "=2\n" +
            "  A B C D E F G H J\n" +
            "9 . . . . . . . . .\n" +
            "8 . . . . . . . . .\n" +
            "7 . . . . . . . . .\n" +
            "6 . . . . . . . . .\n" +
            "5 . . . . . . . . .\n" +
            "4 . . . O . . . . .\n" +
            "3 . . X . . . . . .\n" +
            "2 . . . . . . . . .\n" +
            "1 . . . . . . . . .\n" +
            "\n";
        Assert.Equal(expected, session.Run("2 showboard"));
    }

    [Fact]
    public void Showboard_19x19_AlignsTwoDigitRows()
    {
        string[] lines = new GtpSession(null).Run("showboard").Split('\n');

        string emptyRow = string.Concat(Enumerable.Repeat(" .", 19));
        Assert.Equal(23, lines.Length);
        Assert.Equal("   A B C D E F G H J K L M N O P Q R S T", lines[1]);
        Assert.Equal("19" + emptyRow, lines[2]);
        Assert.Equal(" 9" + emptyRow, lines[12]);
        Assert.Equal(" 1" + emptyRow, lines[20]);
    }

    [Fact]
    public void Showboard_WithArgument_IsSyntaxError()
    {
        Assert.Equal("? syntax error\n\n", new GtpSession(null).Run("showboard x"));
    }
}
