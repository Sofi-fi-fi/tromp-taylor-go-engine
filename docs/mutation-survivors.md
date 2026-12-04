# Accepted mutation survivors

Every mutant that Stryker.NET left Survived or NoCoverage, with the reason it is accepted.

- Stryker.NET 5.1.0, configs `tests/GoEngine.Tests/stryker-config.json` (Core) and `stryker-config.reference.json` (Reference), default mutation level (Standard).
- Core runs the fast suite. Reference runs the fast suite without namespace `GoEngine.Tests.Core`. Those tests compare the Reference with GroupTracker, so a Reference mutant that only they kill is caught by the second implementation, not by an independent oracle test. With that filter, the Reference score shows how well the contract and Reference suites test the oracle on their own.
- Core: `bash scripts/mutation.sh core` at commit `b1454e4`. Reference: `bash scripts/mutation.sh reference` at commit `60f7778` plus the namespace filter. `src/` is identical at both commits, so the lines below refer to either.
- Source: `artifacts/mutation/<core|reference>/reports/mutation-report.json` of those runs.

| Project | Score | Killed | Timeout | Survived | NoCoverage | CompileError | Ignored |
| :---- | ----: | ----: | ----: | ----: | ----: | ----: | ----: |
| GoEngine.Core | 90.82% | 175 | 3 | 18 | 0 | 6 | 54 |
| GoEngine.Reference | 94.57% | 120 | 2 | 5 | 2 | 5 | 42 |

Score = (Killed + Timeout) / (Killed + Timeout + Survived + NoCoverage). CompileError and Ignored mutants are not scored; Ignored means Stryker's "block already covered" filter dropped them. The split between Killed and Timeout varies by one or two mutants from run to run (a slow mutant times out instead of failing a test). Both count as detected, so the score does not change.

Effect of the Reference filter, measured on the unfiltered report: none of the 122 detected Reference mutants had only `GoEngine.Tests.Core` tests in `killedBy` (35 had at least one, and each of those also had a test from another suite). None had only `GoEngine.Tests.Core` tests in `coveredBy`. The filtered run (356 tests instead of 414) has the same score and the same seven Reference survivors.

## Policy

- Survivors stay in the score: nothing is excluded with `// Stryker disable` or `ignore-mutations`, so the score is not inflated.
- An entry needs one of the classes below. A survivor that fits none of them means a test is missing; the fix is a test, not a new entry.
- The list is regenerated from the JSON reports whenever the survivor set changes. A changed line number alone also means regenerating.

## Classes

- **Equivalent (hash)**: a deleted `hash.Add(...)` in `GetHashCode`. A hash that leaves out a field is still correct, because equal objects still get equal hashes. Distribution quality is not part of the contract.
- **Defensible (message)**: an exception message replaced by `""`. Tests check the exception type and, where the exception has one, `ParamName`. Messages are for people, and no Core or Reference test reads `Message`.
- **Defensible (tie-break)**: `>=` → `>` in `GroupTracker.Union`. This only changes which root wins when both chains have the same stone count. Union by size is correct with either tie-break: the swap of `_next` and the merge of liberties are symmetric.
- **Defensible (NoCoverage guard)**: the guard in `Grid.Reaches`. It is unreachable for correct callers: `ReferenceEngine` (position check) and `Grid` (stone removal) ask whether a stone reaches Empty, and scoring asks whether an empty point reaches Black or White, so no caller passes a point of the target colour. It is a guard in the oracle, not behaviour that differential tests compare.

## Survivors

