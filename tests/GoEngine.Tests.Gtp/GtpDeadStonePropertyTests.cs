using FsCheck;
using FsCheck.Fluent;
using GoEngine.Core;
using GoEngine.Gtp;
using Xunit;

namespace GoEngine.Tests.Gtp;

public class GtpDeadStonePropertyTests
{
    private const int Size = 9;

    private static readonly Gen<(string Color, int X, int Y)> Move =
        from color in Gen.Elements("b", "w")
        from x in Gen.Choose(0, Size - 1)
        from y in Gen.Choose(0, Size - 1)
        select (color, x, y);

    // Moves to play (rejected ones included), then per chain in reading order: mark it?, which stone names it.
    private static readonly Gen<((string Color, int X, int Y)[] Moves, bool[] Marks, int[] Picks)> Input =
        from count in Gen.Choose(0, 80)
        from moves in Move.ArrayOf(count)
        from marks in Gen.Elements(true, false).ArrayOf(Size * Size)
        from picks in Gen.Choose(0, Size * Size - 1).ArrayOf(Size * Size)
        select (moves, marks, picks);

    [FixedSeedProperty]
    public Property FinalStatusList_DeadAndAlive_PartitionTheStonesIntoChains()
    {
        return Prop.ForAll(Arb.From(Input), input =>
        {
            var session = new GtpSession(Size);
            foreach ((string color, int x, int y) in input.Moves)
            {
                session.Run($"play {color} {GtpCoordinates.FormatVertex(new Point(x, y), Size)}");
            }

            IGoEngine engine = session.Factory.Current!;
            List<HashSet<string>> chains = Chains(engine);
            var marked = new HashSet<string>();
            var refused = new HashSet<string>();
            for (int i = 0; i < chains.Count; i++)
            {
                if (input.Marks[i])
                {
                    // A pass-alive chain is refused; the partition below then holds over the accepted marks.
                    string stone = chains[i].ElementAt(input.Picks[i] % chains[i].Count);
                    string response = session.Run("tt-mark_dead " + stone);
                    if (response.StartsWith('?'))
                    {
                        refused.Add(stone);
                        continue;
                    }

                    Assert.Equal("=\n\n", response);
                    marked.UnionWith(chains[i]);
                }
            }

            List<string[]> dead = StatusLines(session, "dead");
            List<string[]> alive = StatusLines(session, "alive");

            foreach (string[] line in dead.Concat(alive))
            {
                Assert.True(chains.Any(chain => chain.SetEquals(line)), string.Join(' ', line));
                Assert.Equal(line.Length, line.Distinct().Count());
            }

            string[] listed = [.. dead.Concat(alive).SelectMany(line => line)];
            Assert.Equal(listed.Length, listed.Distinct().Count());
            Assert.True(chains.SelectMany(chain => chain).ToHashSet().SetEquals(listed));
            Assert.True(marked.SetEquals(dead.SelectMany(line => line)));
            Assert.DoesNotContain(dead.SelectMany(line => line), refused.Contains);
        });
    }

    // The oracle: the engine's own chains, each as GTP vertices.
    private static List<HashSet<string>> Chains(IGoEngine engine)
    {
        PositionSnapshot position = engine.Snapshot();
        var seen = new HashSet<Point>();
        var chains = new List<HashSet<string>>();
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                var point = new Point(x, y);
                if (position[point] != PointState.Empty && !seen.Contains(point))
                {
                    IReadOnlySet<Point> chain = engine.GetChain(point);
                    seen.UnionWith(chain);
                    chains.Add([.. chain.Select(p => GtpCoordinates.FormatVertex(p, Size))]);
                }
            }
        }

        return chains;
    }

    private static List<string[]> StatusLines(GtpSession session, string status)
    {
        string response = session.Run("final_status_list " + status);
        Assert.StartsWith("=", response);
        Assert.EndsWith("\n\n", response);
        return [.. response[1..^2].TrimStart(' ')
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split(' '))];
    }
}
