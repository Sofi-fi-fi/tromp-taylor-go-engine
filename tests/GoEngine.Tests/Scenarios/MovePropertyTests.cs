using FsCheck;
using FsCheck.Fluent;
using GoEngine.Core;
using GoEngine.Tests.Support;
using Xunit;

namespace GoEngine.Tests.Scenarios;

public enum ActionKind
{
    Play,
    Pass,
    Undo,
}

// Coordinates may be off the board; Color null means the overload without a color.
public readonly record struct EngineAction(ActionKind Kind, int X, int Y, Color? Color);

// Engine-agnostic move invariants over random games: MV1, MV2, MV4, MV5, MV8, GM1, and PP4 (R7).
// Engines come from the factory unwrapped: each property must catch its own bug, not rely on CheckingEngine.
public abstract class MovePropertyTests : EngineContractTests
{
    [SeededProperty]
    public Property RandomGames_KeepMoveInvariants()
    {
        return Prop.ForAll(Games(), game =>
        {
            Play(game);
        });
    }

    // PP4 (R7): a reached position loads into an engine with the same snapshot, chains and liberties, that
    // answers every Play alike and cannot be undone. Only Superko may differ: the loaded engine has no
    // earlier history.
    [SeededProperty]
    public Property ReachedPosition_LoadsIntoEquivalentEngine()
    {
        return Prop.ForAll(Games(), game =>
        {
            IGoEngine engine = Play(game);
            PositionSnapshot position = engine.Snapshot();
            IGoEngine loaded = Factory.Load(Rules(game), position);

            Assert.Equal(position, loaded.Snapshot());
            foreach (Point p in AllPoints(position.Size))
            {
                Assert.True(engine.GetChain(p).SetEquals(loaded.GetChain(p)), $"GetChain{p} differs after loading.");
                Assert.True(engine.GetLiberties(p).SetEquals(loaded.GetLiberties(p)), $"GetLiberties{p} differs after loading.");
                foreach (Color color in new[] { Color.Black, Color.White })
                {
                    MoveResult original = Probe(engine, p, color);
                    MoveResult fresh = Probe(loaded, p, color);
                    if (original.Status != MoveStatus.Superko && fresh.Status != MoveStatus.Superko)
                    {
                        Assert.True(original == fresh, $"Play{p} {color}: {original} before loading, {fresh} after.");
                    }
                }
            }

            // IGoEngineFactory: Undo stops at the loaded position.
            Assert.False(loaded.Undo(), "Undo went past the loaded position.");
            Assert.Equal(position, loaded.Snapshot());
        });
    }

    // Rule 7 and IGoEngine: a single-stone suicide recreates the coloring before the move, which is in the
    // history (a pass does not change it), so it is Superko and never an accepted self-capture of one stone.
    [SeededProperty]
    public Property AcceptedPlay_NeverSelfCapturesOneStone()
    {
        return Prop.ForAll(Games(), game =>
        {
            IGoEngine engine = Factory.NewGame(Rules(game));
            for (int step = 0; step < game.Actions.Length; step++)
            {
                EngineAction action = game.Actions[step];
                if (action.Kind != ActionKind.Play)
                {
                    _ = action.Kind == ActionKind.Pass ? engine.Pass().IsOk : engine.Undo();
                    continue;
                }

                Point point = new(action.X, action.Y);
                MoveResult result = action.Color is Color c ? engine.Play(point, c) : engine.Play(point);
                Assert.False(result.IsOk && result.SelfCaptured == 1, $"Step {step} ({action}): {result}.");
            }
        });
    }

    private static RuleSet Rules((int Size, bool AllowSuicide, EngineAction[] Actions) game)
    {
        return RuleSet.CreateForTests(game.Size, allowSuicide: game.AllowSuicide);
    }

    // Plays and undoes one move, so the engine is unchanged for the next probe.
    private static MoveResult Probe(IGoEngine engine, Point p, Color color)
    {
        MoveResult result = engine.Play(p, color);
        if (result.IsOk)
        {
            Assert.True(engine.Undo());
        }

        return result;
    }

