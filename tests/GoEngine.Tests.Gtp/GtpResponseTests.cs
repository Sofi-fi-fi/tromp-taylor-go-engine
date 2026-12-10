using FsCheck;
using FsCheck.Xunit;
using GoEngine.Gtp;
using Xunit;

namespace GoEngine.Tests.Gtp;

public class GtpResponseTests
{
    [Fact]
    public void Format_SuccessWithoutId_StartsWithEqualsAndEndsWithEmptyLine()
    {
        Assert.Equal("= 2\n\n", GtpResponse.Success("2").Format(null));
    }

    [Fact]
    public void Format_SuccessWithId_PutsIdRightAfterEquals()
    {
        Assert.Equal("=12 2\n\n", GtpResponse.Success("2").Format(12));
    }

    [Fact]
    public void Format_SuccessWithZeroId_KeepsTheId()
    {
        Assert.Equal("=0 2\n\n", GtpResponse.Success("2").Format(0));
    }

    [Fact]
    public void Format_FailureWithoutId_StartsWithQuestionMark()
    {
        Assert.Equal("? unknown command\n\n", GtpResponse.Failure("unknown command").Format(null));
    }

    [Fact]
    public void Format_FailureWithId_KeepsTheId()
    {
        Assert.Equal("?7 unknown command\n\n", GtpResponse.Failure("unknown command").Format(7));
    }

    [Fact]
    public void Format_EmptySuccessWithoutId_IsEqualsAlone()
    {
        Assert.Equal("=\n\n", GtpResponse.Success("").Format(null));
    }

    [Fact]
    public void Format_EmptySuccessWithId_IsEqualsAndIdAlone()
    {
        Assert.Equal("=3\n\n", GtpResponse.Success("").Format(3));
    }

    [Fact]
    public void Format_EmptyFailure_IsQuestionMarkAndIdAlone()
    {
        Assert.Equal("?3\n\n", GtpResponse.Failure("").Format(3));
    }

    [Fact]
    public void Format_TrailingWhitespace_IsRemoved()
    {
        Assert.Equal("=1 B+7.5\n\n", GtpResponse.Success("B+7.5 \t\n\n").Format(1));
    }

    [Fact]
    public void Format_WhitespaceOnlyResult_IsEqualsAlone()
    {
        Assert.Equal("=1\n\n", GtpResponse.Success("  \n ").Format(1));
    }

    [Fact]
    public void Format_MultiLineResult_KeepsLinesAfterTheFirst()
    {
        Assert.Equal("=4 play\nquit\n\n", GtpResponse.Success("play\nquit").Format(4));
    }

    [Fact]
    public void Format_MultiLineResult_TrimsTrailingWhitespaceOfEveryLine()
    {
        Assert.Equal("= a\nb\nc\n\n", GtpResponse.Success("a  \nb\t\nc").Format(null));
    }

    [Fact]
    public void Format_ResultStartingWithLineBreak_LeavesMarkerAloneOnFirstLine()
    {
        Assert.Equal("=2\n  A B\n1 . .\n\n", GtpResponse.Success("\n  A B\n1 . .").Format(2));
    }

    [Fact]
    public void Format_EmptyLineInsideResult_IsDropped()
    {
        // Catches: an empty line inside a result would end the response early for the controller.
        Assert.Equal("? first\nsecond\n\n", GtpResponse.Failure("first\n\n \nsecond").Format(null));
    }

    [Fact]
    public void Format_CarriageReturnsInResult_AreRemoved()
    {
        Assert.Equal("? bad\nthing\n\n", GtpResponse.Failure("bad\r\nthing\r").Format(null));
    }

    [Property(Replay = FixedSeed.Replay)]
    public void Format_AnyText_IsOneResponseEndingWithItsOnlyEmptyLine(NonNull<string> text, bool success, int? id)
    {
        GtpResponse response = success ? GtpResponse.Success(text.Get) : GtpResponse.Failure(text.Get);

        string formatted = response.Format(id is null ? null : Math.Abs(id.Value % 1000));

        Assert.StartsWith(success ? "=" : "?", formatted);
        Assert.EndsWith("\n\n", formatted);
        Assert.Equal(formatted.Length - 2, formatted.IndexOf("\n\n", StringComparison.Ordinal));
        Assert.DoesNotContain('\r', formatted);
    }
}
