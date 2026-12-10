using System.Globalization;
using System.Text;
using GoEngine.Core;

namespace GoEngine.Gtp;

internal sealed class GtpEngine
{
    // genmove's default seed; fixed so that a session replays identically.
    public const int DefaultSeed = 20261127;

    // GTP's standard board, used until the controller sends boardsize.
    private const int StartingSize = 19;

    // The largest |blackArea - whiteArea|: every point of the largest board.
    private const decimal MaxAreaDifference = RuleSet.MaxSize * RuleSet.MaxSize;

    // Komi magnitudes up to this bound keep blackArea - whiteArea - komi inside decimal's range, so the
    // subtraction in final_score can never throw; a larger value is treated like decimal overflow.
    private const decimal MaxAbsKomi = decimal.MaxValue - MaxAreaDifference;

    // 28 '#' cover decimal's maximum scale. Not G29: it switches to exponent notation (1E-07) for small values.
    private const string MarginFormat = "0.############################";

    private readonly Dictionary<string, Command> _commands = new(StringComparer.Ordinal);
    private readonly IGoEngineFactory _factory;
    private readonly Random _random;
    private IGoEngine _game;
    private int _size = StartingSize;

    // Komi lives here, not in the game's RuleSet: spec 6.3.2 requires accepting any komi, while RuleSet
    // limits it to the points on the board, and komi may change mid-game without losing the history.
    // The default is RuleSet.Create's, so there is one default komi in the solution.
    private decimal _komi;

    public GtpEngine(IGoEngineFactory factory, int seed = DefaultSeed)
    {
        ArgumentNullException.ThrowIfNull(factory);
        _factory = factory;
        _random = new Random(seed);
        RuleSet rules = RuleSet.Create(StartingSize);
        _komi = rules.Komi;
        _game = factory.NewGame(rules);

        Register("protocol_version", 0, _ => GtpResponse.Success("2"));
        Register("name", 0, _ => GtpResponse.Success("GoEngine"));
        // A fixed string: the informational version carries "+<commit sha>", so it changes with every build.
        Register("version", 0, _ => GtpResponse.Success("1.0"));
        Register("known_command", 1, args => GtpResponse.Success(_commands.ContainsKey(args[0]) ? "true" : "false"));
        Register("list_commands", 0, _ => GtpResponse.Success(ListCommands()));
        Register("quit", 0, _ =>
        {
            QuitRequested = true;
            return GtpResponse.Success("");
        });

        Register("boardsize", 1, args => BoardSize(args[0]));
        Register("clear_board", 0, _ => ClearBoard());
        Register("komi", 1, args => Komi(args[0]));
        Register("play", 2, args => Play(args[0], args[1]));
        Register("genmove", 1, args => GenMove(args[0]));
        Register("undo", 0, _ => _game.Undo() ? GtpResponse.Success("") : GtpResponse.Failure("cannot undo"));
        Register("fixed_handicap", 1, args => FixedHandicap(args[0]));
        Register("final_score", 0, _ => GtpResponse.Success(FinalScore()));
        Register("showboard", 0, _ => GtpResponse.Success(ShowBoard()));
    }

    public bool QuitRequested { get; private set; }

    // Returns the formatted response, id included.
    public string Execute(GtpCommand command)
    {
        return Dispatch(command).Format(command.Id);
    }

    private GtpResponse Dispatch(GtpCommand command)
    {
        // Command names are case-sensitive: spec 6 defines them in lower case only.
        if (!_commands.TryGetValue(command.Name, out Command? handler))
        {
            return GtpResponse.Failure("unknown command");
        }

        // Every command has a fixed argument count, so one check here covers all handlers.
        if (command.Args.Count != handler.ArgCount)
        {
            return GtpResponse.Failure("syntax error");
        }

        try
        {
            return handler.Run(command.Args);
        }
        catch (Exception exception)
        {
            // GTP3: no command may end the session; an unexpected error is just a failed command.
            return GtpResponse.Failure(exception.Message);
        }
    }

    private GtpResponse BoardSize(string argument)
    {
        if (!int.TryParse(argument, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int size))
        {
            return GtpResponse.Failure("syntax error");
        }

        RuleSet rules;
        try
        {
            // RuleSet is the only judge of the size: a second range here could drift from it (bug-lab 6).
            rules = RuleSet.Create(size);
        }
        catch (ArgumentOutOfRangeException)
        {
            return GtpResponse.Failure("unacceptable size");
        }

        // The size changes only once the new game exists, so a failing factory leaves the old game intact.
        _game = _factory.NewGame(rules);
        _size = size;
        return GtpResponse.Success("");
    }

    private GtpResponse ClearBoard()
    {
        _game = _factory.NewGame(RuleSet.Create(_size));
        return GtpResponse.Success("");
    }

    private GtpResponse FixedHandicap(string argument)
    {
        if (!int.TryParse(argument, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int stones))
        {
            return GtpResponse.Failure("syntax error");
        }

        // Spec 6.3.2: only valid on an empty board. The board decides, not the history: after play and undo
        // nothing is on it.
        if (!IsEmpty(_game.Snapshot()))
        {
            return GtpResponse.Failure("board not empty");
        }

        RuleSet rules = RuleSet.Create(_size);
        PositionSnapshot position;
        try
        {
            // Core's table is the only one; it also rejects sizes other than 9, 13 and 19, which the spec
            // allows but design §3 does not. "invalid number of stones" is the only spec message that fits.
            position = Handicap.CreatePosition(rules, stones);
        }
        catch (ArgumentOutOfRangeException)
        {
            return GtpResponse.Failure("invalid number of stones");
        }

        // Loading makes the handicap the first history entry, not a move (spec: not in the move history), so
        // undo stops at it; White moves next. Komi stays the adapter's.
        _game = _factory.Load(rules, position);
        return GtpResponse.Success(string.Join(' ', Handicap.FixedPoints(_size, stones)
            .Select(point => GtpCoordinates.FormatVertex(point, _size))));
    }

