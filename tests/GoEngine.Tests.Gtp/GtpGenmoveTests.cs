using System.Globalization;
using GoEngine.Core;
using Xunit;

namespace GoEngine.Tests.Gtp;

public class GtpGenmoveTests
{
    private const string Columns = "ABCDEFGHJKLMNOPQRST";

    [Theory]
    [InlineData("b", Color.Black)]
    [InlineData("WHITE", Color.White)]
    public void Genmove_PlaysAndReturnsThatMoveForTheColor(string color, Color expected)
    {
        var session = new GtpSession();

        string response = session.Run("3 genmove " + color);

        (Point? point, Color played, MoveStatus status) = session.LastMove;
        Assert.Equal((expected, MoveStatus.Ok), (played, status));
        Assert.NotNull(point);
        Assert.Equal($"=3 {Vertex(point.Value, 9)}\n\n", response);
    }

    [Fact]
    public void Genmove_ReturnedVertex_IsNowOccupied()
    {
        var session = new GtpSession();

        string vertex = Move(session, "b");

        Assert.Equal("? illegal move\n\n", session.Run("play w " + vertex));
    }

    [Fact]
    public void Genmove_SameSeed_GivesSameGame()
    {
        Assert.Equal(Game(seed: 7), Game(seed: 7));
    }

    [Fact]
    public void Genmove_DifferentSeed_GivesDifferentGame()
    {
        Assert.NotEqual(Game(seed: 1), Game(seed: 2));
    }

    [Fact]
    public void Genmove_DefaultSeed_IsTheSameEverySession()
    {
        Assert.Equal(Game(new GtpSession()), Game(new GtpSession()));
    }

    [Fact]
    public void Genmove_SameCommandSequence_GivesSameAnswers()
    {
        string[] lines =
        [
            "genmove b", "genmove w", "undo", "genmove w", "clear_board", "genmove b", "undo", "genmove b",
            "boardsize 13", "genmove b", "genmove w", "undo", "undo", "genmove b", "showboard",
        ];
        var first = new GtpSession();
        var second = new GtpSession();

        Assert.Equal(lines.Select(first.Run).ToList(), lines.Select(second.Run).ToList());
    }

    // The generator is created once from the seed and never rewound or reseeded, so the same empty board gets
    // another move. Design §4 promises dependence on the call sequence only, which this keeps.
    [Theory]
    [InlineData("undo")]
    [InlineData("clear_board")]
    [InlineData("boardsize 9")]
    public void Genmove_BackToTheSamePosition_ContinuesTheGenerator(string line)
    {
        var session = new GtpSession();

        Assert.Equal("= C6\n\n", session.Run("genmove b"));
        session.Setup(line);
        Assert.Equal("= F8\n\n", session.Run("genmove b"));
    }

    [Fact]
    public void Genmove_FillsBoardButNeverOwnEye_ThenPasses()
    {
        // A1 is Black's eye from the start; Black alone fills every other point it may, then has only eyes.
        var session = new GtpSession();
        session.Setup("play b a2", "play b b1");

        var moves = new List<string>();
        for (int i = 0; i < 81 && moves.LastOrDefault() != "pass"; i++)
        {
            moves.Add(Move(session, "b"));
        }

        Assert.Equal("pass", moves[^1]);
        Assert.DoesNotContain("A1", moves);
        Assert.Equal(moves.Count, moves.Distinct().Count());
    }

    [Fact]
    public void Genmove_Pass_IsPlayed()
    {
        // After Black's generated pass, one White pass ends the game.
        var session = new GtpSession();
        session.Setup("play b a2", "play b b1");
        while (Move(session, "b") != "pass")
        {
        }

        session.Setup("play w pass");

        Assert.Equal("? illegal move\n\n", session.Run("play b pass"));
    }

