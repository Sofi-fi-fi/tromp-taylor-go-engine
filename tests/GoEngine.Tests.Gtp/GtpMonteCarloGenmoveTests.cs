using System.Globalization;
using GoEngine.Core;
using GoEngine.Gtp;
using Xunit;

namespace GoEngine.Tests.Gtp;

public class GtpMonteCarloGenmoveTests
{
    private const string Columns = "ABCDEFGHJ";

    // 'M' is the side to move. The 'T' chain on row 7 is in atari at A6: capturing it gives M 36 points against
    // 45, otherwise T connects there and M has 27 against 54.
    private static readonly string[] CapturePosition =
    [
        "..M..M.M.",
        "MMMMMMMMM",
        "TTTTTTTTM",
        ".MMMMMMMM",
        "TTTTTTTTT",
        "TTTTTTTTT",
        "TTTTTTTTT",
        "TTTTTTTTT",
        "..T..T.T.",
    ];

    [Fact]
    public void Constructor_NegativePlayouts_Throws()
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(
            () => new GtpEngine(new GoGameFactory(), playouts: -1));

        Assert.Equal("playouts", exception.ParamName);
    }

    [Fact]
    public void DefaultPlayouts_IsPositive()
    {
        Assert.InRange(GtpEngine.DefaultPlayouts, 1, int.MaxValue);
    }

    // An 18-point komi for the mover makes exactly the capture win. Catches: playouts judged by the rule set's
    // 7.5, with which the mover loses either way, so all moves tie.
    [Theory]
    [InlineData("b", "w", "-18", 1)]
    [InlineData("b", "w", "-18", 2)]
    [InlineData("b", "w", "-18", 3)]
    [InlineData("w", "b", "18", 1)]
    [InlineData("w", "b", "18", 2)]
    [InlineData("w", "b", "18", 3)]
    public void Genmove_WithPlayouts_PlaysTheCaptureThatWinsTheGame(string mover, string other, string komi, int seed)
    {
        var engine = new GtpEngine(new GoGameFactory(), seed, playouts: 200);
        Assert.Equal("=\n\n", Run(engine, "boardsize 9"));
        Assert.Equal("=\n\n", Run(engine, "komi " + komi));
        Place(engine, 'M', mover);
        Place(engine, 'T', other);
        string before = Run(engine, "showboard");

        Assert.Equal("= A6\n\n", Run(engine, "genmove " + mover));

        // The move is played, once: A6 is taken, and one undo brings the position back.
        Assert.Equal("? illegal move\n\n", Run(engine, $"play {other} A6"));
        Assert.Equal("=\n\n", Run(engine, "undo"));
        Assert.Equal(before, Run(engine, "showboard"));
    }

    [Fact]
    public void Genmove_WithPlayouts_SameCommandSequence_GivesSameAnswers()
    {
        string[] lines =
        [
            "boardsize 9", "genmove b", "genmove w", "undo", "genmove w", "clear_board", "genmove b", "undo",
            "genmove b", "boardsize 13", "genmove b", "genmove w", "undo", "undo", "genmove b", "showboard",
        ];
        var first = new GtpEngine(new GoGameFactory(), playouts: 20);
        var second = new GtpEngine(new GoGameFactory(), playouts: 20);

        List<string> answers = [.. lines.Select(line => Run(first, line))];

        Assert.Equal(answers, lines.Select(line => Run(second, line)));
        Assert.All(answers, answer => Assert.StartsWith("=", answer));
    }

    private static void Place(GtpEngine engine, char symbol, string color)
    {
        for (int y = 0; y < CapturePosition.Length; y++)
        {
            for (int x = 0; x < CapturePosition.Length; x++)
            {
                if (CapturePosition[y][x] == symbol)
                {
                    string row = (CapturePosition.Length - y).ToString(CultureInfo.InvariantCulture);
                    Assert.Equal("=\n\n", Run(engine, $"play {color} {Columns[x]}{row}"));
                }
            }
        }
    }

    private static string Run(GtpEngine engine, string line)
    {
        GtpCommand? command = GtpCommandParser.Parse(line);
        Assert.NotNull(command);
        return engine.Execute(command);
    }
}