    private IGoEngine Play((int Size, bool AllowSuicide, EngineAction[] Actions) game)
    {
        IGoEngine engine = Factory.NewGame(Rules(game));
        Model model = new(0, 0, 0, 0);
        Stack<(PositionSnapshot Snapshot, Model Model)> accepted = new();

        for (int step = 0; step < game.Actions.Length; step++)
        {
            EngineAction action = game.Actions[step];
            string at = $"Step {step} ({action})";
            PositionSnapshot before = engine.Snapshot();
            bool over = model.Passes == PositionSnapshot.PassesToEndGame;

            if (action.Kind == ActionKind.Undo)
            {
                Assert.True(engine.Undo() == accepted.Count > 0, $"{at}: Undo result.");
                if (accepted.Count > 0)
                {
                    (PositionSnapshot snapshot, model) = accepted.Pop();
                    Assert.True(snapshot == engine.Snapshot(), $"{at}: Undo restored\n{engine.Snapshot()}\ninstead of\n{snapshot}");
                }
            }
            else
            {
                Point point = new(action.X, action.Y);
                Color color = action.Color ?? before.ToMove;
                State state = Capture(engine);
                MoveResult result = action.Kind == ActionKind.Pass
                    ? (action.Color is null ? engine.Pass() : engine.Pass(color))
                    : (action.Color is null ? engine.Play(point) : engine.Play(point, color));
                PositionSnapshot after = engine.Snapshot();

                // GM1: after two consecutive passes every Play and Pass is GameOver; before, a Pass is never rejected.
                Assert.True(!over || result == MoveResult.Rejected(MoveStatus.GameOver), $"{at}: {result} after the game ended.");
                Assert.True(over || action.Kind == ActionKind.Play || result == MoveResult.Success(0), $"{at}: Pass returned {result}.");

                if (!result.IsOk)
                {
                    // MV4.
                    AssertUnchanged(state, engine, at);
                }
                else
                {
                    accepted.Push((before, model));
                    model = action.Kind == ActionKind.Pass
                        ? model with { Passes = model.Passes + 1 }
                        : new Model(model.Placed + 1, model.Captured + result.Captured, model.SelfCaptured + result.SelfCaptured, 0);

                    // MV5: the overload without a color plays for the player to move, and the turn goes to the
                    // opposite of the color that moved.
                    Assert.True(after.ToMove == color.Opposite(), $"{at}: {after.ToMove} to move after {color} moved.");
                    if (action.Kind == ActionKind.Play && result.SelfCaptured == 0)
                    {
                        Assert.True(after[point] == color.ToPointState(), $"{at}: {after[point]} at the played point.");
                    }

                    // MV8: each removed stone is counted for its own color.
                    (int black, int white) = color == Color.Black
                        ? (result.SelfCaptured, result.Captured)
                        : (result.Captured, result.SelfCaptured);
                    Assert.True(
                        after.BlackStonesRemoved - before.BlackStonesRemoved == black
                            && after.WhiteStonesRemoved - before.WhiteStonesRemoved == white,
                        $"{at}: removed counters went from B{before.BlackStonesRemoved} W{before.WhiteStonesRemoved} "
                            + $"to B{after.BlackStonesRemoved} W{after.WhiteStonesRemoved} for {result}.");
                }
            }

            AssertAfterEveryStep(engine, model, at);
        }

        return engine;
    }

    private static void AssertAfterEveryStep(IGoEngine engine, Model model, string at)
    {
        PositionSnapshot s = engine.Snapshot();
        Point[] stones = [.. AllPoints(s.Size).Where(p => s[p] != PointState.Empty)];

        // MV1: holds with suicide allowed too, because an allowed suicide removes its chain.
        Point[] bare = [.. stones.Where(p => engine.GetLiberties(p).Count == 0)];
        Assert.True(bare.Length == 0, $"{at}: chain without liberties at {string.Join(", ", bare)}.");

        // MV2.
        int expected = model.Placed - model.Captured - model.SelfCaptured;
        Assert.True(stones.Length == expected, $"{at}: {stones.Length} stones, expected {expected}.");

        // GM1: over exactly after two consecutive passes of any colors.
        Assert.True(s.IsOver == (model.Passes == PositionSnapshot.PassesToEndGame), $"{at}: IsOver is {s.IsOver} after {model.Passes} passes.");
        Assert.True(s.ConsecutivePasses == model.Passes, $"{at}: {s.ConsecutivePasses} consecutive passes, expected {model.Passes}.");
    }

    private static void AssertUnchanged(State before, IGoEngine engine, string at)
    {
        State after = Capture(engine);
        Assert.True(before.Snapshot == after.Snapshot, $"{at}: rejection changed\n{before.Snapshot}\nto\n{after.Snapshot}");
        for (int i = 0; i < before.Chains.Length; i++)
        {
            Assert.True(before.Chains[i].SequenceEqual(after.Chains[i]), $"{at}: rejection changed GetChain at index {i}.");
            Assert.True(before.Liberties[i].SequenceEqual(after.Liberties[i]), $"{at}: rejection changed GetLiberties at index {i}.");
        }
    }

