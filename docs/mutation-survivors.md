# Accepted mutation survivors

Why each mutant that Stryker.NET leaves Survived or NoCoverage is accepted, and how the gate enforces it.

- Stryker.NET 5.1.0, configs `tests/GoEngine.Tests/stryker-config.json` (Core) and `stryker-config.reference.json` (Reference), default mutation level (Standard).
- Core runs the fast suite. Reference runs the fast suite without namespace `GoEngine.Tests.Core`. Those tests compare the Reference with ChainTracker, so a Reference mutant that only they kill is caught by the second implementation, not by an independent oracle test. With that filter, the Reference score shows how well the contract and Reference suites test the oracle on their own.
- Counts below: `bash scripts/mutation.sh` at commit `7e24ea8` (`src/` unchanged since `dcc0bd1`), from `artifacts/mutation/<core|reference>/reports/mutation-report.json`.

| Project | Score | Killed | Timeout | Survived | NoCoverage | CompileError | Ignored |
| :---- | ----: | ----: | ----: | ----: | ----: | ----: | ----: |
| GoEngine.Core | 93.94% | 423 | 11 | 26 | 2 | 37 | 127 |
| GoEngine.Reference | 94.66% | 122 | 2 | 5 | 2 | 5 | 42 |

Score = (Killed + Timeout) / (Killed + Timeout + Survived + NoCoverage). CompileError and Ignored mutants are not scored; Ignored means Stryker's "block already covered" filter dropped them. The split between Killed and Timeout varies by one or two mutants from run to run (a slow mutant times out instead of failing a test). Both count as detected, so the score does not change.

Effect of the Reference filter, measured at `0211381` on the unfiltered report: none of the 122 detected Reference mutants had only `GoEngine.Tests.Core` tests in `killedBy` (35 had at least one, and each of those also had a test from another suite). None had only `GoEngine.Tests.Core` tests in `coveredBy`. The filtered run (356 tests instead of 414) has the same score and the same seven Reference survivors.

## Policy

- Survivors stay in the score: nothing is excluded with `// Stryker disable` comments or the `ignore-mutations`, `ignore-methods`, `mutate`, `since`, `baseline` and `mutation-level` config keys, so the score is not inflated. `scripts/mutation.sh` refuses to run if any of them appears, and the checker fails on any Ignored mutant whose reason is not Stryker's "block already covered" filter.
- The gate enforces the list: a run fails if the report has a Survived or NoCoverage mutant that the list does not accept, or if the list has an entry the report no longer has. Fixing a missing test therefore also means deleting its entry.
- An entry needs one of the classes below. A survivor that fits none of them means a test is missing; the fix is a test, not a new entry.

## Classes

- **Equivalent (hash)**: a deleted `hash.Add(...)` in `GetHashCode`. A hash that leaves out a field is still correct, because equal objects still get equal hashes. Distribution quality is not part of the contract.
- **Defensible (message)**: an exception message replaced by `""`. Tests check the exception type and, where the exception has one, `ParamName`. Messages are for people, and no Core or Reference test reads `Message`.
- **Defensible (tie-break)**: `>=` → `>` in `ChainTracker.Union`. This only changes which root wins when both chains have the same stone count. Union by stone count is correct with either tie-break: the swap of `_next` and the merge of liberties are symmetric.
- **Equivalent (unobservable)**: a mutant that changes no output for any input, in the test-only `ChainTrackerChecker`. Two: the initial `roots[i] = -1` → `+1` is overwritten for every stone and never read for an empty point; and the cycle bound `steps <= count` → `<` still allows `count` steps, while a parent path without a cycle has at most `count - 1` links. Proposed in stage 5, group 13: unlike the hash class, these are not about a contract, so they get a class of their own instead of a test that cannot exist.
- **Defensible (NoCoverage guard)**: the guard in `Grid.Reaches`. It is unreachable for correct callers: `ReferenceEngine` (position check) and `Grid` (stone removal) ask whether a stone reaches Empty, and scoring asks whether an empty point reaches Black or White, so no caller passes a point of the target colour. It is a guard in the oracle, not behaviour that differential tests compare.

## The list

The accepted survivors are listed in [tests/GoEngine.Tests/mutation-survivors.json](../tests/GoEngine.Tests/mutation-survivors.json), one entry per mutant:

```json
{"project": "GoEngine.Core", "file": "src/GoEngine.Core/Board.cs", "mutator": "Statement mutation", "original": "hash.Add(Size);", "replacement": ";", "class": "Equivalent (hash)"}
```

- Why JSON next to the Stryker configs: the checker parses it with System.Text.Json (no extra package), it changes in the same diff as the tests and configs that decide the survivor set, and it is the only list. This page holds only the reasons. Unknown or missing fields fail the check.
- `original` is the mutated span cut from the source by the report's location, with whitespace collapsed. It has no line number, so an edit above a survivor does not invalidate the list. Equal entries (the same message twice in one file) are matched by count.
- `class` must be one of the class names above, exactly as written in bold; the checker reads them from this file.
- `bash scripts/mutation.sh` runs `scripts/check-mutation-report.cs` after each project's run. It prints every mismatch with its current `file:line`: a survivor that is not in the list, or an entry the report no longer has. For a new survivor it also prints a ready entry with `"class": "?"`.

Today: Core 28 entries (10 Equivalent (hash), 15 Defensible (message), 1 Defensible (tie-break), 2 Equivalent (unobservable)); Reference 7 (5 Defensible (message), 2 Defensible (NoCoverage guard)).
