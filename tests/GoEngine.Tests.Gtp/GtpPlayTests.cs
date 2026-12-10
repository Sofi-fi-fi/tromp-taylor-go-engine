using GoEngine.Core;
using Xunit;

namespace GoEngine.Tests.Gtp;

public class GtpPlayTests
{
    [Theory]
    [InlineData(9, "A1", 0, 8)]
    [InlineData(9, "a1", 0, 8)]
    [InlineData(9, "J1", 8, 8)]
    [InlineData(9, "j9", 8, 0)]
    [InlineData(9, "A9", 0, 0)]
    [InlineData(9, "H5", 7, 4)]
    [InlineData(9, "J5", 8, 4)]
    [InlineData(19, "A1", 0, 18)]
    [InlineData(19, "T1", 18, 18)]
    [InlineData(19, "t19", 18, 0)]
    [InlineData(19, "T19", 18, 0)]
    [InlineData(19, "J1", 8, 18)]
    [InlineData(19, "A19", 0, 0)]
    [InlineData(19, "K10", 9, 9)]
    public void Play_Vertex_MapsToPoint(int size, string vertex, int x, int y)
    {
        // Rows count from the bottom, Point.Y from the top; column letters skip I (H5 then J5).
        var session = new GtpSession(size);

        Assert.Equal("=\n\n", session.Run("play b " + vertex));
        Assert.Equal((new Point(x, y), Color.Black, MoveStatus.Ok), session.LastMove);
    }

    [Theory]
    [InlineData("b", Color.Black)]
    [InlineData("B", Color.Black)]
    [InlineData("black", Color.Black)]
    [InlineData("BLACK", Color.Black)]
    [InlineData("w", Color.White)]
    [InlineData("W", Color.White)]
    [InlineData("white", Color.White)]
    [InlineData("White", Color.White)]
    public void Play_Color_IsCaseInsensitive(string color, Color expected)
    {
        var session = new GtpSession();

        Assert.Equal("=\n\n", session.Run($"play {color} c3"));
        Assert.Equal(expected, session.LastMove.Color);
    }

    [Fact]
    public void Play_SameColorTwice_BothAccepted()
    {
        var session = new GtpSession();
        session.Setup("play w a1", "play w b1");

        Assert.All(session.Factory.Moves, move => Assert.Equal((Color.White, MoveStatus.Ok), (move.Color, move.Status)));
        Assert.Equal(2, session.Factory.Moves.Count);
    }

    [Theory]
    [InlineData("b pass", Color.Black)]
    [InlineData("w PASS", Color.White)]
    [InlineData("white Pass", Color.White)]
    public void Play_Pass_PassesForThatColor(string move, Color color)
    {
        var session = new GtpSession();

        Assert.Equal("=\n\n", session.Run("play " + move));
        Assert.Equal((null, color, MoveStatus.Ok), session.LastMove);
    }

    [Theory]
    [InlineData("b")]
    [InlineData("w")]
    public void Play_Occupied_IsIllegalMove(string color)
    {
        var session = new GtpSession();
        session.Setup("play b c3");

        Assert.Equal("?4 illegal move\n\n", session.Run($"4 play {color} c3"));
    }

    [Fact]
    public void Play_BlackSuicide_IsIllegalMove()
    {
        var session = new GtpSession();
        session.Setup("play w a2", "play w b1");

        Assert.Equal("? illegal move\n\n", session.Run("play b a1"));
    }

    [Fact]
    public void Play_WhiteSuicide_IsIllegalMove()
    {
        var session = new GtpSession();
        session.Setup("play b a2", "play b b1");

        Assert.Equal("? illegal move\n\n", session.Run("play w a1"));
    }

    [Fact]
    public void Play_KoRecapture_IsIllegalMove()
    {
        // Rule 6: Black C2 captures B2; White B2 would retake and repeat the earlier coloring.
        var session = new GtpSession();
        session.Setup(
            "play b b3", "play w c3", "play b a2", "play w b2",
            "play b b1", "play w d2", "play w c1", "play b c2");

        Assert.Equal("? illegal move\n\n", session.Run("play w b2"));
        Assert.Equal(MoveStatus.Superko, session.LastMove.Status);
    }

    [Theory]
    [InlineData("b a1")]
    [InlineData("w a1")]
    [InlineData("b pass")]
    [InlineData("w pass")]
    public void Play_AfterTwoPasses_IsIllegalMove(string move)
    {
        var session = new GtpSession();
        session.Setup("play b pass", "play w pass");

        Assert.Equal("? illegal move\n\n", session.Run("play " + move));
    }

    [Theory]
    [InlineData("k5")]
    [InlineData("a10")]
    [InlineData("z25")]
    [InlineData("U1")]
    public void Play_VertexOffThe9x9Board_IsIllegalMove(string vertex)
    {
        // Spec 2.11 and 3.2.1 define vertices up to Z25; a vertex the board does not have is an illegal move.
        Assert.Equal("? illegal move\n\n", new GtpSession().Run("play b " + vertex));
    }

    [Theory]
    [InlineData("i5")]
    [InlineData("a0")]
    [InlineData("a01")]
    [InlineData("a26")]
    [InlineData("aa1")]
    [InlineData("a")]
    [InlineData("5")]
    [InlineData("a1x")]
    [InlineData("a-1")]
    [InlineData("a+1")]
    [InlineData("\u00e41")]
    [InlineData("a\u0661")]
    [InlineData("passs")]
    public void Play_MalformedVertex_IsSyntaxError(string vertex)
    {
        Assert.Equal("? syntax error\n\n", new GtpSession().Run("play b " + vertex));
    }

    [Theory]
    [InlineData("x")]
    [InlineData("bl")]
    [InlineData("blackk")]
    [InlineData("pass")]
    [InlineData("empty")]
    public void Play_MalformedColor_IsSyntaxError(string color)
    {
        Assert.Equal("? syntax error\n\n", new GtpSession().Run($"play {color} a1"));
    }

    [Theory]
    [InlineData("play")]
    [InlineData("play b")]
    [InlineData("play b a1 a2")]
    [InlineData("undo x")]
    public void WrongArgumentCount_IsSyntaxError(string line)
    {
        Assert.Equal("? syntax error\n\n", new GtpSession(null).Run(line));
    }

    [Fact]
    public void Undo_NothingPlayed_CannotUndo()
    {
        Assert.Equal("?6 cannot undo\n\n", new GtpSession().Run("6 undo"));
    }

    [Fact]
    public void Undo_TakesBackTheLastMove()
    {
        var session = new GtpSession();
        session.Setup("play b c3");

        Assert.Equal("=6\n\n", session.Run("6 undo"));
        Assert.Equal("=\n\n", session.Run("play w c3"));
    }

    [Fact]
    public void Undo_MoreThanPlayed_CannotUndo()
    {
        var session = new GtpSession();
        session.Setup("play b c3", "undo");

        Assert.Equal("? cannot undo\n\n", session.Run("undo"));
    }

    [Fact]
    public void Undo_AfterGameOver_ReopensTheGame()
    {
        var session = new GtpSession();
        session.Setup("play b pass", "play w pass", "undo");

        Assert.Equal("=\n\n", session.Run("play w c3"));
    }

    [Fact]
    public void Undo_RejectedMove_IsNotInHistory()
    {
        var session = new GtpSession();
        session.Setup("play b c3");
        session.Run("play w c3");

        Assert.Equal("=\n\n", session.Run("undo"));
        Assert.Equal("? cannot undo\n\n", session.Run("undo"));
    }
}
