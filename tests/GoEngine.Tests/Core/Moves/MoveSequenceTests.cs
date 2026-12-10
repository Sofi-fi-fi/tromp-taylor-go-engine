using System.Diagnostics;
using GoEngine.Core;
using GoEngine.Reference;
using GoEngine.Tests.Support;
using Xunit;
using Xunit.Abstractions;

namespace GoEngine.Tests.Core.Moves;

// Every sequence of turns up to a depth from the empty board, Core against the Reference after every turn.
// A turn is a Play of each point with the default color and with each color, a Pass or an Undo.
// Depth-first: a subtree is left by Undo, or by replaying the turn an Undo took back.
public class MoveSequenceTests
{
    private readonly ITestOutputHelper _output;

    public MoveSequenceTests(ITestOutputHelper output)
    {
        _output = output;
    }

    // Depth 5 is the shallowest at which 2x2 reaches Superko with suicide forbidden.
    [Theory]
    [InlineData(2, 5, false)]
    [InlineData(2, 5, true)]
    [InlineData(3, 3, false)]
    [InlineData(3, 3, true)]
    public void EverySequence_MatchesReference(int size, int depth, bool allowSuicide)
    {
        Run(size, depth, allowSuicide);
    }

    // Heavy: about two minutes per case in Release.
    [Theory]
    [Trait(TestCategory.Name, TestCategory.Heavy)]
    [InlineData(2, 6, false)]
    [InlineData(2, 6, true)]
    [InlineData(3, 4, false)]
    [InlineData(3, 4, true)]
    public void EveryLongerSequence_MatchesReference(int size, int depth, bool allowSuicide)
    {
        Run(size, depth, allowSuicide);
    }

    private void Run(int size, int depth, bool allowSuicide)
    {
        Search search = Explore(size, depth, allowSuicide);

        // Catches: an enumeration that never reaches the rare rules. On 2x2 only: 3x3 needs more turns to
        // repeat a coloring. An allowed suicide on 2x2 always empties the board, so it is Superko, never Suicide.
        if (size == 2)
        {
            Assert.True(search.Count(MoveStatus.Superko) > 0, "No Superko.");
            Assert.True(search.Count(MoveStatus.Occupied) > 0, "No Occupied.");
            Assert.True(search.Captures > 0, "No accepted capture.");
            Assert.True(allowSuicide || search.Count(MoveStatus.Suicide) > 0, "No Suicide.");
        }
    }

    private Search Explore(int size, int depth, bool allowSuicide)
    {
        RuleSet rules = RuleSet.CreateForTests(size, allowSuicide: allowSuicide);
        PositionSnapshot empty = new(size, new PointState[size * size], Color.Black, 0, 0, 0);
        Search search = new(new ReferenceEngineFactory().Load(rules, empty), new GoGame(rules, empty, ZobristTable.Default), Turns(size));
        Stopwatch watch = Stopwatch.StartNew();
        search.Start(depth);
        _output.WriteLine(
            $"{size}x{size} depth {depth}, suicide {(allowSuicide ? "allowed" : "forbidden")}: {search.Nodes} turns in {watch.Elapsed.TotalSeconds:F1} s; "
                + $"Superko {search.Count(MoveStatus.Superko)}, Suicide {search.Count(MoveStatus.Suicide)}, "
                + $"Occupied {search.Count(MoveStatus.Occupied)}, captures {search.Captures}, self-captures {search.SelfCaptures}.");
        return search;
    }

    private static Turn[] Turns(int size)
    {
        List<Turn> turns = [];
        for (int i = 0; i < size * size; i++)
        {
            Point p = new(i % size, i / size);
            turns.Add(new Turn($"Play({p.X},{p.Y})", e => e.Play(p)));
            turns.Add(new Turn($"Play({p.X},{p.Y}) B", e => e.Play(p, Color.Black)));
            turns.Add(new Turn($"Play({p.X},{p.Y}) W", e => e.Play(p, Color.White)));
        }

        turns.Add(new Turn("Pass", e => e.Pass()));
        turns.Add(new Turn("Undo", null));
        return [.. turns];
    }

    // Move is null for Undo.
    private sealed record Turn(string Name, Func<IGoEngine, MoveResult>? Move);

    private sealed class Search
    {
        private readonly IGoEngine _reference;
        private readonly GoGame _core;
        private readonly Turn[] _turns;
        private readonly Dictionary<MoveStatus, int> _counts = [];
        private readonly List<PointState[]> _start;

        // Accepted turns still in effect, with the coloring each Play left (null for a Pass): what
        // SuperkoDifferentialTests.Compare expects in Core's superko history.
        private readonly Stack<Turn> _played = new();
        private readonly Stack<PointState[]?> _accepted = new();

        public Search(IGoEngine reference, GoGame core, Turn[] turns)
        {
            _reference = reference;
            _core = core;
            _turns = turns;
            _start = [SuperkoDifferentialTests.Coloring(core.Snapshot())];
        }

        public long Nodes { get; private set; }

        public int Captures { get; private set; }

        public int SelfCaptures { get; private set; }

        public int Count(MoveStatus status)
        {
            return _counts.GetValueOrDefault(status);
        }

        public void Start(int depth)
        {
            SuperkoDifferentialTests.Compare(_reference, _core, _start, _accepted, "Start");
            Explore(depth, "");
        }

        private void Explore(int depth, string path)
        {
            foreach (Turn turn in _turns)
            {
                string at = $"{path} {turn.Name}";
                Nodes++;
                if (turn.Move is null)
                {
                    Undo(depth, at);
                }
                else
                {
                    Move(turn, depth, at);
                }
            }
        }

        private void Move(Turn turn, int depth, string at)
        {
            MoveResult expected = turn.Move!(_reference);
            MoveResult actual = turn.Move(_core);
            Assert.True(expected == actual, $"{at}: Reference {expected}, Core {actual}.");
            _counts[actual.Status] = _counts.GetValueOrDefault(actual.Status) + 1;
            Captures += actual.Captured > 0 ? 1 : 0;
            SelfCaptures += actual.SelfCaptured > 0 ? 1 : 0;
            if (actual.IsOk)
            {
                Push(turn);
            }

            SuperkoDifferentialTests.Compare(_reference, _core, _start, _accepted, at);
            if (depth > 1)
            {
                Explore(depth - 1, at);
            }

            if (actual.IsOk)
            {
                Assert.True(_reference.Undo() && _core.Undo(), $"{at}: Undo after the subtree failed.");
                _played.Pop();
                _accepted.Pop();
            }
        }

        private void Undo(int depth, string at)
        {
            bool expected = _reference.Undo();
            Assert.True(expected == _core.Undo(), $"{at}: Undo differs, Reference {expected}.");
            Turn? undone = null;
            if (expected)
            {
                undone = _played.Pop();
                _accepted.Pop();
            }

            SuperkoDifferentialTests.Compare(_reference, _core, _start, _accepted, at);
            if (depth > 1)
            {
                Explore(depth - 1, at);
            }

            // The undone turn is replayed from the same state, so the default color is the same too.
            if (undone is not null)
            {
                MoveResult replayed = undone.Move!(_reference);
                Assert.True(replayed.IsOk && replayed == undone.Move(_core), $"{at}: replaying {undone.Name} failed.");
                Push(undone);
            }
        }

        private void Push(Turn turn)
        {
            _played.Push(turn);
            _accepted.Push(turn.Name == "Pass" ? null : SuperkoDifferentialTests.Coloring(_core.Snapshot()));
        }
    }
}