| Project | File | Line | Mutator | Original | Status | Class | Reason |
| :---- | :---- | ----: | :---- | :---- | :---- | :---- | :---- |
| Core | Board.cs | 82 | Statement | `hash.Add(Size);` | Survived | Equivalent (hash) | `Board.GetHashCode`; `Equals` still compares `Size`. |
| Core | Board.cs | 85 | Statement | `hash.Add(state);` | Survived | Equivalent (hash) | `Board.GetHashCode`; `Equals` still compares every point. |
| Core | ColorExtensions.cs | 14 | String | `"Undefined color."` | Survived | Defensible (message) | `Opposite`; test checks `ArgumentOutOfRangeException`. |
| Core | ColorExtensions.cs | 26 | String | `"Undefined color."` | Survived | Defensible (message) | `ToPointState`; test checks `ArgumentOutOfRangeException`. |
| Core | GroupTracker.cs | 47 | String | `$"Point {point} is already occupied."` | Survived | Defensible (message) | `Place`; tests check `InvalidOperationException`. |
| Core | GroupTracker.cs | 92 | String | `$"Point {point} has no stone."` | Survived | Defensible (message) | `Root`; tests check `InvalidOperationException`. |
| Core | GroupTracker.cs | 173 | Equality | `_size[a] >= _size[b]` → `>` | Survived | Defensible (tie-break) | `Union`; only the root chosen on equal sizes changes. |
| Core | MoveResult.cs | 59 | String | `"Not a rejection status."` | Survived | Defensible (message) | `Rejected`; tests check type and `ParamName` `status`. |
| Core | PositionSnapshot.cs | 57 | String | `"The coloring must have size * size …"` | Survived | Defensible (message) | Constructor; tests check type and `ParamName` `coloring`. |
| Core | PositionSnapshot.cs | 72 | String | `$"Undefined point state at index {i}."` | Survived | Defensible (message) | Constructor; tests check type and `ParamName` `coloring`. |
| Core | PositionSnapshot.cs | 78 | String | `"Undefined color."` | Survived | Defensible (message) | Constructor; tests check type and `ParamName` `toMove`. |
| Core | PositionSnapshot.cs | 129 | String | `"The point is outside the board."` | Survived | Defensible (message) | Indexer; tests check type and `ParamName` `point`. |
| Core | PositionSnapshot.cs | 183 | Statement | `hash.Add(Size);` | Survived | Equivalent (hash) | `PositionSnapshot.GetHashCode`; `Equals` still compares it. |
| Core | PositionSnapshot.cs | 184 | Statement | `hash.Add(ToMove);` | Survived | Equivalent (hash) | As above. |
| Core | PositionSnapshot.cs | 185 | Statement | `hash.Add(ConsecutivePasses);` | Survived | Equivalent (hash) | As above. |
| Core | PositionSnapshot.cs | 186 | Statement | `hash.Add(BlackStonesRemoved);` | Survived | Equivalent (hash) | As above. |
| Core | PositionSnapshot.cs | 187 | Statement | `hash.Add(WhiteStonesRemoved);` | Survived | Equivalent (hash) | As above. |
| Core | PositionSnapshot.cs | 190 | Statement | `hash.Add(state);` | Survived | Equivalent (hash) | As above; `Equals` still compares the colouring. |
| Reference | Grid.cs | 63 | Statement | `throw new ArgumentException("Rule 3 defines …")` | NoCoverage | Defensible (NoCoverage guard) | `Reaches`; no caller passes a point of the target colour. |
| Reference | Grid.cs | 63 | String | `"Rule 3 defines reaching only for …"` | NoCoverage | Defensible (NoCoverage guard) | Message of the same unreachable guard. |
| Reference | ReferenceEngine.cs | 45 | String | `"The position size differs from …"` | Survived | Defensible (message) | Constructor; tests check type and `ParamName` `position`. |
| Reference | ReferenceEngine.cs | 56 | String | `$"The chain at ({p.X}, {p.Y}) has no liberties."` | Survived | Defensible (message) | Constructor; tests check type and `ParamName` `position`. |
| Reference | ReferenceEngine.cs | 84 | String | `"Undefined color."` | Survived | Defensible (message) | `Play`; tests check `ArgumentOutOfRangeException`. |
| Reference | ReferenceEngine.cs | 162 | String | `"Undefined color."` | Survived | Defensible (message) | `Pass`; tests check `ArgumentOutOfRangeException`. |
| Reference | ReferenceEngine.cs | 287 | String | `"The point is outside the board."` | Survived | Defensible (message) | `ThrowIfOutside`; tests check `ArgumentOutOfRangeException`. |

Totals: Core 18 (8 equivalent, 9 message, 1 tie-break), Reference 7 (5 message, 2 NoCoverage guard).