    private static bool IsEmpty(PositionSnapshot position)
    {
        for (int y = 0; y < position.Size; y++)
        {
            for (int x = 0; x < position.Size; x++)
            {
                if (position[new Point(x, y)] != PointState.Empty)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private GtpResponse Komi(string argument)
    {
        // Float allows an exponent (spec 3.2.1: a float); NaN, infinities and overflow do not parse as decimal.
        if (!decimal.TryParse(argument, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal komi)
            || Math.Abs(komi) > MaxAbsKomi)
        {
            return GtpResponse.Failure("syntax error");
        }

        _komi = komi;
        return GtpResponse.Success("");
    }

    private GtpResponse Play(string colorArgument, string vertexArgument)
    {
        if (!GtpCoordinates.TryParseColor(colorArgument, out Color color)
            || !GtpCoordinates.TryParseVertex(vertexArgument, _size, out Point? vertex))
        {
            return GtpResponse.Failure("syntax error");
        }

        // Every rejection (off-board, occupied, suicide, superko, game over) is "illegal move": spec 6.3.3
        // names no other message, and the engine leaves the game unchanged.
        MoveResult result = vertex is Point point ? _game.Play(point, color) : _game.Pass(color);
        return result.IsOk ? GtpResponse.Success("") : GtpResponse.Failure("illegal move");
    }

    private GtpResponse GenMove(string colorArgument)
    {
        if (!GtpCoordinates.TryParseColor(colorArgument, out Color color))
        {
            return GtpResponse.Failure("syntax error");
        }

        PositionSnapshot position = _game.Snapshot();
        // genmove never fails (spec 6.3.3), but after two passes the engine accepts no move: answer pass.
        if (position.IsOver)
        {
            return GtpResponse.Success("pass");
        }

        Point[] candidates = Candidates(position, color.ToPointState());
        _random.Shuffle(candidates);
        foreach (Point point in candidates)
        {
            // A rejected Play changes nothing, so trying candidates in random order picks a random legal move
            // without repeating the rules here.
            if (_game.Play(point, color).IsOk)
            {
                return GtpResponse.Success(GtpCoordinates.FormatVertex(point, _size));
            }
        }

        _game.Pass(color);
        return GtpResponse.Success("pass");
    }

    // Empty points other than the mover's own eyes (all on-board neighbours are the mover's stones).
    private Point[] Candidates(PositionSnapshot position, PointState own)
    {
        var candidates = new List<Point>();
        for (int y = 0; y < _size; y++)
        {
            for (int x = 0; x < _size; x++)
            {
                var point = new Point(x, y);
                if (position[point] == PointState.Empty && !IsOwnEye(position, point, own))
                {
                    candidates.Add(point);
                }
            }
        }

        return [.. candidates];
    }

    private static bool IsOwnEye(PositionSnapshot position, Point point, PointState own)
    {
        Point[] neighbours =
        [
            point with { X = point.X - 1 },
            point with { X = point.X + 1 },
            point with { Y = point.Y - 1 },
            point with { Y = point.Y + 1 },
        ];
        return neighbours.Where(position.Contains).All(neighbour => position[neighbour] == own);
    }

    private string FinalScore()
    {
        // Only the areas come from the engine: its ScoreResult carries the RuleSet's komi, not the adapter's.
        ScoreResult score = _game.Score();
        decimal margin = score.BlackArea - score.WhiteArea - _komi;
        if (margin == 0)
        {
            return "0";
        }

        string winner = margin > 0 ? "B+" : "W+";
        return winner + Math.Abs(margin).ToString(MarginFormat, CultureInfo.InvariantCulture);
    }

    // Column letters on top, then rows from the top (row = size) down to 1. The leading line break leaves the
    // response marker alone on its line, so every board line starts at the left margin.
    private string ShowBoard()
    {
        PositionSnapshot position = _game.Snapshot();
        int width = _size.ToString(CultureInfo.InvariantCulture).Length;

        var board = new StringBuilder("\n");
        board.Append(' ', width);
        for (int x = 0; x < _size; x++)
        {
            board.Append(' ').Append(GtpCoordinates.Columns[x]);
        }

        for (int y = 0; y < _size; y++)
        {
            board.Append('\n').Append((_size - y).ToString(CultureInfo.InvariantCulture).PadLeft(width));
            for (int x = 0; x < _size; x++)
            {
                board.Append(' ').Append(position[new Point(x, y)] switch
                {
                    PointState.Black => 'X',
                    PointState.White => 'O',
                    _ => '.',
                });
            }
        }

        return board.ToString();
    }

    private string ListCommands()
    {
        // Sorted, not in registration order: the output does not change when registrations are reordered.
        return string.Join('\n', _commands.Keys.Order(StringComparer.Ordinal));
    }

    private void Register(string name, int argCount, Func<IReadOnlyList<string>, GtpResponse> run)
    {
        _commands.Add(name, new Command(argCount, run));
    }

    private sealed record Command(int ArgCount, Func<IReadOnlyList<string>, GtpResponse> Run);
}
