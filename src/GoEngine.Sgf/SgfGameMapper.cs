using System.Globalization;
using GoEngine.Core;

namespace GoEngine.Sgf;

/// <summary>Converts between an SGF game tree (FF[4], Go) and a <see cref="GameRecord"/>.</summary>
/// <remarks>
/// Coordinates: the first letter is the column (<c>a</c> = left, X = 0), the second the row
/// (<c>a</c> = top, Y = 0). <see cref="Point"/> also puts <c>(0, 0)</c> at the top left, so no row is flipped.
/// Point lists may be compressed: <c>[aa:cc]</c> is the rectangle from its upper-left to its lower-right corner.
/// </remarks>
public static class SgfGameMapper
{
    // FF[4] go.html: SZ defaults to 19 for Go.
    private const int DefaultSize = 19;

    // 28 optional digits: the largest decimal scale, so no digit is lost and no trailing zero is written.
    private const string KomiFormat = "0.############################";

    /// <summary>Reads the main line: the first variation at every branch.</summary>
    /// <remarks>
    /// <c>HA</c> with <c>AB</c> on exactly its <see cref="Handicap.FixedPoints"/> is read as
    /// <see cref="GameRecord.Handicap"/>; any other root setup as <see cref="GameRecord.Setup"/>, where <c>HA</c>
    /// only has to count the <c>AB</c> stones.
    /// </remarks>
    /// <param name="tree">
    /// A Go game tree with a square board; setup (<c>AB</c>, <c>AW</c>, <c>AE</c>, <c>PL</c>) and <c>HA</c> only in the
    /// root, with no point set twice and a liberty for every chain.
    /// </param>
    /// <param name="allowSuicide">The <see cref="RuleSet.AllowSuicide"/> of the record; SGF has no property for it.</param>
    /// <exception cref="SgfMappingException">The tree describes a game that is not supported.</exception>
    public static GameRecord ToRecord(SgfGameTree tree, bool allowSuicide = false)
    {
        ArgumentNullException.ThrowIfNull(tree);

        RuleSet rules = ReadRules(tree.Sequence[0], allowSuicide);
        (int handicap, PositionSnapshot? setup) = ReadStart(tree.Sequence[0], rules.Size);
        var moves = new List<GameMove>();
        bool isRoot = true;
        SgfGameTree current = tree;
        // A loop, not recursion: the main line of a deeply nested file cannot overflow the stack.
        while (true)
        {
            foreach (SgfNode node in current.Sequence)
            {
                ReadMove(node, isRoot, rules.Size, moves);
                isRoot = false;
            }

            if (current.Variations.Count == 0)
            {
                return setup is null ? new GameRecord(rules, moves, handicap) : WithSetup(rules, setup, moves);
            }

            current = current.Variations[0];
        }
    }

    /// <summary>
    /// Writes the record as one sequence: a root node with <c>FF</c>, <c>GM</c>, <c>SZ</c>, <c>KM</c> and the start
    /// position, then one node per move. A handicap is written as <c>HA</c> and <c>AB</c>; a setup as <c>AB</c> and
    /// <c>AW</c>, compressed and only for a color with stones, and always <c>PL</c>.
    /// </summary>
    /// <remarks>
    /// <see cref="RuleSet.AllowSuicide"/> is not written: the caller keeps it and passes it to <see cref="ToRecord"/>.
    /// </remarks>
    public static SgfGameTree ToTree(GameRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        var root = new List<SgfProperty>
        {
            new("FF", "4"),
            new("GM", "1"),
            new("SZ", record.Rules.Size.ToString(CultureInfo.InvariantCulture)),
            new("KM", FormatKomi(record.Rules.Komi)),
        };
        if (record.Handicap > 0)
        {
            // AB in the fixed placement order, so a file written here lists the stones as GTP places them.
            root.Add(new SgfProperty("HA", record.Handicap.ToString(CultureInfo.InvariantCulture)));
            root.Add(new SgfProperty("AB", Handicap.FixedPoints(record.Rules.Size, record.Handicap).Select(FormatPoint)));
        }

        if (record.Setup is PositionSnapshot setup)
        {
            AddStones(root, "AB", setup, PointState.Black);
            AddStones(root, "AW", setup, PointState.White);

            // Always written, so the side to move does not depend on the reader's default.
            root.Add(new SgfProperty("PL", setup.ToMove == Color.Black ? "B" : "W"));
        }

        var nodes = new List<SgfNode>(record.Moves.Count + 1) { new(root) };
        foreach (GameMove move in record.Moves)
        {
            string identifier = move.Color == Color.Black ? "B" : "W";
            // FF[4] go.html: "[]" is the pass; "[tt]" is the older form, read but not written.
            string value = move.Point is Point point ? FormatPoint(point) : "";
            nodes.Add(new SgfNode(new SgfProperty(identifier, value)));
        }

        return new SgfGameTree(nodes);
    }

