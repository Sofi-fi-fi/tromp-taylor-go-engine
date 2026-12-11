using System.Text;
using GoEngine.Core;
using GoEngine.Reference;
using GoEngine.Sgf;
using Xunit;

namespace GoEngine.Tests.Sgf.Corpus;

// Design §7: games made outside the project (Corpus/SOURCE.md), read, written back and replayed.
// The replay compares Core with the Reference. It lives in the SGF test project, which the Reference
// mutation run (stryker-config.reference.json, tests/GoEngine.Tests only) does not use, so it never
// counts as an independent check of the Reference.
public class CorpusReplayTests
{
    // Invalid UTF-8 throws instead of turning into U+FFFD, so a broken file cannot pass unnoticed.
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    // Where each value comes from is listed per file in Corpus/SOURCE.md; none is taken from the mapper.
    // null: Brouwer's index gives no value for that file, so it is not checked.
    private static readonly Dictionary<string, Expected> Games = new()
    {
        ["13x13_2014_1.sgf"] = new(13, null, null, "B[jd]", "B[fe]"),
        ["13x13_2016_1.sgf"] = new(13, null, null, "B[kd]", "B[bm]"),
        ["15x15_Otake-vs-Rin.sgf"] = new(15, null, null, "B[ld]", "W[id]"),
        ["17x17_tianyi_1.sgf"] = new(17, null, 170, "B[ei]", "W[hq]"),
        ["9x9_Go_Seigen_1968-08.sgf"] = new(9, null, null, "B[de]", "W[id]"),
        ["9x9_Go_Seigen_1968-09.sgf"] = new(9, null, null, "B[ee]", "B[ih]"),
        ["9x9_Misc_500-dan-celebration.sgf"] = new(9, null, null, "B[de]", "W[ei]"),
        ["9x9_Misc_50th-anniv-NihonKiin.sgf"] = new(9, null, null, "B[ef]", "W[bh]"),
        ["9x9_Misc_IgoFestival2008_6.sgf"] = new(9, null, null, "B[fd]", "B[dd]"),
        ["9x9_Misc_Iyama-6crown_1.sgf"] = new(9, null, 62, "B[fd]", "W[ie]"),
        ["9x9_NHK_NewYear1990_1.sgf"] = new(9, null, null, "B[ee]", "W[gh]"),
        ["9x9_NHK_NewYear2002_1.sgf"] = new(9, null, null, "B[fd]", "B[ae]"),
        ["9x9_ProPairgo_pg2003-d-1.sgf"] = new(9, null, null, "B[fe]", "B[ba]"),
        ["9x9_ProPairgo_pg2004-d-1.sgf"] = new(9, null, null, "B[fe]", "W[aa]"),
        ["AlphaGo_FanHui_1.sgf"] = new(19, null, 272, "B[pd]", "W[bb]"),
        ["AlphaGo_selfplay_2c.sgf"] = new(19, null, 172, "B[dp]", "W[il]"),
        ["AlphaGo_selfplay_3c.sgf"] = new(19, null, 202, "B[pd]", "W[ea]"),
        ["Chunlan_15_F3.sgf"] = new(19, null, null, "B[qd]", "B[ej]"),
        ["Dosaku_022.sgf"] = new(19, 0, 185, "B[cp]", "B[mr]"),
        ["Fujitsu_01_15.sgf"] = new(19, null, null, "B[pd]", "B[rh]"),
        ["Gosei_Gos-2026-5.sgf"] = new(19, null, null, "B[pd]", "W[ei]"),
        ["Honinbo_Hon-1941-1.sgf"] = new(19, null, null, "B[pd]", "B[lc]"),
        ["Honinbo_Hon-1985-1.sgf"] = new(19, null, null, "B[pd]", "B[ah]"),
        ["Honinbo_Hon-2026-5.sgf"] = new(19, null, null, "B[qd]", "W[qn]"),
        ["Ibero_01_15.sgf"] = new(19, null, null, "B[qd]", "W[ak]"),
        ["Ing_01_01.sgf"] = new(19, null, null, "B[qd]", "B[nc]"),
        ["Judan_Jud-1962-1.sgf"] = new(19, null, null, "B[qd]", "B[ii]"),
        ["Kisei_Kis-2026-7.sgf"] = new(19, null, null, "B[pd]", "B[bc]"),
        ["LG_31_F3.sgf"] = new(19, null, null, "B[qd]", "B[pc]"),
        ["Meijin_Mei-1976-1.sgf"] = new(19, null, null, "B[pd]", "B[ri]"),
        ["Meijin_Mei-2026-7.sgf"] = new(19, null, null, "B[qd]", "W[qs]"),
        ["NHK_01_F.sgf"] = new(19, null, null, "B[pd]", "W[oa]"),
        ["NHK_30_F.sgf"] = new(19, null, null, "B[qd]", "B[qj]"),
        ["Oza_Oza-1953-1.sgf"] = new(19, null, null, "B[pd]", "W[la]"),
        ["Samsung_01_F1.sgf"] = new(19, null, null, "B[pd]", "W[on]"),
        ["Shusai_Shusai-066.sgf"] = new(19, 0, 45, "B[cp]", "B[bn]"),
        ["Shusaku_004.sgf"] = new(19, 3, 202, "W[fq]", "B[da]"),
        ["Shusaku_007.sgf"] = new(19, 2, 194, "W[cn]", "B[if]"),
        ["Shusaku_126.sgf"] = new(19, 0, 325, "B[qd]", "B[sr]"),
        ["Tengen_Ten-1975-1.sgf"] = new(19, null, null, "B[qd]", "B[fi]"),
    };

