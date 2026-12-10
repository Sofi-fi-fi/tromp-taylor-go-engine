using FsCheck;
using FsCheck.Xunit;
using GoEngine.Gtp;
using Xunit;

namespace GoEngine.Tests.Gtp;

public class GtpCommandParserTests
{
    public static TheoryData<string> SkippedLines => new()
    {
        "",
        "   ",
        "\t \t",
        "# comment",
        "   # comment after spaces",
        "\r",
        "\u0001\u0002\u001f\u007f",
    };

    [Theory]
    [MemberData(nameof(SkippedLines))]
    public void Parse_LineEmptyAfterPreprocessing_IsSkipped(string line)
    {
        Assert.Null(GtpCommandParser.Parse(line));
    }

    [Fact]
    public void Parse_NameOnly_HasNoIdAndNoArgs()
    {
        AssertCommand(GtpCommandParser.Parse("name"), null, "name");
    }

    [Fact]
    public void Parse_NameAndArgs_SplitsOnSpaces()
    {
        AssertCommand(GtpCommandParser.Parse("play b a1"), null, "play", "b", "a1");
    }

    [Fact]
    public void Parse_RunsOfSpacesAndOuterSpaces_AreSeparatorsOnly()
    {
        AssertCommand(GtpCommandParser.Parse("   play   b    a1   "), null, "play", "b", "a1");
    }

    [Fact]
    public void Parse_HorizontalTabs_ActAsSpaces()
    {
        AssertCommand(GtpCommandParser.Parse("play\tb\t\ta1\t"), null, "play", "b", "a1");
    }

    [Fact]
    public void Parse_TextAfterHash_IsDiscarded()
    {
        AssertCommand(GtpCommandParser.Parse("play b a1 # comment w b2"), null, "play", "b", "a1");
    }

    [Fact]
    public void Parse_HashInsideToken_CutsTheToken()
    {
        AssertCommand(GtpCommandParser.Parse("known_command pl#ay"), null, "known_command", "pl");
    }

    [Fact]
    public void Parse_TrailingCarriageReturn_IsRemoved()
    {
        AssertCommand(GtpCommandParser.Parse("1 name\r"), 1, "name");
    }

    [Fact]
    public void Parse_ControlCharactersInsideToken_AreRemoved()
    {
        // Catches: replacing control characters with a space instead of removing them.
        AssertCommand(GtpCommandParser.Parse("pl\u0000a\ry b\u007f a\u001b1"), null, "play", "b", "a1");
    }

    [Fact]
    public void Parse_C1ControlCharacter_IsRemoved()
    {
        AssertCommand(GtpCommandParser.Parse("na\u0085me"), null, "name");
    }

    [Fact]
    public void Parse_NonBreakingSpace_IsPartOfToken()
    {
        AssertCommand(GtpCommandParser.Parse("na\u00a0me"), null, "na\u00a0me");
    }

    [Fact]
    public void Parse_Name_KeepsItsCase()
    {
        AssertCommand(GtpCommandParser.Parse("Play B A1"), null, "Play", "B", "A1");
    }

    [Fact]
    public void Parse_LeadingInteger_IsTheId()
    {
        AssertCommand(GtpCommandParser.Parse("12 play b a1"), 12, "play", "b", "a1");
    }

    [Fact]
    public void Parse_ZeroId_IsKept()
    {
        AssertCommand(GtpCommandParser.Parse("0 name"), 0, "name");
    }

    [Fact]
    public void Parse_IdWithLeadingZeros_IsItsValue()
    {
        AssertCommand(GtpCommandParser.Parse("007 name"), 7, "name");
    }

    [Fact]
    public void Parse_LargestIntId_IsKept()
    {
        AssertCommand(GtpCommandParser.Parse("2147483647 name"), int.MaxValue, "name");
    }

    [Fact]
    public void Parse_IdAboveIntRange_IsTheCommandName()
    {
        // GtpCommand.Id is int; a larger number cannot be echoed, so it is not taken as an id.
        AssertCommand(GtpCommandParser.Parse("2147483648 name"), null, "2147483648", "name");
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("+1")]
    [InlineData("1a")]
    [InlineData("abc")]
    [InlineData("\u0661")]
    public void Parse_FirstTokenNotANonNegativeInteger_IsTheCommandName(string first)
    {
        AssertCommand(GtpCommandParser.Parse(first + " name"), null, first, "name");
    }

    [Fact]
    public void Parse_OnlyAnId_HasEmptyName()
    {
        AssertCommand(GtpCommandParser.Parse("5 # comment"), 5, "");
    }

    [Fact]
    public void Parse_SecondNumericToken_IsTheName()
    {
        AssertCommand(GtpCommandParser.Parse("1 2 3"), 1, "2", "3");
    }

    [Property(Replay = FixedSeed.Replay)]
    public void Parse_AnyLine_YieldsTokensWithoutSeparatorsOrControls(NonNull<string> line)
    {
        GtpCommand? command = GtpCommandParser.Parse(line.Get);

        if (command is null)
        {
            return;
        }

        foreach (string token in command.Args.Prepend(command.Name))
        {
            Assert.DoesNotContain(token, c => c == ' ' || c == '#' || char.IsControl(c));
        }

        Assert.DoesNotContain("", command.Args);
    }

    private static void AssertCommand(GtpCommand? command, int? id, string name, params string[] args)
    {
        Assert.NotNull(command);
        Assert.Equal(id, command.Id);
        Assert.Equal(name, command.Name);
        Assert.Equal(args, command.Args);
    }
}
