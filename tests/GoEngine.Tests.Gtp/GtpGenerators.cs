using FsCheck;
using FsCheck.Fluent;

namespace GoEngine.Tests.Gtp;

internal static class GtpGenerators
{
    private static readonly string[] ValidCommands =
    [
        "protocol_version", "name", "version", "list_commands", "known_command play", "boardsize 9",
        "boardsize 19", "clear_board", "komi 6.5", "play b e5", "play w d4", "play b pass", "genmove b",
        "genmove w", "undo", "final_score", "showboard", "quit",
    ];

    // Commands that act on a finished or empty position, each with valid and invalid arguments.
    private static readonly (string Name, string[] Args)[] ScoringCommands =
    [
        ("fixed_handicap", ["2", "5", "9", "1", "10", "x"]),
        ("final_status_list", ["dead", "alive", "seki", "DEAD"]),
        ("tt-mark_dead", ["e5", "d4", "a1", "pass", "t19", "x"]),
        ("tt-unmark_dead", ["e5", "d4", "a1", "pass", "t19", "x"]),
        ("tt-clear_dead", ["", "x"]),
    ];

    private static readonly string[] Names =
    [
        "protocol_version", "name", "version", "known_command", "list_commands", "quit", "boardsize",
        "clear_board", "komi", "play", "genmove", "undo", "final_score", "showboard", "PLAY", "foo", "-", "0",
    ];

    private static readonly string[] Words =
    [
        "b", "w", "black", "WHITE", "x", "pass", "a1", "t19", "z25", "i5", "a0", "9", "19", "-1", "7.5",
        "1e400", "NaN", "play", "#", "\t", "\r", "\u0000", "\u00e9",
    ];

    // Any UTF-16 code unit except LF, which separates lines: control characters, CR, lone surrogates.
    public static Gen<string> RawLine =>
        from length in Gen.Choose(0, 20)
        from chars in Gen.Choose(0, 0xFFFF).Where(c => c != '\n').Select(c => (char)c).ArrayOf(length)
        select new string(chars);

    public static Gen<string> RandomCommand =>
        from name in Gen.Elements(Names)
        from count in Gen.Choose(0, 3)
        from args in Gen.Elements(Words).ArrayOf(count)
        select string.Join(' ', args.Prepend(name));

    public static Gen<string> ScoringCommand =>
        from command in Gen.Elements(ScoringCommands)
        from argument in Gen.Elements(command.Args)
        select argument.Length == 0 ? command.Name : command.Name + " " + argument;

    public static Gen<string> Line =>
        from body in Gen.Frequency(
            (2, RawLine),
            (3, RandomCommand),
            (3, Gen.Elements(ValidCommands)),
            (1, ScoringCommand))
        from id in Gen.Frequency((1, Gen.Choose(0, 1000).Select(n => n + " ")), (2, Gen.Constant("")))
        from comment in Gen.Frequency((1, Gen.Elements("# note", "#", " # play b a1")), (4, Gen.Constant("")))
        select id + body + comment;

    public static Gen<string[]> Session =>
        from count in Gen.Choose(0, 30)
        from lines in Line.ArrayOf(count)
        select lines;
}