    private static RuleSet ReadRules(SgfNode root, bool allowSuicide)
    {
        int size = DefaultSize;
        decimal? komi = null;
        foreach (SgfProperty property in root.Properties)
        {
            switch (property.Identifier)
            {
                case "GM":
                    if (Single(property) != "1")
                    {
                        throw new SgfMappingException($"GM[{property.Values[0]}] is not Go (GM[1]).");
                    }

                    break;
                case "SZ":
                    // Digits only: FF[4] writes a square board as SZ[n] (SZ[n:n] is illegal), and
                    // rectangular boards SZ[w:h] are not supported (design doc).
                    if (!int.TryParse(Single(property), NumberStyles.None, CultureInfo.InvariantCulture, out size))
                    {
                        throw new SgfMappingException($"SZ[{property.Values[0]}] is not a square board size.");
                    }

                    break;
                case "KM":
                    // FF[4] Real: optional sign, digits, optional fraction; invariant culture, so a
                    // decimal-comma locale cannot change the value.
                    if (!decimal.TryParse(
                            Single(property),
                            NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                            CultureInfo.InvariantCulture,
                            out decimal value))
                    {
                        throw new SgfMappingException($"KM[{property.Values[0]}] is not a number.");
                    }

                    komi = value;
                    break;
            }
        }

        try
        {
            return komi is decimal k
                ? RuleSet.Create(size, k, allowSuicide)
                : RuleSet.Create(size, allowSuicide: allowSuicide);
        }
        catch (ArgumentOutOfRangeException e)
        {
            throw new SgfMappingException($"Unsupported rules: {e.Message}", e);
        }
    }

    // The start position from the root: a fixed handicap count, or a setup position, or neither.
    private static (int Handicap, PositionSnapshot? Setup) ReadStart(SgfNode root, int size)
    {
        SgfProperty? count = root.Properties.FirstOrDefault(p => p.Identifier == "HA");
        SgfProperty? player = root.Properties.FirstOrDefault(p => p.Identifier == "PL");

        // FF[4]: a point must not be set twice in one node, inside one property or across AB, AW and AE.
        var seen = new HashSet<Point>();
        List<Point> black = ReadSetupList(root, "AB", size, seen);
        List<Point> white = ReadSetupList(root, "AW", size, seen);
        List<Point> empty = ReadSetupList(root, "AE", size, seen);

        // Not AE: alone it clears points of an empty board, with Black to move, which is a game without a setup.
        bool hasSetup = root.Properties.Any(p => p.Identifier is "AB" or "AW") || player is not null;

        int stones = 0;
        if (count is not null)
        {
            if (!int.TryParse(Single(count), NumberStyles.None, CultureInfo.InvariantCulture, out stones))
            {
                throw new SgfMappingException($"HA[{count.Values[0]}] is not a number.");
            }

            // FF[4] makes HA informational: it is kept only as a fixed handicap, but must agree with the stones.
            if (stones != black.Count)
            {
                throw new SgfMappingException($"HA[{stones}] is not the number of AB stones ({black.Count}).");
            }
        }

        if (!hasSetup)
        {
            return (0, null);
        }

        // The fixed stones alone are a Handicap, so such a game keeps the GTP-compatible round trip.
        if (count is not null && white.Count == 0 && empty.Count == 0 && player is null && IsFixedPlacement(size, black))
        {
            return (stones, null);
        }

        // FF[4] go.html: without PL, White moves first in a handicap game and Black otherwise. HA[0] means no handicap
        // stones, so nothing gives White the first move.
        Color toMove = player is null
            ? (stones > 0 ? Color.White : Color.Black)
            : Single(player) switch
            {
                "B" => Color.Black,
                "W" => Color.White,
                string value => throw new SgfMappingException($"PL[{value}] is not B or W."),
            };

        // AE needs no step: the start board is empty, so clearing a point changes nothing.
        var coloring = new PointState[size * size];
        foreach (Point point in black)
        {
            coloring[(point.Y * size) + point.X] = PointState.Black;
        }

        foreach (Point point in white)
        {
            coloring[(point.Y * size) + point.X] = PointState.White;
        }

        return (0, new PositionSnapshot(size, coloring, toMove, 0, 0, 0));
    }

