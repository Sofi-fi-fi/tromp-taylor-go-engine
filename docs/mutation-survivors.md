# Accepted mutation survivors

Why each mutant that Stryker.NET leaves Survived or NoCoverage is accepted, and how the gate enforces it.

- Stryker.NET 5.1.0, configs `tests/GoEngine.Tests/stryker-config.json` (Core), `stryker-config.reference.json` (Reference) and `tests/GoEngine.Tests.Sgf/stryker-config.json` (Sgf), default mutation level (Standard).
- Sgf runs the fast suite of `tests/GoEngine.Tests.Sgf`.
- Core runs the fast suite. Reference runs the fast suite without namespace `GoEngine.Tests.Core`. Those tests compare the Reference with ChainTracker, so a Reference mutant that only they kill is caught by the second implementation, not by an independent oracle test. With that filter, the Reference score shows how well the contract and Reference suites test the oracle on their own.
- Counts below: `bash scripts/mutation.sh` from `artifacts/mutation/<core|reference|sgf>/reports/mutation-report.json`; Reference at commit `10c4c96`, Sgf at `b0cb232` with the test that killed its last survivor on top, Core at `49ef821` with the tests that killed its new survivors on top.

| Project | Score | Killed | Timeout | Survived | NoCoverage | CompileError | Ignored |
| :---- | ----: | ----: | ----: | ----: | ----: | ----: | ----: |
| GoEngine.Core | 94.52% | 584 | 20 | 34 | 1 | 90 | 186 |
| GoEngine.Reference | 94.66% | 121 | 3 | 5 | 2 | 5 | 42 |
| GoEngine.Sgf | 94.61% | 443 | 13 | 26 | 0 | 121 | 132 |

Score = (Killed + Timeout) / (Killed + Timeout + Survived + NoCoverage). CompileError and Ignored mutants are not scored; Ignored means Stryker's "block already covered" filter dropped them. The split between Killed and Timeout varies by one or two mutants from run to run (a slow mutant times out instead of failing a test). Both count as detected, so the score does not change. Under heavy machine load an accepted survivor can also time out (in the Core run above three entries did; in an earlier Core run five did, and Timeout rose from 25 to 88); the gate accepts that, see Policy.

Effect of the Reference filter, measured at `0211381` on the unfiltered report: none of the 122 detected Reference mutants had only `GoEngine.Tests.Core` tests in `killedBy` (35 had at least one, and each of those also had a test from another suite). None had only `GoEngine.Tests.Core` tests in `coveredBy`. The filtered run (356 tests instead of 414) has the same score and the same seven Reference survivors.

## Policy

- Survivors stay in the score: nothing is excluded with `// Stryker disable` comments or the `ignore-mutations`, `ignore-methods`, `mutate`, `since`, `baseline` and `mutation-level` config keys, so the score is not inflated. `scripts/mutation.sh` refuses to run if any of them appears, and the checker fails on any Ignored mutant whose reason is not Stryker's "block already covered" filter.
- The gate enforces the list: a run fails if the report has a Survived or NoCoverage mutant that the list does not accept, or if the list has an entry with no matching mutant at all. Fixing a missing test therefore also means deleting its entry.
- An entry is satisfied by a matching Survived, NoCoverage or Timeout mutant. A slow survivor can time out on a loaded machine or a slower CI runner without any test killing it, so a timeout must not fail its entry; the checker prints each one as an `info: allowlisted survivor timed out` line. A Timeout with no entry stays a detected mutant.
- An entry needs one of the classes below. A survivor that fits none of them means a test is missing; the fix is a test, not a new entry.

## Classes

