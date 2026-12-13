using Xunit;

namespace GoEngine.Tests.Gtp;

public class GtpDeadStoneTests
{
    // Chains of the Walls position, each in reading order (top row first, left to right).
    private const string BlackWall = "D9 D8 D7 D6 D5 D4 D3 D2 D1";
    private const string WhiteWall = "F9 F8 F7 F6 F5 F4 F3 F2 F1";
    private const string Intruder = "B6 B5";

    private const string Empty = "=\n\n";

    [Theory]
    [InlineData("b5")]
    [InlineData("B6")]
    public void MarkDead_AnyStoneOfAChain_MarksTheWholeChain(string vertex)
    {
        GtpSession session = Walls();

        Assert.Equal("=3\n\n", session.Run("3 tt-mark_dead " + vertex));
        Assert.Equal($"= {Intruder}\n\n", session.Run("final_status_list dead"));
    }

    [Fact]
    public void MarkDead_SameChainTwice_ListsItOnce()
    {
        GtpSession session = Walls();
        session.Setup("tt-mark_dead b5", "tt-mark_dead b6");

        Assert.Equal($"= {Intruder}\n\n", session.Run("final_status_list dead"));
    }

    [Theory]
    [InlineData("e5")]
    [InlineData("pass")]
    [InlineData("t19")]
    public void MarkDead_NoStone_FailsAndChangesNothing(string vertex)
    {
        // t19 is a well-formed vertex off the 9x9 board.
        GtpSession session = Walls();
        session.Setup("tt-mark_dead b5");

        Assert.Equal("?4 no stone at vertex\n\n", session.Run("4 tt-mark_dead " + vertex));
        Assert.Equal($"= {Intruder}\n\n", session.Run("final_status_list dead"));
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("b0")]
    [InlineData("i5")]
    public void MarkDead_UnparsableVertex_IsSyntaxError(string vertex)
    {
        GtpSession session = Walls();

        Assert.Equal("? syntax error\n\n", session.Run("tt-mark_dead " + vertex));
        Assert.Equal(Empty, session.Run("final_status_list dead"));
    }

    [Fact]
    public void UnmarkDead_AnyStoneOfAMarkedChain_UnmarksTheWholeChain()
    {
        GtpSession session = Walls();
        session.Setup("tt-mark_dead b5", "tt-mark_dead d1");

        Assert.Equal("=2\n\n", session.Run("2 tt-unmark_dead b6"));
        Assert.Equal($"= {BlackWall}\n\n", session.Run("final_status_list dead"));
    }

    [Fact]
    public void UnmarkDead_UnmarkedChain_SucceedsAndChangesNothing()
    {
        GtpSession session = Walls();
        session.Setup("tt-mark_dead b5");

        Assert.Equal("=\n\n", session.Run("tt-unmark_dead d1"));
        Assert.Equal($"= {Intruder}\n\n", session.Run("final_status_list dead"));
    }

    [Theory]
    [InlineData("e5", "? no stone at vertex\n\n")]
    [InlineData("pass", "? no stone at vertex\n\n")]
    [InlineData("abc", "? syntax error\n\n")]
    public void UnmarkDead_NoStoneOrUnparsable_FailsAndChangesNothing(string vertex, string response)
    {
        GtpSession session = Walls();
        session.Setup("tt-mark_dead b5");

        Assert.Equal(response, session.Run("tt-unmark_dead " + vertex));
        Assert.Equal($"= {Intruder}\n\n", session.Run("final_status_list dead"));
    }

    [Fact]
    public void ClearDead_UnmarksEverything()
    {
        GtpSession session = Walls();
        session.Setup("tt-mark_dead b5", "tt-mark_dead d1");

        Assert.Equal("=6\n\n", session.Run("6 tt-clear_dead"));
        Assert.Equal(Empty, session.Run("final_status_list dead"));
    }

    [Fact]
    public void FinalStatusList_NoMarks_AllChainsAliveInReadingOrder()
    {
        // Ordered by each chain's first stone: D9 and F9 on the top row, then B6.
        GtpSession session = Walls();

        Assert.Equal($"=1 {BlackWall}\n{WhiteWall}\n{Intruder}\n\n", session.Run("1 final_status_list alive"));
        Assert.Equal("=2\n\n", session.Run("2 final_status_list dead"));
    }

    [Fact]
    public void FinalStatusList_Marked_SplitsDeadAndAliveInReadingOrder()
    {
        // Marked in the opposite order to reading order.
        GtpSession session = Walls();
        session.Setup("tt-mark_dead b5", "tt-mark_dead d1");

        Assert.Equal($"= {BlackWall}\n{Intruder}\n\n", session.Run("final_status_list dead"));
        Assert.Equal($"= {WhiteWall}\n\n", session.Run("final_status_list alive"));
    }

