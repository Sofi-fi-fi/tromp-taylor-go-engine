using GoEngine.Core;
using GoEngine.Gtp;
using GoEngine.Tests.Shared;
using Xunit;
using Xunit.Abstractions;

namespace GoEngine.Tests.Gtp.Performance;

// Design §6 "GTP": play/undo streams on the default 19x19 board, without genmove, executed through the dispatcher in
// memory (lines parsed untimed), at 1000 and 8000 commands. Sizes and threshold deviate from the design's 1000/2000 and
// <= 3: linear is about 8 and an undo that replays the game about 64. <= 24, not 16: correct code measured 7.3-17.6 over
// 11 runs on a shared machine (the 8000-command median wandered 3.6-7.2 ms), so 16 failed about one run in 11.
[Collection(Measurement.Collection)]
[Trait(Measurement.Trait, Measurement.Category)]
public class GtpPerformanceTests(ITestOutputHelper output)
{
    private const int Size = 19;

    [Fact]
    public void PlayUndoStream_GrowsLinearly()
    {
        List<(Color Color, Point? Point)> game = Game(8000 * 3 / 5);

        Measured[] measured = Measurement.Measure(Stream(game, 1000), Stream(game, 8000));

        Measurement.AssertRatioAtMost(output, "GTP play/undo t(8000)/t(1000)", measured[1], measured[0], 24);
    }

    // Every third move is played, undone and played again, so 5 commands advance the game 3 moves and undos happen at
    // every depth up to 0.6 * commands: an undo that replays the game from the start makes the stream quadratic.
    private static Benchmark Stream(List<(Color Color, Point? Point)> game, int commands)
    {
        List<GtpCommand> stream = [];
        for (int i = 0; stream.Count < commands; i++)
        {
            string play = Play(game[i]);
            stream.Add(Parse(play));
            if (i % 3 == 2 && stream.Count + 2 <= commands)
            {
                stream.Add(Parse("undo"));
                stream.Add(Parse(play));
            }
        }

        Assert.Equal(commands, stream.Count);
        Assert.All(Run(stream), response => Assert.Equal("=\n\n", response));

        // One engine, undone to the empty board untimed before every repetition. A new engine per repetition re-grows
        // Core's undo journal every time: then the 1000-command median varied 2x between runs, and with a collection
        // before each repetition the ratio was 19-59 instead of ~8 (the move series saw the same, see the Core tests).
        GtpEngine reused = NewEngine();
        GtpCommand undo = Parse("undo");
        return Measurement.Operation(
            () =>
            {
                while (reused.Execute(undo) == "=\n\n")
                {
                }

                return reused;
            },
            engine => Execute(engine, stream));
    }

    private static List<string> Run(List<GtpCommand> stream)
    {
        GtpEngine engine = NewEngine();
        return [.. stream.Select(engine.Execute)];
    }

    private static GtpEngine NewEngine()
    {
        GtpEngine engine = new(new GoGameFactory());
        Assert.Equal("=\n\n", engine.Execute(Parse($"boardsize {Size}")));
        return engine;
    }

    private static void Execute(GtpEngine engine, List<GtpCommand> stream)
    {
        foreach (GtpCommand command in stream)
        {
            engine.Execute(command);
        }
    }

    private static GtpCommand Parse(string line)
    {
        GtpCommand? command = GtpCommandParser.Parse(line);
        Assert.NotNull(command);
        return command;
    }

    private static string Play((Color Color, Point? Point) move)
    {
        string color = move.Color == Color.Black ? "b" : "w";
        string vertex = move.Point is Point point ? GtpCoordinates.FormatVertex(point, Size) : "pass";
        return $"play {color} {vertex}";
    }

    // A legal fixed-seed game: each move is a random empty point legal for the side to move, or a pass when there is
    // none, because captures then open the board again (without passes a 19x19 game ends after about 670 moves).
    // The same generator as GoEngine.Tests' PerformanceInputs.Game, repeated because the test projects do not
    // reference each other.
    private static List<(Color Color, Point? Point)> Game(int moves)
    {
        Random random = new((int)FixedSeed.Seed);
        IGoEngine engine = new GoGameFactory().NewGame(RuleSet.Create(Size));
        Point[] points = [.. Enumerable.Range(0, Size * Size).Select(i => new Point(i % Size, i / Size))];
        List<(Color, Point?)> game = [];
        while (game.Count < moves)
        {
            PositionSnapshot position = engine.Snapshot();
            Assert.False(position.IsOver);
            Point[] empty = [.. points.Where(p => position[p] == PointState.Empty)];
            random.Shuffle(empty);
            Point? legal = empty.Cast<Point?>().FirstOrDefault(p => engine.Play(p!.Value).IsOk);
            if (legal is null)
            {
                engine.Pass();
            }

            game.Add((position.ToMove, legal));
        }

        return game;
    }
}
