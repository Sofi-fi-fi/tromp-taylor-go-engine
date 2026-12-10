using GoEngine.Core;
using GoEngine.Gtp;
using Xunit;

namespace GoEngine.Tests.Gtp;

public class GtpAdministrativeCommandTests
{
    private static readonly string[] Commands =
    [
        "boardsize",
        "clear_board",
        "final_score",
        "final_status_list",
        "fixed_handicap",
        "genmove",
        "known_command",
        "komi",
        "list_commands",
        "name",
        "play",
        "protocol_version",
        "quit",
        "showboard",
        "tt-clear_dead",
        "tt-mark_dead",
        "tt-unmark_dead",
        "undo",
        "version",
    ];

    public static TheoryData<string> CommandNames => new(Commands);

    public static TheoryData<string> FailingLinesWithId => new()
    {
        "7 no_such_command",
        "7 Name",
        "7",
        "7 protocol_version extra",
        "7 name extra",
        "7 version extra",
        "7 known_command",
        "7 known_command play extra",
        "7 list_commands extra",
        "7 quit extra",
    };

    private readonly GtpEngine _engine = new(new GoGameFactory());

    [Fact]
    public void ProtocolVersion_Is2()
    {
        Assert.Equal("=1 2\n\n", Run("1 protocol_version"));
    }

    [Fact]
    public void Name_IsGoEngine()
    {
        Assert.Equal("= GoEngine\n\n", Run("name"));
    }

    [Fact]
    public void Version_IsFixedString()
    {
        Assert.Equal("= 1.0\n\n", Run("version"));
    }

    [Fact]
    public void ListCommands_ListsEveryCommandOnePerLineSorted()
    {
        Assert.Equal("=3 " + string.Join('\n', Commands) + "\n\n", Run("3 list_commands"));
    }

    [Theory]
    [MemberData(nameof(CommandNames))]
    public void KnownCommand_ListedCommand_IsTrue(string name)
    {
        Assert.Equal("= true\n\n", Run("known_command " + name));
    }

    [Theory]
    [InlineData("no_such_command")]
    [InlineData("PLAY")]
    [InlineData("loadsgf")]
    public void KnownCommand_OtherName_IsFalse(string name)
    {
        Assert.Equal("=2 false\n\n", Run("2 known_command " + name));
    }

    [Fact]
    public void Quit_RespondsEmptyAndRequestsQuit()
    {
        Assert.False(_engine.QuitRequested);

        Assert.Equal("=9\n\n", Run("9 quit"));
        Assert.True(_engine.QuitRequested);
    }

    [Fact]
    public void Quit_WithArgument_FailsAndDoesNotQuit()
    {
        Assert.Equal("? syntax error\n\n", Run("quit now"));
        Assert.False(_engine.QuitRequested);
    }

    [Fact]
    public void UnknownCommand_FailsWithUnknownCommand()
    {
        Assert.Equal("? unknown command\n\n", Run("no_such_command a b"));
    }

    [Fact]
    public void CommandName_IsCaseSensitive()
    {
        Assert.Equal("? unknown command\n\n", Run("Protocol_Version"));
    }

    [Fact]
    public void OnlyAnId_FailsWithUnknownCommand()
    {
        Assert.Equal("?5 unknown command\n\n", Run("5"));
    }

    [Theory]
    [InlineData("protocol_version 2")]
    [InlineData("name x")]
    [InlineData("version x")]
    [InlineData("known_command")]
    [InlineData("known_command a b")]
    [InlineData("list_commands x")]
    public void WrongArgumentCount_FailsWithSyntaxError(string line)
    {
        Assert.Equal("? syntax error\n\n", Run(line));
    }

    [Theory]
    [MemberData(nameof(FailingLinesWithId))]
    public void Failure_KeepsTheId(string line)
    {
        // Bug-lab 15.
        Assert.StartsWith("?7 ", Run(line));
    }

    [Fact]
    public void FailedCommand_DoesNotBreakTheSession()
    {
        Run("no_such_command");
        Run("name extra");

        Assert.Equal("=4 2\n\n", Run("4 protocol_version"));
    }

    private string Run(string line)
    {
        GtpCommand? command = GtpCommandParser.Parse(line);
        Assert.NotNull(command);
        return _engine.Execute(command);
    }
}