- **Equivalent (hash)**: a deleted `hash.Add(...)` in `GetHashCode`. A hash that leaves out a field is still correct, because equal objects still get equal hashes. Distribution quality is not part of the contract.
- **Equivalent (unsigned shift)**: `>>` → `>>>` in `ZobristTable.SplitMix64`. The operand is a `ulong`, and on an unsigned type `>>` already shifts in zeros, so both operators compute the same value. The other mixer mutants change the keys and are killed by a known-answer test.
- **Equivalent (flood start)**: `seen[start] = true` → `false` in `BensonAnalyzer.Regions`. The start point is then visited a second time, when a neighbour pushes it, but its neighbours are all marked by then, so the region's points and borders do not change. The second visit adds 1 to the empty count and to the touch count of each chain next to the start point. A chain not next to it did not touch it before either, so it was not vital before and is not vital now. The vital sets do not change.
- **Equivalent (negative zero)**: `komi == 0 ? "0" : …` → always the format in `SgfGameMapper.FormatKomi`. On .NET 10 the custom format already writes a negative-zero decimal as `0`. The branch only protects against a runtime that would print `-0`.
- **Equivalent (repeated guard)**: `ThrowIfNull(text)` removed from `SgfParser.Parse`. Its first call is `SgfLexer.Tokenize(text)`, which throws the same `ArgumentNullException` with the same `ParamName` before anything else happens. Likewise the undefined-color `throw` removed from `MonteCarloMovePicker.Choose`: `MoveCandidates.For` calls `ToPointState`, which throws the same `ArgumentOutOfRangeException` with the same `ParamName` and message before any move is tried. The only difference is when `rules` also have another board size: that error is then reported instead. Which of two invalid arguments is reported first is not part of the contract. The size-check `throw` removed from the setup constructor of `GameRecord` is the same case: `GoGameFactory.Load` then rejects the size, and the surrounding `catch` rethrows it as an `ArgumentException` with `ParamName` `setup`, so only the message and the inner exception differ.
- **Equivalent (scan bound)**: `y < setup.Size` → `<=` and `x < setup.Size` → `<=` in `SgfGameMapper.CompressPoints`. The scan then also visits one row or column past the edge. `IsOpen` is false for every point off the board, so nothing is added there.
- **Equivalent (early return)**: the block `{ return (0, null); }` for a root without setup removed from `SgfGameMapper.ReadStart`. The code then builds the start position from the empty lists: an empty board with Black to move, which `GameRecord` stores as no setup, so the record is the same. The return only saves that work.
- **Equivalent (unused result)**: `deadStones.Count == 0 ? [] : …` → always the Benson analysis in `DeadStoneMarker.Load`. The pass-alive set is read only inside the loop over the marked points, so with none marked it is never read. The analysis cannot throw here, because a chain without liberties was refused just before. The shortcut only saves time.
- **Equivalent (NaN comparison)**: `runs[index] > 0` → `>= 0` in `MonteCarloMovePicker.Choose`. The scan then goes on over candidates that had no playout. Their win rate is 0.0 / 0 = NaN, and `NaN > x` is false for every `x`, so none of them is ever chosen. The condition only stops the scan early.
- **Equivalent (excluded value)**: `margin > 0` → `>= 0` in `MonteCarloMovePicker.Outcome`. The two differ only for a margin of 0, and that value has already returned 0.5 above.
- **Equivalent (reference shortcut)**: the `ReferenceEquals` `continue` removed from `SgfGameTree.Equals`. A tree compared with itself then goes through the value comparison, which finds it equal. The shortcut only saves time on shared subtrees.
- **Defensible (message)**: the message of an argument exception (`ArgumentException`, `ArgumentNullException`, `ArgumentOutOfRangeException`) replaced by `""`. Tests check the exception type and, where the exception has one, `ParamName`. These messages are for programmers calling the API. SGF parse and mapping errors are different: their message is what a user learns about a broken file, so `SgfParseException` and `SgfMappingException` messages are tested and never accepted here.
- **Defensible (tie-break)**: `>=` → `>` in `ChainTracker.Union`. This only changes which root wins when both chains have the same stone count. Union by stone count is correct with either tie-break: the swap of `_next` and the merge of liberties are symmetric.
- **Defensible (NoCoverage guard)**: the guard in `Grid.Reaches`. It is unreachable for correct callers: `ReferenceEngine` (position check) and `Grid` (stone removal) ask whether a stone reaches Empty, and scoring asks whether an empty point reaches Black or White, so no caller passes a point of the target colour. It is a guard in the oracle, not behaviour that differential tests compare.

## The list

The accepted survivors are listed in [tests/GoEngine.Tests/mutation-survivors.json](../tests/GoEngine.Tests/mutation-survivors.json), one entry per mutant:

```json
{"project": "GoEngine.Core", "file": "src/GoEngine.Core/PositionSnapshot.cs", "mutator": "Statement mutation", "original": "hash.Add(Size);", "replacement": ";", "class": "Equivalent (hash)"}
```

- Why JSON next to the Stryker configs: the checker parses it with System.Text.Json (no extra package), it changes in the same diff as the tests and configs that decide the survivor set, and it is the only list. This page holds only the reasons. Unknown or missing fields fail the check.
- `original` is the mutated span cut from the source by the report's location, with whitespace collapsed. It has no line number, so an edit above a survivor does not invalidate the list. Equal entries (the same message twice in one file) are matched by count.
- `class` must be one of the class names above, exactly as written in bold; the checker reads them from this file.
- `bash scripts/mutation.sh` runs `scripts/check-mutation-report.cs` after each project's run. It prints every mismatch with its current `file:line`: a survivor that is not in the list, or an entry the report no longer has. For a new survivor it also prints a ready entry with `"class": "?"`.

Today: Core 38 entries (21 Defensible (message), 8 Equivalent (hash), 3 Equivalent (unsigned shift), 1 each Equivalent (flood start), Equivalent (repeated guard), Equivalent (unused result), Equivalent (NaN comparison), Equivalent (excluded value), Defensible (tie-break)); Reference 7 (5 Defensible (message), 2 Defensible (NoCoverage guard)); Sgf 26 (11 Defensible (message), 8 Equivalent (hash), 2 Equivalent (repeated guard), 2 Equivalent (scan bound), 1 each Equivalent (negative zero), Equivalent (reference shortcut), Equivalent (early return)).