    // Catches: stones sorted by column first, which every chain of Walls hides because each is one column.
    [Fact]
    public void FinalStatusList_DeadBentChain_ListsStonesInReadingOrder()
    {
        GtpSession session = Bent();
        session.Setup("tt-mark_dead c4");

        Assert.Equal("= C5 D5 C4\n\n", session.Run("final_status_list dead"));
    }

    [Fact]
    public void FinalStatusList_AliveBentChain_ListsStonesInReadingOrder()
    {
        Assert.Equal("= C5 D5 C4\nG3\n\n", Bent().Run("final_status_list alive"));
    }

    [Fact]
    public void FinalStatusList_Seki_IsAlwaysEmpty()
    {
        // Spec 4.3: an engine that does not tell seki from life reports those stones as alive.
        GtpSession session = Walls();
        session.Setup("tt-mark_dead b5");

        Assert.Equal("=3\n\n", session.Run("3 final_status_list seki"));
    }

    [Fact]
    public void FinalStatusList_EmptyBoard_ListsNothing()
    {
        var session = new GtpSession();

        Assert.Equal(Empty, session.Run("final_status_list alive"));
        Assert.Equal(Empty, session.Run("final_status_list dead"));
    }

    [Fact]
    public void FinalStatusList_GameOver_AnswersTheSame()
    {
        GtpSession session = Walls();
        session.Setup("play b pass", "play w pass", "tt-mark_dead b5");

        Assert.Equal($"= {Intruder}\n\n", session.Run("final_status_list dead"));
        Assert.Equal($"= {BlackWall}\n{WhiteWall}\n\n", session.Run("final_status_list alive"));
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("DEAD")]
    [InlineData("Alive")]
    [InlineData("dead_")]
    public void FinalStatusList_UnknownStatus_IsSyntaxError(string status)
    {
        Assert.Equal("?5 syntax error\n\n", Walls().Run("5 final_status_list " + status));
    }

    [Theory]
    [InlineData("tt-mark_dead")]
    [InlineData("tt-mark_dead b5 b6")]
    [InlineData("tt-unmark_dead")]
    [InlineData("tt-unmark_dead b5 b6")]
    [InlineData("tt-clear_dead x")]
    [InlineData("final_status_list")]
    [InlineData("final_status_list dead alive")]
    public void WrongArgumentCount_IsSyntaxErrorAndChangesNothing(string line)
    {
        GtpSession session = Walls();
        session.Setup("tt-mark_dead b5");

        Assert.Equal("? syntax error\n\n", session.Run(line));
        Assert.Equal($"= {Intruder}\n\n", session.Run("final_status_list dead"));
    }

    [Fact]
    public void FinalScore_DeadChainInOpponentArea_IsRemovedBeforeScoring()
    {
        // Without B6 B5: Black D + A-C = 36, White F + G-J = 36, E neutral; 36 - 36 - 0.5.
        GtpSession session = Walls();
        session.Setup("komi 0.5");
        Assert.Equal("= W+29.5\n\n", session.Run("final_score"));

        session.Setup("tt-mark_dead b6");

        Assert.Equal("= W+0.5\n\n", session.Run("final_score"));
    }

    [Fact]
    public void FinalScore_AfterUnmark_IsTheUnmarkedScore()
    {
        // Black D = 9; White F + G-J + B6 B5 = 38; A-C neutral; 9 - 38 - 0.5.
        GtpSession session = Walls();
        session.Setup("komi 0.5", "tt-mark_dead b5", "tt-unmark_dead b5");

        Assert.Equal("= W+29.5\n\n", session.Run("final_score"));
    }

    [Fact]
    public void Marks_AcceptedPlay_AreDropped()
    {
        GtpSession session = Walls();
        session.Setup("tt-mark_dead b5", "play b a9");

        Assert.Equal(Empty, session.Run("final_status_list dead"));
    }

    [Fact]
    public void Marks_RejectedPlay_AreKept()
    {
        GtpSession session = Walls();
        session.Setup("tt-mark_dead b5");

        Assert.Equal("? illegal move\n\n", session.Run("play b d1"));
        Assert.Equal($"= {Intruder}\n\n", session.Run("final_status_list dead"));
    }

    [Fact]
    public void Marks_GenmoveThatPlays_AreDropped()
    {
        GtpSession session = Walls();
        session.Setup("tt-mark_dead b5");

        Assert.NotEqual("= pass\n\n", session.Run("genmove b"));
        Assert.Equal(Empty, session.Run("final_status_list dead"));
    }

    [Fact]
    public void Marks_GenmoveAfterGameOver_AreKept()
    {
        // genmove makes no move after two passes, so the marked stones are still on the board.
        GtpSession session = Walls();
        session.Setup("play b pass", "play w pass", "tt-mark_dead b5");

        Assert.Equal("= pass\n\n", session.Run("genmove b"));
        Assert.Equal($"= {Intruder}\n\n", session.Run("final_status_list dead"));
    }