    private static State Capture(IGoEngine engine)
    {
        PositionSnapshot snapshot = engine.Snapshot();
        Point[] points = [.. AllPoints(snapshot.Size)];
        return new State(
            snapshot,
            [.. points.Select(p => Sorted(engine.GetChain(p)))],
            [.. points.Select(p => Sorted(engine.GetLiberties(p)))]);
    }

    private static Point[] Sorted(IEnumerable<Point> points)
    {
        return [.. points.OrderBy(p => p.Y).ThenBy(p => p.X)];
    }

    private static IEnumerable<Point> AllPoints(int size)
    {
        return Enumerable.Range(0, size * size).Select(i => new Point(i % size, i / size));
    }

    // Sizes 2-7, both suicide rules, one to three actions per point so boards fill up. Five modes: no
    // dominant color; one color plays 9 moves in 10 (long chains, frequent suicides); or one color
    // dominates the first half and the other the second, so long chains form and are then surrounded,
    // which is what multi-stone captures need. Coordinates run one past each edge, so off-board points
    // occur. Passes and undos are one action in twenty each, so few games end early.
    private static Arbitrary<(int Size, bool AllowSuicide, EngineAction[] Actions)> Games()
    {
        Gen<(int, bool, EngineAction[])> gen =
            from size in Gen.Choose(RuleSet.MinTestSize, 7)
            from allowSuicide in Gen.Elements(false, true)
            from perPoint in Gen.Choose(1, 3)
            from mode in Gen.Choose(0, 4)
            let count = size * size * perPoint
            from first in Action(size, Dominant(mode, firstHalf: true)).ArrayOf(count / 2)
            from second in Action(size, Dominant(mode, firstHalf: false)).ArrayOf(count - (count / 2))
            select (size, allowSuicide, (EngineAction[])[.. first, .. second]);
        return Arb.From(gen, Shrink);
    }

    private static Color? Dominant(int mode, bool firstHalf)
    {
        return mode switch
        {
            1 => Color.Black,
            2 => Color.White,
            3 => firstHalf ? Color.Black : Color.White,
            4 => firstHalf ? Color.White : Color.Black,
            _ => null,
        };
    }

    private static Gen<EngineAction> Action(int size, Color? dominant)
    {
        Gen<Color?> color = dominant is Color d
            ? Gen.Frequency((9, Gen.Constant<Color?>(d)), (1, Gen.Constant<Color?>(d.Opposite())))
            : Gen.Elements<Color?>(null, null, Color.Black, Color.White);
        // Off-board points are kept to one play in ten: drawn uniformly from one past each edge, they
        // would be most points on small boards, and games would make almost no captures.
        Gen<(int, int)> onBoard = from x in Gen.Choose(0, size - 1) from y in Gen.Choose(0, size - 1) select (x, y);
        Gen<(int, int)> anywhere = from x in Gen.Choose(-1, size) from y in Gen.Choose(-1, size) select (x, y);
        return
            from kind in Gen.Frequency(
                (38, Gen.Constant(ActionKind.Play)), (1, Gen.Constant(ActionKind.Pass)), (1, Gen.Constant(ActionKind.Undo)))
            from xy in Gen.Frequency((9, onBoard), (1, anywhere))
            from c in color
            select new EngineAction(kind, xy.Item1, xy.Item2, c);
    }

    // R8: smaller boards first (coordinates past the new edge become off-board points), then fewer actions.
    private static IEnumerable<(int Size, bool AllowSuicide, EngineAction[] Actions)> Shrink(
        (int Size, bool AllowSuicide, EngineAction[] Actions) game)
    {
        (int size, bool allowSuicide, EngineAction[] actions) = game;
        if (size > RuleSet.MinTestSize)
        {
            yield return (size - 1, allowSuicide, actions);
        }

        for (int chunk = actions.Length / 2; chunk >= 1; chunk /= 2)
        {
            for (int start = 0; start + chunk <= actions.Length; start += chunk)
            {
                yield return (size, allowSuicide, [.. actions[..start], .. actions[(start + chunk)..]]);
            }
        }
    }

    // Accepted plays, captured and self-captured stones so far, and consecutive passes.
    private sealed record Model(int Placed, int Captured, int SelfCaptured, int Passes);

    private sealed record State(PositionSnapshot Snapshot, Point[][] Chains, Point[][] Liberties);
}