    [Fact]
    public void Genmove_RejectedCandidates_AreSkippedUntilAMoveIsAccepted()
    {
        // Black fills the board; White's candidates are then Black's eyes, where most moves are suicide.
        var session = new GtpSession();
        session.Setup("play b a2", "play b b1");
        while (Move(session, "b") != "pass")
        {
        }

        int before = session.Factory.Moves.Count;
        string response = Move(session, "w");

        var attempts = session.Factory.Moves.Skip(before).ToList();
        Assert.All(attempts, attempt => Assert.Equal(Color.White, attempt.Color));
        Assert.Contains(attempts, attempt => attempt.Status == MoveStatus.Suicide);
        Assert.All(attempts[..^1], attempt => Assert.NotEqual(MoveStatus.Ok, attempt.Status));
        Assert.Equal(MoveStatus.Ok, attempts[^1].Status);
        Assert.Equal(response, attempts[^1].Point is Point point ? Vertex(point, 9) : "pass");
    }

    [Fact]
    public void Genmove_OnlyOwnEyesLeft_PassesAndTheGameGoesOn()
    {
        var session = new GtpSession();
        for (int y = 0; y < 9; y++)
        {
            for (int x = 0; x < 9; x++)
            {
                if (x % 2 == 0 || y % 2 == 0)
                {
                    session.Setup("play black " + Vertex(new Point(x, y), 9));
                }
            }
        }

        // Every empty point is a Black eye. One pass does not end the game, so Black may still fill an eye; a
        // White genmove would not show it: Black is one chain with 16 liberties, so every White move is suicide.
        Assert.Equal("= pass\n\n", session.Run("genmove black"));
        Assert.Equal("=\n\n", session.Run("play black b2"));
    }

    // Catches: an eye check that looks the wrong way along one axis, so it misses the White stone.
    [Theory]
    [InlineData("D5")]
    [InlineData("F5")]
    [InlineData("E4")]
    [InlineData("E6")]
    public void Genmove_OneOpponentNeighbour_IsNotAnEye(string white)
    {
        // E5 is the only empty point, and Black's move there captures the White stone.
        var session = new GtpSession();
        session.Setup("play w " + white);
        for (int y = 0; y < 9; y++)
        {
            for (int x = 0; x < 9; x++)
            {
                string vertex = Vertex(new Point(x, y), 9);
                if (vertex != "E5" && vertex != white)
                {
                    session.Setup("play b " + vertex);
                }
            }
        }

        Assert.Equal("= E5\n\n", session.Run("genmove b"));
    }

    [Fact]
    public void Genmove_GameOver_AnswersPassAndPlaysNothing()
    {
        // genmove never fails (spec 6.3.3); after two passes no move can be played, so it answers pass.
        var session = new GtpSession();
        session.Setup("play b pass", "play w pass");

        Assert.Equal("=4 pass\n\n", session.Run("4 genmove b"));
        session.Setup("undo", "undo");
        Assert.Equal("? cannot undo\n\n", session.Run("undo"));
    }

    [Theory]
    [InlineData("genmove")]
    [InlineData("genmove b w")]
    [InlineData("genmove x")]
    [InlineData("genmove pass")]
    public void Genmove_BadArguments_IsSyntaxError(string line)
    {
        Assert.Equal("? syntax error\n\n", new GtpSession(null).Run(line));
    }

    private static List<string> Game(int seed)
    {
        return Game(new GtpSession(9, seed));
    }

    private static List<string> Game(GtpSession session)
    {
        var moves = new List<string>();
        for (int i = 0; i < 20; i++)
        {
            moves.Add(Move(session, i % 2 == 0 ? "b" : "w"));
        }

        return moves;
    }

    private static string Move(GtpSession session, string color)
    {
        string response = session.Run("genmove " + color);
        Assert.StartsWith("= ", response);
        Assert.EndsWith("\n\n", response);
        return response[2..^2];
    }

    private static string Vertex(Point point, int size)
    {
        return Columns[point.X] + (size - point.Y).ToString(CultureInfo.InvariantCulture);
    }
}