    private static string Folder => Path.Combine(AppContext.BaseDirectory, "Corpus");

    public static TheoryData<string> Files => new(FileNames);

    private static string[] FileNames => [.. Directory.GetFiles(Folder, "*.sgf").Select(path => Path.GetFileName(path)).Order()];

    [Theory]
    [MemberData(nameof(Files))]
    public void Parse_OfWrite_ReturnsTheSameCollection(string file)
    {
        SgfCollection collection = Read(file);

        Assert.Equal(collection, SgfParser.Parse(SgfWriter.Write(collection)));
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void MainLine_IsTheExpectedGame(string file)
    {
        Expected expected = Games[file];
        GameRecord record = MainLine(file);
        var actual = new Expected(
            record.Rules.Size,
            expected.Handicap is null ? null : record.Handicap,
            expected.Moves is null ? null : record.Moves.Count,
            Sgf(record.Moves[0]),
            Sgf(record.Moves[^1]));

        Assert.Equal(expected, actual);
    }

    // RE[] is not compared: these games end by resignation or Japanese counting, not by our area score.
    [Theory]
    [MemberData(nameof(Files))]
    public void MainLine_PlaysEveryMoveAlikeOnCoreAndReference(string file)
    {
        GameRecord record = MainLine(file);
        IGoEngine core = record.CreateEngine(new GoGameFactory());
        IGoEngine reference = record.CreateEngine(new ReferenceEngineFactory());

        Assert.Equal(reference.Snapshot(), core.Snapshot());
        for (int i = 0; i < record.Moves.Count; i++)
        {
            GameMove move = record.Moves[i];
            MoveResult expected = Play(reference, move);
            MoveResult actual = Play(core, move);

            Assert.True(expected == actual, $"Move {i + 1} {move}: Reference {expected}, Core {actual}.");
            Assert.True(actual.IsOk, $"Move {i + 1} {move}: {actual.Status}.");
            Assert.True(reference.Snapshot().Equals(core.Snapshot()), $"Positions differ after move {i + 1} {move}.");
        }

        Assert.Equal(reference.Score(), core.Score());
    }

    [Fact]
    public void Corpus_HasExpectedValuesForEveryFileAndA9x9AndA19x19Game()
    {
        Assert.NotEmpty(FileNames);
        Assert.Equal(Games.Keys.Order(), FileNames);
        Assert.Contains(Games.Values, game => game.Size == 9);
        Assert.Contains(Games.Values, game => game.Size == 19);
    }

    private static SgfCollection Read(string file)
    {
        return SgfParser.Parse(File.ReadAllText(Path.Combine(Folder, file), StrictUtf8));
    }

    private static GameRecord MainLine(string file)
    {
        return SgfGameMapper.ToRecord(Read(file).GameTrees[0]);
    }

    private static MoveResult Play(IGoEngine engine, GameMove move)
    {
        return move.Point is Point point ? engine.Play(point, move.Color) : engine.Pass(move.Color);
    }

    // The move as the file writes it, e.g. "B[pd]"; no corpus game has a pass.
    private static string Sgf(GameMove move)
    {
        string point = move.Point is Point p ? $"{(char)('a' + p.X)}{(char)('a' + p.Y)}" : "";
        return $"{(move.Color == Color.Black ? "B" : "W")}[{point}]";
    }

    // Handicap and Moves are null where no source outside the code gives them.
    private sealed record Expected(int Size, int? Handicap, int? Moves, string FirstMove, string LastMove);
}
