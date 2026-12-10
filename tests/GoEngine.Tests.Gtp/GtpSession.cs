using GoEngine.Core;
using GoEngine.Gtp;
using Xunit;

namespace GoEngine.Tests.Gtp;

internal sealed class GtpSession
{
    private readonly GtpEngine _engine;

    // size null keeps the engine's starting board.
    public GtpSession(int? size = 9, int seed = GtpEngine.DefaultSeed)
    {
        _engine = new GtpEngine(Factory, seed);
        if (size is int value)
        {
            Assert.Equal("=\n\n", Run("boardsize " + value));
        }
    }

    public RecordingFactory Factory { get; } = new();

    public (Point? Point, Color Color, MoveStatus Status) LastMove => Factory.Moves[^1];

    public string Run(string line)
    {
        GtpCommand? command = GtpCommandParser.Parse(line);
        Assert.NotNull(command);
        return _engine.Execute(command);
    }

    // Runs each line and checks that it succeeds with an empty result.
    public void Setup(params string[] lines)
    {
        foreach (string line in lines)
        {
            Assert.Equal("=\n\n", Run(line));
        }
    }
}
