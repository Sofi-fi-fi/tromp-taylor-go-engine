using Xunit;

namespace GoEngine.Tests.Gtp;

public class GtpBoardCommandTests
{
    [Theory]
    [InlineData(9)]
    [InlineData(13)]
    [InlineData(19)]
    public void Boardsize_InRange_IsAccepted(int size)
    {
        var session = new GtpSession(null);

        Assert.Equal("=3\n\n", session.Run($"3 boardsize {size}"));
        Assert.Equal(size, session.Factory.NewGames[^1].Size);
    }

    [Theory]
    [InlineData(8)]
    [InlineData(20)]
    [InlineData(5)]
    [InlineData(25)]
    [InlineData(0)]
    [InlineData(-1)]
    public void Boardsize_OutOfRange_IsUnacceptableSize(int size)
    {
        // Bug-lab 6: the range is RuleSet's; sizes the adapter might accept on its own (5-25) are refused.
        Assert.Equal("?3 unacceptable size\n\n", new GtpSession(null).Run($"3 boardsize {size}"));
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("9.0")]
    [InlineData("9x")]
    [InlineData("99999999999")]
    public void Boardsize_NotAnInt_IsSyntaxError(string size)
    {
        Assert.Equal("? syntax error\n\n", new GtpSession(null).Run("boardsize " + size));
    }

    [Fact]
    public void Boardsize_Valid_ClearsTheBoard()
    {
        var session = new GtpSession(null);
        session.Setup("play b a1", "boardsize 9");

        Assert.Equal("=\n\n", session.Run("play w a1"));
    }

    [Fact]
    public void Boardsize_SameSize_ClearsTheBoardAndHistory()
    {
        var session = new GtpSession();
        session.Setup("play b a1", "boardsize 9");

        Assert.Equal("? cannot undo\n\n", session.Run("undo"));
        Assert.Equal("=\n\n", session.Run("play w a1"));
    }

    [Fact]
    public void Boardsize_Rejected_KeepsBoardAndSize()
    {
        var session = new GtpSession(null);
        session.Setup("play b a1");

        Assert.Equal("? unacceptable size\n\n", session.Run("boardsize 20"));
        Assert.Equal("? illegal move\n\n", session.Run("play w a1"));
        Assert.Equal("=\n\n", session.Run("play w t19"));
    }

    [Fact]
    public void StartingBoard_Is19x19()
    {
        var session = new GtpSession(null);

        Assert.Equal("=\n\n", session.Run("play b t19"));
        Assert.Equal("? illegal move\n\n", session.Run("play b u1"));
    }

    [Fact]
    public void ClearBoard_EmptiesBoardAndHistory()
    {
        var session = new GtpSession();
        session.Setup("play b a1", "play w b1");

        Assert.Equal("=5\n\n", session.Run("5 clear_board"));
        Assert.Equal("? cannot undo\n\n", session.Run("undo"));
        Assert.Equal("=\n\n", session.Run("play w a1"));
    }

    [Fact]
    public void ClearBoard_KeepsSize()
    {
        var session = new GtpSession();
        session.Setup("clear_board");

        Assert.Equal(9, session.Factory.NewGames[^1].Size);
    }

    [Fact]
    public void ClearBoard_FactoryThrows_FailsWithItsMessageAndSessionContinues()
    {
        // GTP3: an exception from a handler becomes a failure response.
        var session = new GtpSession();
        session.Factory.FailNewGame = true;

        Assert.Equal("?7 factory failure\n\n", session.Run("7 clear_board"));
        Assert.Equal("= GoEngine\n\n", session.Run("name"));
    }

    [Theory]
    [InlineData("7.50", "W+7.5")]
    [InlineData("0.5", "W+0.5")]
    [InlineData("-3.5", "B+3.5")]
    [InlineData("1e1", "W+10")]
    [InlineData("361", "W+361")]
    [InlineData("-361", "B+361")]
    [InlineData("1000", "W+1000")]
    [InlineData("-1000", "B+1000")]
    [InlineData("79228162514264337593543949974", "W+79228162514264337593543949974")]
    [InlineData("-79228162514264337593543949974", "B+79228162514264337593543949974")]
    public void Komi_Number_IsUsedInScore(string komi, string score)
    {
        // Empty board: no area for either side, so the score is komi alone.
        var session = new GtpSession();

        Assert.Equal("=2\n\n", session.Run("2 komi " + komi));
        Assert.Equal($"= {score}\n\n", session.Run("final_score"));
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("7,5")]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("1e400")]
    [InlineData("79228162514264337593543949975")]
    [InlineData("-79228162514264337593543949975")]
    public void Komi_NotAKomi_IsSyntaxErrorAndKeepsKomi(string komi)
    {
        // 79228162514264337593543949975 = decimal.MaxValue - 361 + 1: the margin could overflow.
        var session = new GtpSession();
        session.Setup("komi 0.5");

        Assert.Equal("? syntax error\n\n", session.Run("komi " + komi));
        Assert.Equal("= W+0.5\n\n", session.Run("final_score"));
    }

    [Fact]
    public void Komi_SurvivesClearBoard()
    {
        var session = new GtpSession();
        session.Setup("komi 0.5", "play b e5", "clear_board");

        Assert.Equal("= W+0.5\n\n", session.Run("final_score"));
    }

    [Fact]
    public void Komi_SurvivesBoardsize()
    {
        var session = new GtpSession(null);
        session.Setup("komi 0.5", "boardsize 9");

        Assert.Equal("= W+0.5\n\n", session.Run("final_score"));
    }

    [Fact]
    public void Komi_MidGame_KeepsBoardAndHistory()
    {
        var session = new GtpSession();
        session.Setup("play b e5", "komi 0.5");

        Assert.Equal("? illegal move\n\n", session.Run("play w e5"));
        Assert.Equal("=\n\n", session.Run("undo"));
        Assert.Equal("= W+0.5\n\n", session.Run("final_score"));
    }

    [Theory]
    [InlineData("boardsize")]
    [InlineData("boardsize 9 9")]
    [InlineData("clear_board x")]
    [InlineData("komi")]
    [InlineData("komi 1 2")]
    public void WrongArgumentCount_IsSyntaxError(string line)
    {
        Assert.Equal("? syntax error\n\n", new GtpSession(null).Run(line));
    }
}
