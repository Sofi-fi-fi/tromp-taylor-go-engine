using GoEngine.Core;
using GoEngine.Gtp;
using Xunit;

namespace GoEngine.Tests.Gtp;

public class GtpHostTests
{
    [Fact]
    public void Run_ScriptedSession_AnswersEachCommandAndStopsAtQuit()
    {
        var input = new StringReader(
            "# a controller session\n" +
            "1 protocol_version\n" +
            "\n" +
            "   \t \n" +
            "2 boardsize 9   # 9x9\n" +
            "komi 6.5\n" +
            "3 play b e5\n" +
            "4 play w e5\n" +
            "5 final_score\n" +
            "undo\n" +
            "6 no_such_command\n" +
            "7 quit\n" +
            "8 name\n");

        string output = Run(input);

        // Black's one stone reaches all 81 points: 81 - 6.5.
        Assert.Equal(
            "=1 2\n\n" +
            "=2\n\n" +
            "=\n\n" +
            "=3\n\n" +
            "?4 illegal move\n\n" +
            "=5 B+74.5\n\n" +
            "=\n\n" +
            "?6 unknown command\n\n" +
            "=7\n\n",
            output);
    }

    [Fact]
    public void Run_Quit_LeavesTheRestOfTheInputUnread()
    {
        var input = new StringReader("quit\nname\nversion\n");

        Assert.Equal("=\n\n", Run(input));
        Assert.Equal("name\nversion\n", input.ReadToEnd());
    }

    [Fact]
    public void Run_QuitWithArgument_KeepsReading()
    {
        Assert.Equal("? syntax error\n\n= GoEngine\n\n", Run(new StringReader("quit now\nname\n")));
    }

    [Fact]
    public void Run_EmptyInput_WritesNothing()
    {
        Assert.Equal("", Run(new StringReader("")));
    }

    [Fact]
    public void Run_OnlySkippedLines_WritesNothing()
    {
        Assert.Equal("", Run(new StringReader("\n# comment\n \t\n\r\n")));
    }

    [Fact]
    public void Run_LastLineWithoutLineFeed_IsAnswered()
    {
        Assert.Equal("=1 GoEngine\n\n", Run(new StringReader("1 name")));
    }

    [Fact]
    public void Run_CrLfLineEnds_AreAccepted()
    {
        Assert.Equal("=1 GoEngine\n\n=2 1.0\n\n", Run(new StringReader("1 name\r\n2 version\r\n")));
    }

    [Fact]
    public void Run_LoneCarriageReturn_IsRemovedNotALineBreak()
    {
        // Spec 3.1 removes CR; TextReader.ReadLine would split the line there.
        Assert.Equal("=1 GoEngine\n\n", Run(new StringReader("1 na\rme\n")));
    }

    [Fact]
    public void Run_ValidCommandAfterGarbage_StillWorks()
    {
        var input = new StringReader("\u0000\u0001\u00ff\ud800\n?\n= 1\nplay b\nplay z z\nkomi NaN\n5 protocol_version\n");

        string output = Run(input);

        Assert.EndsWith("? syntax error\n\n=5 2\n\n", output);
        Assert.Equal(7, output.Split("\n\n").Length - 1);
    }

    [Fact]
    public void Run_FlushesAfterEveryResponse()
    {
        // An interactive controller waits for each response before it sends the next command.
        var output = new FlushRecordingWriter();

        new GtpHost(new GtpEngine(new GoGameFactory())).Run(new StringReader("name\nversion\n"), output);

        Assert.Equal(["= GoEngine\n\n", "= GoEngine\n\n= 1.0\n\n"], output.Flushed.Distinct());
    }

    [Fact]
    public void Run_ShowboardInSession_IsOneResponse()
    {
        string output = Run(new StringReader("boardsize 9\nshowboard\nname\n"));

        string[] responses = output.Split("\n\n");
        Assert.Equal(4, responses.Length);
        Assert.Equal(11, responses[1].Split('\n').Length);
        Assert.Equal("= GoEngine", responses[2]);
    }

    private static string Run(TextReader input)
    {
        var output = new StringWriter();
        new GtpHost(new GtpEngine(new GoGameFactory())).Run(input, output);
        return output.ToString();
    }

    private sealed class FlushRecordingWriter : StringWriter
    {
        public List<string> Flushed { get; } = [];

        public override void Flush()
        {
            base.Flush();
            Flushed.Add(ToString());
        }
    }
}
