using Xunit;

namespace GoEngine.Tests.Gtp;

public class GtpFixedHandicapTests
{
    // Spec 4.1.1, written out rather than taken from Core's Handicap table.
    [Theory]
    [InlineData(2, "D4 Q16")]
    [InlineData(3, "D4 Q16 D16")]
    [InlineData(4, "D4 Q16 D16 Q4")]
    [InlineData(5, "D4 Q16 D16 Q4 K10")]
    [InlineData(6, "D4 Q16 D16 Q4 D10 Q10")]
    [InlineData(7, "D4 Q16 D16 Q4 D10 Q10 K10")]
    [InlineData(8, "D4 Q16 D16 Q4 D10 Q10 K4 K16")]
    [InlineData(9, "D4 Q16 D16 Q4 D10 Q10 K4 K16 K10")]
    public void FixedHandicap_19x19_PlacesTheSpecTable(int stones, string vertices)
    {
        var session = new GtpSession(19);

        Assert.Equal($"=1 {vertices}\n\n", session.Run($"1 fixed_handicap {stones}"));
        Assert.Equal(vertices.Split(' ').Order(), BlackStones(session, 19).Order());
    }

    // 9x9: edge distance 3, so lines C/3 and G/7, centre E5. 13x13: edge distance 4, so D/4 and K/10, centre G7.
    [Theory]
    [InlineData(9, 4, "C3 G7 C7 G3")]
    [InlineData(9, 5, "C3 G7 C7 G3 E5")]
    [InlineData(9, 9, "C3 G7 C7 G3 C5 G5 E3 E7 E5")]
    [InlineData(13, 4, "D4 K10 D10 K4")]
    [InlineData(13, 5, "D4 K10 D10 K4 G7")]
    [InlineData(13, 9, "D4 K10 D10 K4 D7 K7 G4 G10 G7")]
    public void FixedHandicap_SmallerBoards_PlacesCornersAndCentre(int size, int stones, string vertices)
    {
        var session = new GtpSession(size);

        Assert.Equal($"= {vertices}\n\n", session.Run($"fixed_handicap {stones}"));
        Assert.Equal(vertices.Split(' ').Order(), BlackStones(session, size).Order());
    }

    [Theory]
    [InlineData(19, 1)]
    [InlineData(19, 10)]
    [InlineData(19, 0)]
    [InlineData(19, -2)]
    [InlineData(11, 4)]
    public void FixedHandicap_CountCoreRejects_IsInvalidNumberAndKeepsBoard(int size, int stones)
    {
        var session = new GtpSession(size);
        string board = session.Run("showboard");

        Assert.Equal("?4 invalid number of stones\n\n", session.Run($"4 fixed_handicap {stones}"));
        Assert.Equal(board, session.Run("showboard"));
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("4.0")]
    [InlineData("99999999999")]
    public void FixedHandicap_NotAnInt_IsSyntaxErrorAndKeepsBoard(string argument)
    {
        var session = new GtpSession(19);
        string board = session.Run("showboard");

        Assert.Equal("? syntax error\n\n", session.Run("fixed_handicap " + argument));
        Assert.Equal(board, session.Run("showboard"));
    }

    [Theory]
    [InlineData("fixed_handicap")]
    [InlineData("fixed_handicap 2 3")]
    public void FixedHandicap_WrongArgumentCount_IsSyntaxError(string line)
    {
        Assert.Equal("? syntax error\n\n", new GtpSession(19).Run(line));
    }

    [Fact]
    public void FixedHandicap_AfterPlay_IsBoardNotEmptyAndKeepsBoard()
    {
        var session = new GtpSession(19);
        session.Setup("play b a1");
        string board = session.Run("showboard");

        Assert.Equal("? board not empty\n\n", session.Run("fixed_handicap 2"));
        Assert.Equal(board, session.Run("showboard"));
        Assert.Equal("=\n\n", session.Run("undo"));
    }

    [Fact]
    public void FixedHandicap_Twice_IsBoardNotEmpty()
    {
        var session = new GtpSession(19);
        Assert.Equal("= D4 Q16\n\n", session.Run("fixed_handicap 2"));
        string board = session.Run("showboard");

        Assert.Equal("? board not empty\n\n", session.Run("fixed_handicap 2"));
        Assert.Equal(board, session.Run("showboard"));
    }

    [Fact]
    public void FixedHandicap_NotEmptyAndBadCount_IsBoardNotEmpty()
    {
        var session = new GtpSession(19);
        session.Setup("play b a1");

        Assert.Equal("? board not empty\n\n", session.Run("fixed_handicap 10"));
    }

    [Fact]
    public void FixedHandicap_NotEmptyAndNotAnInt_IsSyntaxError()
    {
        var session = new GtpSession(19);
        session.Setup("play b a1");

        Assert.Equal("? syntax error\n\n", session.Run("fixed_handicap abc"));
    }

    [Fact]
    public void FixedHandicap_AfterPlayAndUndo_Succeeds()
    {
        // The board decides, not the history.
        var session = new GtpSession(19);
        session.Setup("play b a1", "undo");

        Assert.Equal("= D4 Q16\n\n", session.Run("fixed_handicap 2"));
    }

    [Fact]
    public void FixedHandicap_IsNotAMove_UndoStopsAtIt()
    {
        var session = new GtpSession();
        Assert.Equal("= C3 G7\n\n", session.Run("fixed_handicap 2"));
        string handicapBoard = session.Run("showboard");

        Assert.Equal("=\n\n", session.Run("play white e5"));
        Assert.Equal("=\n\n", session.Run("undo"));
        Assert.Equal(handicapBoard, session.Run("showboard"));
        Assert.Equal("? cannot undo\n\n", session.Run("undo"));
        Assert.Equal(handicapBoard, session.Run("showboard"));
    }

    [Fact]
    public void FixedHandicap_KeepsTheAdapterKomi()
    {
        // Black's 2 stones reach every empty point: Black area 361, White 0, so 361 - 0.5.
        var session = new GtpSession(19);
        session.Setup("komi 0.5");
        Assert.Equal("= D4 Q16\n\n", session.Run("fixed_handicap 2"));

        Assert.Equal("= B+360.5\n\n", session.Run("final_score"));
    }

    [Theory]
    [InlineData("clear_board")]
    [InlineData("boardsize 19")]
    public void ClearBoardOrBoardsize_AfterFixedHandicap_StartsAPlainGame(string line)
    {
        var session = new GtpSession(19);
        Assert.Equal("= D4 Q16 D16 Q4\n\n", session.Run("fixed_handicap 4"));
        session.Setup(line);

        Assert.Empty(BlackStones(session, 19));
        Assert.Equal("? cannot undo\n\n", session.Run("undo"));
        Assert.Equal("= D4 Q16\n\n", session.Run("fixed_handicap 2"));
    }

    // Vertices of the X stones on showboard: line 0 is the marker, line 1 the column letters, then rows size..1.
    private static List<string> BlackStones(GtpSession session, int size)
    {
        string[] lines = session.Run("showboard").Split('\n');
        var stones = new List<string>();
        for (int i = 0; i < size; i++)
        {
            string[] cells = lines[i + 2].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            for (int x = 0; x < size; x++)
            {
                if (cells[x + 1] == "X")
                {
                    stones.Add($"{"ABCDEFGHJKLMNOPQRST"[x]}{size - i}");
                }
            }
        }

        return stones;
    }
}