    [Fact]
    public void Marks_Undo_AreDropped()
    {
        // Catches: undo removes B6, so a kept mark would leave a partial chain B5.
        GtpSession session = Walls();
        session.Setup("tt-mark_dead b5", "undo");

        Assert.Equal(Empty, session.Run("final_status_list dead"));
    }

    [Theory]
    [InlineData("clear_board")]
    [InlineData("boardsize 9")]
    public void Marks_NewGame_AreDropped(string line)
    {
        // The same stones are played again, so a kept mark would name them.
        GtpSession session = Walls();
        session.Setup("tt-mark_dead b5", line);
        PlayWalls(session);

        Assert.Equal(Empty, session.Run("final_status_list dead"));
    }

    // Catches: marks kept by the command itself, which the test above hides because its plays drop them.
    [Theory]
    [InlineData("clear_board")]
    [InlineData("boardsize 9")]
    public void Marks_NewGame_AreDroppedBeforeAnyMove(string line)
    {
        var session = new GtpSession();
        session.Setup("play b b5", "play w g1", "tt-mark_dead b5", line);

        Assert.Equal("= W+7.5\n\n", session.Run("final_score"));
        Assert.Equal(Empty, session.Run("final_status_list dead"));
    }

    [Fact]
    public void Marks_FixedHandicap_AreDropped()
    {
        // fixed_handicap needs an empty board, reached here by undo; the handicap then puts a stone on C3 again.
        var session = new GtpSession();
        session.Setup("play b c3", "tt-mark_dead c3", "undo");

        Assert.Equal("= C3 G7\n\n", session.Run("fixed_handicap 2"));
        Assert.Equal(Empty, session.Run("final_status_list dead"));
    }

    [Theory]
    [InlineData("komi 0.5", "=\n\n")]
    [InlineData("boardsize 20", "? unacceptable size\n\n")]
    [InlineData("fixed_handicap 2", "? board not empty\n\n")]
    [InlineData("showboard", null)]
    [InlineData("final_score", null)]
    public void Marks_CommandThatKeepsThePosition_AreKept(string line, string? response)
    {
        GtpSession session = Walls();
        session.Setup("tt-mark_dead b5");

        string actual = session.Run(line);
        if (response is not null)
        {
            Assert.Equal(response, actual);
        }

        Assert.Equal($"= {Intruder}\n\n", session.Run("final_status_list dead"));
    }

    // Catches: a check of the first stone only, or of the stone the command names.
    [Theory]
    [InlineData("b9")]
    [InlineData("C8")]
    public void MarkDead_PassAliveChain_FailsAndChangesNothing(string vertex)
    {
        GtpSession session = PassAlive();
        session.Setup("komi 0.5", "tt-mark_dead g3");
        string dead = session.Run("final_status_list dead");
        string score = session.Run("final_score");

        Assert.Equal("?7 cannot mark an unconditionally alive chain dead\n\n", session.Run("7 tt-mark_dead " + vertex));
        Assert.Equal("= G3\n\n", dead);
        Assert.Equal(dead, session.Run("final_status_list dead"));
        Assert.Equal(score, session.Run("final_score"));
    }

    [Fact]
    public void UnmarkDead_PassAliveChain_SucceedsAndChangesNothing()
    {
        GtpSession session = PassAlive();
        session.Setup("tt-mark_dead g3");

        Assert.Equal("=\n\n", session.Run("tt-unmark_dead b9"));
        Assert.Equal("= G3\n\n", session.Run("final_status_list dead"));
    }

    // 9x9: a pass-alive Black chain B9 D9 A8 B8 C8 D8 with eyes A9 and C9, and a lone White stone G3.
    private static GtpSession PassAlive()
    {
        var session = new GtpSession();
        session.Setup("play b b9", "play b d9", "play b a8", "play b b8", "play b c8", "play b d8", "play w g3");
        return session;
    }

    // 9x9: a bent Black chain C5 D5 C4 and a lone White stone G3.
    private static GtpSession Bent()
    {
        var session = new GtpSession();
        session.Setup("play b c5", "play w g3", "play b d5", "play b c4");
        return session;
    }

    // 9x9: a Black wall on column D, a White wall on column F, and a White chain B6 B5 inside Black's side.
    private static GtpSession Walls()
    {
        var session = new GtpSession();
        PlayWalls(session);
        return session;
    }

    private static void PlayWalls(GtpSession session)
    {
        for (int row = 1; row <= 9; row++)
        {
            session.Setup($"play b d{row}", $"play w f{row}");
        }

        session.Setup("play w b5", "play w b6");
    }
}