    private static bool IsFixedPlacement(int size, List<Point> black)
    {
        try
        {
            return black.ToHashSet().SetEquals(Handicap.FixedPoints(size, black.Count));
        }
        catch (ArgumentOutOfRangeException)
        {
            // No fixed placement for this count and size: the stones are a free placement.
            return false;
        }
    }

    private static GameRecord WithSetup(RuleSet rules, PositionSnapshot setup, List<GameMove> moves)
    {
        try
        {
            return new GameRecord(rules, setup, moves);
        }
        catch (ArgumentException e)
        {
            // GameRecord checks the liberties (through Core); the file is what is wrong, so the mapper's error is thrown.
            throw new SgfMappingException($"Unsupported setup: {e.Message}", e);
        }
    }

    // The points of every value of the property; an absent property is an empty list.
    private static List<Point> ReadSetupList(SgfNode node, string identifier, int size, HashSet<Point> seen)
    {
        var points = new List<Point>();
        foreach (SgfProperty property in node.Properties.Where(p => p.Identifier == identifier))
        {
            foreach (string value in property.Values)
            {
                foreach (Point point in ReadPointListValue(identifier, value, size))
                {
                    if (!seen.Add(point))
                    {
                        throw new SgfMappingException($"[{FormatPoint(point)}] is set more than once in one node.");
                    }

                    points.Add(point);
                }
            }
        }

        return points;
    }

    // FF[4] list of points: a point, or the compose value "xy:zw", the rectangle from its upper-left corner xy to its
    // lower-right corner zw. The lexer has already unescaped the value, so "\:" reads as ":" here; harmless, as a valid
    // point holds neither ':' nor '\'. No pass value: "" and "tt" set no stone, so they are errors in a list.
    private static IEnumerable<Point> ReadPointListValue(string identifier, string value, int size)
    {
        string[] corners = value.Split(':');
        if (corners.Length > 2
            || !TryParsePoint(corners[0], size, out Point first)
            || !TryParsePoint(corners[^1], size, out Point last)
            // FF[4]: corners in this order only, and a 1x1 rectangle must be written as a point.
            || last.X < first.X
            || last.Y < first.Y
            || (corners.Length == 2 && first == last))
        {
            throw new SgfMappingException($"{identifier}[{value}] is not a point or a rectangle on a {size}x{size} board.");
        }

        return Rectangle(first, last);
    }

    private static List<Point> Rectangle(Point first, Point last)
    {
        var points = new List<Point>();
        for (int y = first.Y; y <= last.Y; y++)
        {
            for (int x = first.X; x <= last.X; x++)
            {
                points.Add(new Point(x, y));
            }
        }

        return points;
    }

    private static void ReadMove(SgfNode node, bool isRoot, int size, List<GameMove> moves)
    {
        GameMove? move = null;
        bool setup = false;
        foreach (SgfProperty property in node.Properties)
        {
            switch (property.Identifier)
            {
                case "B" or "W":
                    // FF[4]: B and W must not be mixed in one node.
                    if (move is not null)
                    {
                        throw new SgfMappingException("A node holds both B and W.");
                    }

                    Color color = property.Identifier == "B" ? Color.Black : Color.White;
                    move = new GameMove(color, ReadPoint(Single(property), size));
                    break;
                case "AB" or "AW" or "AE" or "PL" or "HA":
                    // Read by ReadStart from the root. A record is one start position plus moves: a position changed
                    // mid-game has no place in the superko history, so setup in a later node is not supported.
                    if (!isRoot)
                    {
                        throw new SgfMappingException($"{property.Identifier} is allowed only in the root node.");
                    }

                    setup = true;
                    break;
                case "GM" or "SZ" or "KM":
                    // Read from the root only: later, moves would already be mapped with other rules.
                    if (!isRoot)
                    {
                        throw new SgfMappingException($"{property.Identifier} is allowed only in the root node.");
                    }

                    break;
            }
        }

        // FF[4]: setup and move properties must not be mixed in one node.
        if (setup && move is not null)
        {
            throw new SgfMappingException("A node holds both setup and a move.");
        }

        if (move is GameMove found)
        {
            moves.Add(found);
        }
    }

