using FsCheck;
using FsCheck.Fluent;
using GoEngine.Core;
using GoEngine.Gtp;
using Xunit;

namespace GoEngine.Tests.Gtp;

// GTP3: no input breaks the session. Properties run with FixedSeed, as in the Sgf tests.
public class GtpHostFuzzTests
{
    [FixedSeedProperty]
    public Property Run_AnyLines_AnswersEveryCommandOnceUntilQuit()
    {
        return Prop.ForAll(Arb.From(GtpGenerators.Session), lines =>
        {
            string input = string.Join('\n', lines);
            var output = new StringWriter();

            var engine = new GtpEngine(new GoGameFactory());
            new GtpHost(engine).Run(new StringReader(input), output);

            List<GtpCommand> answered = AnsweredCommands(lines);
            string text = output.ToString();
            Assert.True(text.Length == 0 || text.EndsWith("\n\n", StringComparison.Ordinal), text);
            string[] responses = text.Split("\n\n")[..^1];
            Assert.Equal(answered.Count, responses.Length);
            foreach ((GtpCommand command, string response) in answered.Zip(responses))
            {
                string id = command.Id?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "";
                Assert.True(response.StartsWith("=" + id, StringComparison.Ordinal)
                    || response.StartsWith("?" + id, StringComparison.Ordinal), response);
            }

            // Every handler reports bad input with an error response, so a caught exception is a bug.
            Assert.True(engine.UnexpectedExceptions == 0, engine.LastUnexpectedException);
        });
    }

    // The generator must reach what the property exists for; sampled with the fixed seed.
    [Fact]
    public void Generator_ProducesGarbageCommandsIdsCommentsAndQuit()
    {
        string[] lines = Gen.Sample(GtpGenerators.Session, 100, new Rnd(FixedSeed.Seed, FixedSeed.Gamma), 100)
            .SelectMany(session => session)
            .ToArray();

        Assert.Contains(lines, line => line.Any(c => char.IsControl(c) && c != '\t'));
        Assert.Contains(lines, line => line.Any(char.IsSurrogate));
        Assert.Contains(lines, line => line.Contains('#', StringComparison.Ordinal));
        Assert.Contains(lines, line => GtpCommandParser.Parse(line)?.Id is not null);
        Assert.Contains(lines, line => GtpCommandParser.Parse(line) is null);
        Assert.Contains(lines, line => GtpCommandParser.Parse(line) is { Name: "quit", Args.Count: 0 });
        Assert.Contains(lines, line => GtpCommandParser.Parse(line) is { Name: "genmove", Args.Count: 1 });
        Assert.Contains(lines, line => GtpCommandParser.Parse(line) is { Name: "fixed_handicap", Args.Count: 1 });
        Assert.Contains(lines, line => GtpCommandParser.Parse(line) is { Name: "final_status_list", Args.Count: 1 });
        Assert.Contains(lines, line => GtpCommandParser.Parse(line) is { Name: "tt-mark_dead", Args.Count: 1 });
        Assert.Contains(lines, line => GtpCommandParser.Parse(line) is { Name: "tt-unmark_dead", Args.Count: 1 });
        Assert.Contains(lines, line => GtpCommandParser.Parse(line) is { Name: "tt-clear_dead", Args.Count: 0 });
    }

    // The oracle: lines the parser does not skip, up to and including the first quit that succeeds.
    private static List<GtpCommand> AnsweredCommands(IEnumerable<string> lines)
    {
        var answered = new List<GtpCommand>();
        foreach (string line in lines)
        {
            if (GtpCommandParser.Parse(line) is not GtpCommand command)
            {
                continue;
            }

            answered.Add(command);
            if (command is { Name: "quit", Args.Count: 0 })
            {
                break;
            }
        }

        return answered;
    }
}
