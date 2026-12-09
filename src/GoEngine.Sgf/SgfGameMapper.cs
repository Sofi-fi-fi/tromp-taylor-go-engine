using System.Globalization;
using GoEngine.Core;

namespace GoEngine.Sgf;

/// <summary>Converts between an SGF game tree (FF[4], Go) and a <see cref="GameRecord"/>.</summary>
/// <remarks>
/// Coordinates: the first letter is the column (<c>a</c> = left, X = 0), the second the row
/// (<c>a</c> = top, Y = 0). <see cref="Point"/> also puts <c>(0, 0)</c> at the top left, so no row is flipped.
/// </remarks>
public static class SgfGameMapper
{
    // FF[4] go.html: SZ defaults to 19 for Go.
    private const int DefaultSize = 19;

    // 28 optional digits: the largest decimal scale, so no digit is lost and no trailing zero is written.
    private const string KomiFormat = "0.############################";

    /// <summary>Reads the main line: the first variation at every branch.</summary>
    /// <param name="tree">A Go game tree with a square board and no setup or handicap.</param>
    /// <param name="allowSuicide">The <see cref="RuleSet.AllowSuicide"/> of the record; SGF has no property for it.</param>
    /// <exception cref="SgfMappingException">The tree describes a game that is not supported.</exception>
    public static GameRecord ToRecord(SgfGameTree tree, bool allowSuicide = false)
    {
        ArgumentNullException.ThrowIfNull(tree);

        RuleSet rules = ReadRules(tree.Sequence[0], allowSuicide);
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
                return new GameRecord(rules, moves);
            }

            current = current.Variations[0];
        }
    }

    /// <summary>Writes the record as one sequence: a root node with <c>FF</c>, <c>GM</c>, <c>SZ</c>, <c>KM</c>, then one node per move.</summary>
    public static SgfGameTree ToTree(GameRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        var nodes = new List<SgfNode>(record.Moves.Count + 1)
        {
            new(
                new SgfProperty("FF", "4"),
                new SgfProperty("GM", "1"),
                new SgfProperty("SZ", record.Rules.Size.ToString(CultureInfo.InvariantCulture)),
                new SgfProperty("KM", FormatKomi(record.Rules.Komi))),
        };
        foreach (GameMove move in record.Moves)
        {
            string identifier = move.Color == Color.Black ? "B" : "W";
            // FF[4] go.html: "[]" is the pass; "[tt]" is the older form, read but not written.
            string value = move.Point is Point point ? $"{(char)('a' + point.X)}{(char)('a' + point.Y)}" : "";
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

    private static void ReadMove(SgfNode node, bool isRoot, int size, List<GameMove> moves)
    {
        GameMove? move = null;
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
                case "AB" or "AW" or "AE" or "HA" or "PL":
                    // Setup positions and handicap are not supported yet.
                    throw new SgfMappingException($"{property.Identifier} (setup or handicap) is not supported.");
                case "GM" or "SZ" or "KM":
                    // Read from the root only: later, moves would already be mapped with other rules.
                    if (!isRoot)
                    {
                        throw new SgfMappingException($"{property.Identifier} is allowed only in the root node.");
                    }

                    break;
            }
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

        if (value.Length != 2 || !OnBoard(value[0], size) || !OnBoard(value[1], size))
        {
            throw new SgfMappingException($"[{value}] is not a point on a {size}x{size} board.");
        }

        return new Point(value[0] - 'a', value[1] - 'a');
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