    private static Point? ReadPoint(string value, int size)
    {
        // FF[4] go.html: "[tt]" is a pass only on boards up to 19x19; RuleSet allows no larger
        // board, so it is a pass on every board this mapper accepts.
        if (value is "" or "tt")
        {
            return null;
        }

        return TryParsePoint(value, size, out Point point)
            ? point
            : throw new SgfMappingException($"[{value}] is not a point on a {size}x{size} board.");
    }

    private static bool TryParsePoint(string value, int size, out Point point)
    {
        point = default;
        if (value.Length != 2 || !OnBoard(value[0], size) || !OnBoard(value[1], size))
        {
            return false;
        }

        point = new Point(value[0] - 'a', value[1] - 'a');
        return true;
    }

    private static void AddStones(List<SgfProperty> root, string identifier, PositionSnapshot setup, PointState color)
    {
        List<string> values = CompressPoints(setup, color);

        // A property needs at least one value, so a color without stones has no property.
        if (values.Count > 0)
        {
            root.Add(new SgfProperty(identifier, values));
        }
    }

    // Greedy, row-major: from the first uncovered stone as far right as possible, then down while the whole row
    // segment is stones. Linear in the board, always valid and one text per position, but not always the fewest
    // rectangles. FF[4] forbids a point twice, so the fewest would be a minimum partition (polynomial, by bipartite
    // matching; only a cover with overlaps is NP-hard): much more code to save a few bytes.
    private static List<string> CompressPoints(PositionSnapshot setup, PointState color)
    {
        var values = new List<string>();
        var covered = new HashSet<Point>();
        for (int y = 0; y < setup.Size; y++)
        {
            for (int x = 0; x < setup.Size; x++)
            {
                if (!IsOpen(x, y))
                {
                    continue;
                }

                int right = x;
                while (IsOpen(right + 1, y))
                {
                    right++;
                }

                int bottom = y;
                while (Enumerable.Range(x, right - x + 1).All(column => IsOpen(column, bottom + 1)))
                {
                    bottom++;
                }

                var first = new Point(x, y);
                var last = new Point(right, bottom);
                covered.UnionWith(Rectangle(first, last));

                // FF[4]: a 1x1 rectangle must be written as a point.
                values.Add(first == last ? FormatPoint(first) : $"{FormatPoint(first)}:{FormatPoint(last)}");
            }
        }

        return values;

        bool IsOpen(int x, int y)
        {
            var point = new Point(x, y);
            return setup.Contains(point) && setup[point] == color && !covered.Contains(point);
        }
    }

    private static string FormatPoint(Point point)
    {
        return $"{(char)('a' + point.X)}{(char)('a' + point.Y)}";
    }

    // Lowercase only: FF[4] uses uppercase letters for boards larger than 26, which RuleSet does not allow.
    private static bool OnBoard(char letter, int size)
    {
        return letter >= 'a' && letter - 'a' < size;
    }

    private static string Single(SgfProperty property)
    {
        return property.Values.Count == 1
            ? property.Values[0]
            : throw new SgfMappingException($"{property.Identifier} must have exactly one value.");
    }

    // decimal keeps its scale (7.50m prints "7.50"), so the format drops trailing zeros; zero is
    // written as "0" because a negative zero would print "-0".
    private static string FormatKomi(decimal komi)
    {
        return komi == 0 ? "0" : komi.ToString(KomiFormat, CultureInfo.InvariantCulture);
    }
}
