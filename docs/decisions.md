# Design decisions

Decisions made while implementing the move engine. Each one refines a section of the approved
design document, [design.md](design.md) (English translation: [design.en.md](design.en.md)), which stays
unchanged. Where they differ, the design document states what is required and this file states how it is
implemented.

## Contents

1. [Move journal and place-and-rollback](#1-move-journal-and-place-and-rollback)
2. [Liberty sets journaled point by point](#2-liberty-sets-journaled-point-by-point)
3. [IGoEngineFactory and load conditions](#3-igoenginefactory-and-load-conditions)
4. ["Removed stones" vs "captured"](#4-removed-stones-vs-captured)
5. [ChainTracker naming: Tromp's string = chain](#5-chaintracker-naming-tromps-string--chain)
6. [Read-only BoardView and checked IndexOf](#6-read-only-boardview-and-checked-indexof)
7. [Review of the move engine: oracle placement, rollback point, loads, visibility](#7-review-of-the-move-engine-oracle-placement-rollback-point-loads-visibility)
8. [Positional superko](#8-positional-superko)
9. [Area scoring](#9-area-scoring)
10. [SGF layer](#10-sgf-layer)
11. [Benson's algorithm](#11-bensons-algorithm)
12. [Dead stone marking](#12-dead-stone-marking)
13. [Fixed handicap](#13-fixed-handicap)
14. [GTP adapter](#14-gtp-adapter)
15. [Performance tests](#15-performance-tests)

## 1. Move journal and place-and-rollback

**Refines:** design.md §4 "Architecture", Key principles ("Undo is implemented with a per-move change
journal") and Main Core types (GroupTracker, MoveResolver, GameState).

**Decision.**
- `MoveJournal` (internal) records every write to the engine state before it happens: where it goes and
  the old value.
  - The `ChainTracker` writes: board point, parent, stone count, next, the liberty-set slot, and each
    single liberty added or removed.
  - The `GameState` writes: turn, pass count, removed-stone counters.
- No other code assigns those arrays.
- `Mark()` returns the journal length. `RollbackTo(mark)` undoes the entries newest first and truncates
  the journal. A negative mark, or one past the end, throws `ArgumentOutOfRangeException`.
- Play uses place-and-rollback:
  1. `GoGame.Play` takes a mark; `MoveResolver` places the stone.
  2. It removes opponent chains without liberties for real.
  3. It judges the own chain on the resulting board.
  4. On a rejected move (Suicide or Superko) `GoGame.Play` rolls back to the mark (see §7).
- `GoGame.Undo` pops the mark of the last accepted call and rolls back to it.

**Why.**
- The alternative, predict-then-apply, would need the capture rule twice: once to predict and once to
  apply. With place-and-rollback the capture rule is coded once.
- A rejection runs the same code as Undo, so testing one also tests the other.
- Rollback costs O(number of changes), not O(N²) for a stored snapshot.
- Because the journal is the only way to write, a forgotten write cannot hide: a property test rolls
  back to every mark and compares the full captured tracker state.

## 2. Liberty sets journaled point by point

**Refines:** design.md §4 "Architecture", Main Core types (GroupTracker: incremental liberty tracking;
"undo rolls them back in reverse order").

**Decision.** A liberty set is never replaced or merged as a whole. When chains merge, the smaller root's
liberties are added to the larger root's set one point at a time with `MoveJournal.Add`, which records an
entry only when the point was actually missing (`UnionWith` is not used). Removing a liberty records only an
effective removal. Detaching the smaller root's set is a separate slot write.

**Why.** Each journal entry is then exactly one real change, so rollback is a reverse replay with no
knowledge of chain shape: no chain walk is needed to undo a merge, and the journal grows with the number of
changed liberties, not with chain size. A chain walk would have to recompute which liberties belonged to
which chain before the merge, which is the kind of logic the journal exists to avoid.

## 3. IGoEngineFactory and load conditions

**Refines:**
- design.md §4 "Architecture": Key principles ("Single contract"), and Solution structure (GoEngine.Reference
  "has public loading of an arbitrary position").
- design.md §6 "Testing strategy": Exhaustive testing on small boards ("each colouring is loaded into both
  engines as the first superko history entry").

**Decision.** `IGoEngineFactory` is public in GoEngine.Core, next to `IGoEngine`, with
`NewGame(RuleSet rules)` and `Load(RuleSet rules, PositionSnapshot position)`.
- **Implementations:** `GoGameFactory` (Core) and `ReferenceEngineFactory` (Reference). `GoGameFactory` and
  `GoGame` were internal while Core lacked superko and scoring, because a public factory must not hand out an
  engine that breaks the `IGoEngine` contract; they became public with area scoring (§9.5).
- **Load conditions:**
  - A null argument throws `ArgumentNullException`.
  - A position whose size differs from the rule set throws `ArgumentException`.
  - A position with a chain without liberties throws `ArgumentException`.
  - The loaded colouring is the first superko history entry.
  - `Undo` stops at the loaded state and returns `false`.
  - A position with `PositionSnapshot.PassesToEndGame` consecutive passes is a finished game.

**Why.**
- One factory with the same conditions lets every contract suite be an abstract class over `Factory`, with
  a one-line subclass per engine.
- Differential and exhaustive tests can start either engine from any position.
- A chain without liberties cannot arise in a game, so such a position is a caller error, not a game state.
- Stating the conditions once, on the interface, keeps the two engines from drifting apart.

## 4. "Removed stones" vs "captured"

**Refines:** design.md §2 "Domain", Terms (Capture, Suicide), and the counters named in §5 (Undo
invariant), §6 (exhaustive comparison) and §7 (differential comparison).

**Decision.** Two terms, used consistently in code, tests and documents:

- **Removed stones**: stones taken off the board after a move, by capture or by an allowed suicide. The
  snapshot counters `BlackStonesRemoved` and `WhiteStonesRemoved` count removed stones of their own colour.
- **Captured**: opponent stones only (`MoveResult.Captured`). Own stones removed by an allowed suicide are
  `MoveResult.SelfCaptured`, never "captured".

After `Play(color)`, the opponent's removed counter grows by `Captured` and the mover's by `SelfCaptured`.

**Why.**
- With suicide allowed, a counter called "captures" would hide the mover's own stones, so
  "stones on board = placed − removed" would no longer follow from the names.
- Two distinct words make the counter checks (MV2, MV8) unambiguous.

## 5. ChainTracker naming: Tromp's string = chain

**Refines:** design.md §2 "Domain", Terms (Chain (group)), and §4 "Architecture", Main Core types
(GroupTracker).

**Decision.**
- **Chain:** the type named GroupTracker in the design document is `ChainTracker`. What the Tromp-Taylor
  rules call a "string" is a "chain" everywhere in the project; the `ChainTracker` class comment says so
  once.
- **Index:** an `int` that means a board index is named `index`, not `point`.
- **Stone count:** the union-find size array is `_stoneCount` ("union by stone count").
- **Colour:** identifiers use `Color`, `color` and `coloring`, as the public API does.

**Why.**
- "Group" collides with general programming vocabulary, while "chain" is the term in design.md §2.
- One word for one concept avoids readers wondering whether a "group" and a "chain" differ.
- The `index` name separates a board index from a `Point`.
- `_stoneCount` says what is compared when two chains merge.

## 6. Read-only BoardView and checked IndexOf

**Refines:** design.md §4 "Architecture", Main Core types (Board: "array of points, size, neighbours").

**Decision.**
- **BoardView:** `ChainTracker.Board` returns `BoardView`, a `readonly struct` exposing only `Size`,
  `PointCount`, the getter, `IndexOf`, `PointAt`, `Contains` and `Neighbours`. Writing to the tracker's
  board outside `ChainTracker` does not compile.
- **Checked index:** `Board.IndexOf` throws `ArgumentOutOfRangeException` for a point off the board.
  `Board.Contains(Point)` is the check callers use first; `MoveResolver` uses it to return `OutOfBounds`.
- **Shared layout:** one internal row-major helper (`RowMajor.Index`) is used by `Board` and
  `PositionSnapshot`.

**Why.**
- **Why a struct:** an interface could be cast back to `Board` and written to directly. That write would
  bypass the journal and the chain bookkeeping. A struct cannot be cast back.
- **Why checked:** an unchecked row-major index maps some off-board points onto other points; for example
  (size, 0) becomes (0, 1). A wrong point would then silently read or write another point instead of
  failing.
- **Why one helper:** the board and the snapshot cannot disagree on the layout.

## 7. Review of the move engine: oracle placement, rollback point, loads, visibility

**Refines:** design.md §4 "Architecture" (Main Core types: MoveResolver, GoGame) and §6 "Testing strategy"
(the Reference as a test oracle; coverage and mutation targets for the core).

**Decision.**
- **Checker in the tests:** `ChainTrackerChecker` lives in `tests/GoEngine.Tests/Core/Chains/`. Only
  `ChainTrackerState` and `ChainTracker.CaptureState()` stay in Core, because they must read the tracker's
  private arrays.
- **One rollback point:** `GoGame.Play` takes the mark before `MoveResolver.Play` and rolls back to it on
  every rejected result. `MoveResolver` takes no mark and never rolls back.
- **Loads outside the journal:** a load places its stones with `ChainTracker.Place` and then clears the
  journal (`MoveJournal.Clear`), so the journal is empty right after a load.
- **Core internal until the contract is complete:** `GoGame` and `GoGameFactory` were internal until area
  scoring completed the contract (see §3 and §9.5).

**Why.**
- **Checker:** it is a test oracle, like the Reference. Kept in `src/`, it counted towards Core lines,
  coverage and mutation score, and its unobservable mutants needed a survivor class of their own.
- **Rollback point:** a later rejection branch (positional superko, see §8) cannot forget to roll back,
  because rolling back is not its job.
- **Loads:** `Place` is the one code path that keeps the union-find and liberty sets consistent, so loading
  reuses it instead of a second, unjournaled copy. Undo never goes back past the loaded position, so the
  load entries would only hold memory for the whole game.
- **Visibility:** a public factory must not hand out an engine that breaks the `IGoEngine` contract.

## 8. Positional superko

**Refines:** design.md §3 "Rule decisions" (Hashing: Zobrist, 64 bits; Ko: positional superko; Pass; Move
check order), §4 "Architecture" (Key principles: full determinism; Main Core types: ZobristTable /
PositionHash, SuperkoHistory) and §6 "Testing strategy" (Techniques by component: Superko; Performance tests:
superko in a long game).

### 8.1 Hash, then confirm by coloring

**Decision.** `SuperkoHistory` maps each 64-bit Zobrist hash to the colorings seen with it (copies). A
repetition is a hash match **and** an equal coloring. Memory: about one byte per point per position kept.

**Why.**
- Design.md says collisions "are controlled by differential testing against the oracle". That cannot hold:
  with M positions in a game there are about M²/2 pairs, each colliding with probability 2⁻⁶⁴, so a game
  collides with probability about M²/2⁶⁵. For 400 positions that is about 4·10⁻¹⁵. No test run will ever
  meet a collision, so no test could show how one is handled.
- The cost of a collision is a legal move rejected as Superko, a wrong answer in a game. Confirming by
  coloring removes that case completely for one byte per point per position, and a lookup still compares
  only the colorings with an equal hash (usually none or one).
- Confirmation makes collisions testable: tests use key tables with 1-2-bit keys (§8.2), where different
  colorings share a hash on almost every move, and every decision must still match the Reference.

### 8.2 Keys as a parameter, fixed seed

**Decision.** `ZobristTable` takes its keys as a constructor parameter (one key per point and color, for the
19×19 board; a smaller board uses the first Size² points). Production uses one shared immutable table,
`ZobristTable.Default`, built by SplitMix64 from the fixed seed `20261209`. The Empty state has key 0.

**Why.**
- **Parameter:** tests pass 1-bit and 2-bit tables, so hash collisions happen in the tests (§8.1).
- **Fixed seed:** design.md §4 requires full determinism. With a fixed seed every run, and every failure,
  sees the same keys and hashes. The value itself is arbitrary, because SplitMix64 spreads any seed well.
- **SplitMix64 instead of `System.Random`:** its output for a seed is fixed by the algorithm, not by a
  runtime version. Its keys within one table are all distinct.
- **Empty = 0:** every point write changes the hash by `Key(old) ^ Key(new)`, the same formula for a
  placement and a removal.

### 8.3 Incremental hash in the journal

**Decision.** The hash is part of the `ChainTracker` state. `ChainTracker.SetPoint` is the only board write;
it writes the point and XORs the hash with the keys of the old and the new state, both through the
`MoveJournal` (a 64-bit `Set` helper). Rollback and Undo therefore restore the hash with the coloring. A
loaded position is not hashed separately: the empty board's hash is 0 and the load places its stones
through `SetPoint`, so the loaded hash equals the hash from scratch, which a test checks.

**Why.**
- One write path means a placement or removal cannot change the coloring without the hash.
- Journaling the hash like every other write keeps rejection and Undo one operation (§1).
- A separate recomputation after the load would never change the value, so a mutant deleting it would
  survive; the test of the loaded hash checks the same fact without dead code.

### 8.4 History entries: start and accepted plays only, not passes

**Decision.** The starting position, empty or loaded, is the first history entry, added before the load's
journal is cleared, so Undo never removes it. Only an accepted Play adds an entry, through the journal, so a
rejected move and Undo remove exactly the entry they added. A Pass adds nothing. Superko is checked in
`GoGame.Play` after `MoveResolver`, on the coloring after both removals, and a repetition is rolled back at
the single rollback point (§7). The order stays GameOver → OutOfBounds → Occupied → Suicide → Superko.

**Why.**
- A Pass does not change the coloring, and the current coloring is already in the history (the start or the
  last accepted Play), so recording it would only add duplicates.
- Undo after a collision must keep an earlier coloring with the same hash; removing "every entry with this
  hash" would forget it, so the journal undoes one append, not a hash.

### 8.5 Comparisons counter

**Decision.** `SuperkoHistory.Comparisons` counts colorings compared (internal, for tests). A test checks
that one lookup compares 0 colorings on a miss and 1 on a hit, with 100 and with 1000 earlier entries.

**Why.** Design.md §6 requires that move time does not grow with game length (bug-lab 18: a history that
compares the new position with every earlier one). Counting work catches that defect deterministically; a
timing test would be noisy and could not run in the fast suite or under mutation testing.

### 8.6 Single-stone suicide is Superko

**Decision.** With AllowSuicide=true a single-stone suicide removes the stone again and recreates the
coloring before the move, which is in the history, so it is `Superko`. Therefore an accepted Play never has
`SelfCaptured == 1`; the `MoveResult` remarks say so, and an engine-agnostic property checks it on both
engines.

**Why.** It follows from the check order in design.md §3 (Suicide before Superko applies only when suicide
is forbidden) and the positional definition. Stating it lets a test catch an engine that skips the superko
check for self-capturing moves.

## 9. Area scoring

**Refines:** design.md §2 "Domain" (Terms: Area scoring, Reach), §3 "Rule decisions" (Scoring; Dead
stones), §4 "Architecture" (Key principles: Single contract; Main Core types: AreaScorer) and §6 "Testing
strategy" (Bug-lab row 19; Performance tests: scoring).

### 9.1 One pass over empty regions

**Decision.** `AreaScorer` (internal) reads the board through `BoardView` and makes one pass over the
points. A stone counts for its color. An empty point not yet visited starts a flood fill (4-neighbours) of
its whole empty region, which records the colors the region borders: only Black → Black's, only White →
White's, both or neither → neutral. The fill uses an explicit stack, and the visited flags and stack are
arrays reused by every call.

**Why.**
- All points of one empty region reach exactly the same colors, so judging the region once gives the same
  result as judging each point, and visits each empty point once: O(N²) per score.
- The Reference judges every empty point by its own reach search (rule 3's wording). That is O(N⁴) on an
  open board and is the defect of bug-lab row 19; it stays in the Reference on purpose, because an oracle
  should share no region bookkeeping with Core.
- An explicit stack: a 19×19 region can be 361 points deep. Reused arrays: scoring allocates nothing.

### 9.2 Visit counter

**Decision.** `AreaScorer.Visits` (internal) counts the empty points visited by the latest `Score`. A test
checks that it equals the number of empty points on 3×3, 9×9 and 19×19 boards filled stone by stone from
empty to one point short of full.

**Why.** Design.md §6 requires scoring that scales with the board (bug-lab row 19). As with the superko
comparisons counter (§8.5), counting work catches a per-point search deterministically, in the fast suite
and under mutation testing; a timing test would be noisy. The timing criterion t(19)/t(9) ≤ 6 stays with
the performance tests.

### 9.3 Dead stones count as stones

**Decision.** Every stone on the board counts for its color as it stands; nothing is removed before
scoring.

**Why.** Tromp-Taylor rule 9 counts the stones on the board, and design.md §3 ("Dead stones") treats every
stone as alive. Dead-stone marking is separate work (design.md §1, nice to have): it will remove the marked
chains before scoring, so `AreaScorer` will not need to change.

### 9.4 Score changes nothing

**Decision.** `Score()` reads the board and writes only the scorer's own scratch arrays, which are not game
state and are not journaled: snapshot, hash, superko history and journal length are the same before and
after (an internal test checks all four). That `Score()` may be called before the game is over was decided
with the contract: see `IGoEngine.Score` in [IGoEngine.cs](../src/GoEngine.Core/IGoEngine.cs) and the
contract test `ScoreContractTests.Score_AnyTime_ChangesNothing`.

**Why.** A journaled write during scoring would be undone by the next `Undo` together with the last move, and
the next `Play` or `Undo` would then roll back a wrong amount.

### 9.5 Engine public only now

**Decision.** `GoGame` and `GoGameFactory` are public now that `Score()` works. Their members document
nothing of their own (`inheritdoc`): the rules are stated once, on `IGoEngine` and `IGoEngineFactory`. The
constructors (including the one taking a `ZobristTable` for tests) and the accessors of the hidden state
stay internal.

**Why.**
- Until scoring, a public `GoGame` would have thrown `NotImplementedException` from a contract member, which
  breaks the single contract of design.md §4 (§3, §7).
- Constructors: the factory is the one public way in, so callers depend on `IGoEngineFactory` only.
- Accessors: journal, tracker, state and history are mutable; a public caller could change the game behind
  its rules.

### 9.6 Metamorphic tests

**Decision.** Board symmetries and the color swap (design.md §5) are engine-agnostic properties, run for
Core and for the Reference. The Reference's run under the 8 symmetries is tagged `Heavy`.

**Why.** A metamorphic property needs no second engine, so it also catches a bug that both engines share,
which a differential test cannot. The Reference run scores both games after every step with its per-point
search (§9.1) under all 8 symmetries, about 40 s, so it stays out of the fast suite that runs under mutation
testing; the Core run stays in it.

## 10. SGF layer

**Refines:** design.md §1 "Project scope" (MVP: SGF parser and serializer; Out of scope: rectangular boards),
§2 "Domain", §3 "Rule decisions" (Game format: SGF `FF[4]`, square boards only), §4 "Architecture"
(Solution structure: GoEngine.Sgf), §5 "Invariants and properties" and §6 "Testing strategy" (Bug-lab rows
5 and 20; coverage target). SGF1–SGF4 below are the four SGF rows of the §5 table, in order: round-trip,
only `SgfParseException` on any input, escaping and nesting, replay equals manual play.

The lexer, parser, writer and game mapping were built in parallel with the move engine and merged without an
entry here; this section records their decisions as the code implements them.

### 10.1 Parse errors and positions

**Decision.**
- `SgfParseException` carries `Offset` (0-based, in UTF-16 code units, as `string` indexes), `Line` and
  `Column` (1-based, as editors show them). [§4 GoEngine.Sgf; §5 SGF2]
- Each error is reported where the user has to look [§4; §5 SGF2]:
  - an unclosed value or game tree → the innermost opening `[` or `(`;
  - an empty collection → the end of input;
  - a property without a value → its identifier;
  - a property twice in one node → its second occurrence;
  - a token out of place → that token.
- `\r\n`, `\n\r`, `\r` and `\n` each count as one line break, inside values and soft line breaks included.
  [§4; §5 SGF3]

**Why.**
- An offset alone is useless to a person; a line and column alone are ambiguous in a file with mixed line
  breaks. Both are cheap, since the cursor tracks them anyway.
- The end of input is the wrong place for a missing `]` or `)`: the user must find the opening bracket, which
  can be thousands of lines earlier.
- `\r\n` and `\n\r` are the forms FF[4] lists for soft line breaks; counting them as one break keeps line
  numbers in step with what the soft line break rule removes.

### 10.2 Lexer

**Decision.**
- A lowercase letter outside a value is a parse error, so lowercase letters in identifiers (FF[3], e.g.
  `White[...]`) are not supported. [§4] (The code rejects any lowercase letter between tokens, not only one
  inside an identifier; in FF[4] there is no other place a lowercase letter could be.)
- Whitespace between tokens is whatever `char.IsWhiteSpace` accepts. [§4]
- Values are stored unescaped: `\` takes the next character literally, `\` before a line break removes both,
  other line breaks are kept as-is. `\:` and a compose `:` therefore become the same character, and compose
  values are not split in the tree layer. [§5 SGF3]

**Why.**
- FF[4] identifiers are uppercase only; accepting FF[3] lowercase would need a second identifier rule for
  files the project does not use. Failing loudly is better than guessing.
- FF[4] describes whitespace as "space, tab, carriage return, line feed, vertical tab and so on":
  `char.IsWhiteSpace` covers that list without enumerating it.
- Unescaped values are what every consumer wants (B/W points, SZ, KM). Splitting compose values needs the
  property type; no supported property is a compose, so splitting is left to the code that will need it.

### 10.3 No recursion on nesting depth

**Decision.** The lexer, the parser, the writer, tree equality and hash code, and the main-line walk of the
mapper use loops and explicit stacks, never recursion on nesting depth. Tests parse, compare and write
100 000-deep nesting. [§5 SGF2]

**Why.** A `StackOverflowException` cannot be caught: it kills the process. SGF2 requires that any input ends
in a result or `SgfParseException`, and a file of nested `(` is the cheapest input that would break it.

### 10.4 Tree types

**Decision.** `SgfCollection`, `SgfGameTree`, `SgfNode` and `SgfProperty` are immutable (private copies behind
read-only wrappers) and compared by value. Their constructors enforce the FF[4] grammar: at least one game
tree, at least one node per tree, distinct identifiers per node, identifiers of letters `A`–`Z`, at least
one value, no nulls. The tree hash mixes in the sequence and variation counts. [§5 SGF1]

**Why.**
- Validating in the constructors means any tree that can be built can be written and read back equal, so
  the round-trip property (SGF1) holds for generated trees, not only for parsed ones.
- Value equality is what the round-trip compares.
- Without the counts, one node followed by a variation and the same two nodes in one sequence would hash
  alike.

### 10.5 Writer

**Decision.** The writer escapes exactly `\` and `]`, adds no whitespace or line breaks, and builds the whole
text in one `StringBuilder`. [§5 SGF1, SGF3; §6 Bug-lab rows 5 and 20]

**Why.**
- An unescaped `]` would end the value and an unescaped `\` would escape the next character; nothing else
  needs escaping, because the parser keeps everything else as-is, line breaks included (bug-lab row 5).
- No added whitespace: the output depends only on the tree.
- One `StringBuilder`: writing stays linear in the output length; `string +=` is quadratic (bug-lab row 20).

### 10.6 Game mapping

**Decision.**
- **Coordinates:** the first letter is the column (X), the second the row (Y), `a` = 0 at the top left, the
  same as `Point` and `PositionSnapshot`, so nothing is flipped. [§2; §4; §5 SGF4]
- **Passes:** `[tt]` is a pass on every accepted board (sizes up to 19); `[]` is the pass that gets written.
  Uppercase coordinate letters, values not two letters long and off-board points are mapping errors. [§3; §1]
- **Root properties:** `GM`, `SZ` and `KM` are read from the root node only; elsewhere on the main line they
  are an error. `GM` must be `1`; without `SZ` the board is 19; without `KM` the komi is `RuleSet`'s default.
  `GM`, `SZ`, `KM`, `B` and `W` take exactly one value; `B` and `W` in one node is an error. [§3]
- **Size:** `SZ` is digits only, so `SZ[w:h]` and `SZ[n:n]` are errors. `RuleSet`'s
  `ArgumentOutOfRangeException` (size or komi out of range) is wrapped in `SgfMappingException`. [§1; §3]
- **Komi:** parsed with the invariant culture (leading sign, decimal point); written without trailing zeros,
  and zero as `0`. [§3]
- **Unsupported content:** `AB`, `AW`, `AE`, `HA` and `PL` on the main line are an error (setup and handicap
  are not supported yet); other properties are ignored; only the first variation is read. [§1; §3]
- **Suicide rule:** SGF has no property for `AllowSuicide`, so `ToRecord` takes it as an argument and
  `ToTree` does not write it. [§3; §5 SGF1]
- **GameRecord:** rejects undefined colors and off-board points. `Replay` checks only the board size, plays
  every move with its own explicit color, and stops after the first rejected move. [§3; §5 SGF4]

**Why.**
- **Coordinates:** one orientation everywhere means no conversion that could be off by one.
- **Passes:** `[tt]` means a pass only on boards up to 19×19, which is every board `RuleSet` allows; FF[4]
  recommends `[]`. Uppercase letters are coordinates for boards larger than 26, which do not exist here.
- **Root only:** a later `SZ` or `KM` would change the rules after moves were already mapped with the old
  ones; an error is clearer than silently choosing one.
- **Exactly one value, no `B` and `W` together:** FF[4] defines these properties as single values and
  forbids mixing moves in a node; taking the first value of several would hide a broken file.
- **Size:** design.md §1 excludes rectangular boards, and FF[4] forbids `SZ[n:n]` for square ones. Wrapping
  the `RuleSet` exception keeps `SgfMappingException` the one exception for content that cannot be mapped.
- **Komi:** a decimal-comma locale must not change the value; a `decimal` keeps its scale (`7.50`), so the
  writer drops trailing zeros, and `0` avoids a negative zero printing as `-0`.
- **Unsupported content:** setup and handicap change the position without moves, which `GameRecord` cannot
  hold; ignoring them would replay a different game. Comments and other properties do not change the game.
- **Suicide rule:** writing a made-up property would produce files other programs misread.
- **GameRecord:** a record that cannot be written (undefined color, no coordinate) must not exist. The
  engine judges the moves (occupied points, superko), so `Replay` leaves legality to it and reports where
  the game stops being legal.

### 10.7 The one uncovered branch

**Decision.** GoEngine.Sgf has one uncovered branch: the compiler-generated null check in
`SgfGameMapper.ReadPoint`'s `value is "" or "tt"`. The code is not rewritten to cover it. [§6 coverage
target]

**Why.** `SgfProperty` rejects null values, so the branch cannot be reached. Rewriting the pattern only to
move the number would make the code less direct for no change in behaviour; coverage is 100% of lines and
99.6% of branches without it.

### 10.8 Handicap games

**Decision.** This adds to §10.6 and replaces only its "Unsupported content" rule for `HA` and `AB`.
`GameRecord` holds a handicap count (`0` = none; otherwise one `Handicap.FixedPoints` accepts for the size,
else `ArgumentOutOfRangeException`), compared by `Equals`. `ToRecord` accepts `HA[n]` only together with
`AB` in the root, and only when the `AB` points, as a set, are exactly `Handicap.FixedPoints(size, n)`.
Everything else stays a mapping error: `AB` without `HA`, `HA` without `AB`, other `AB` points, `HA` the
fixed placement does not accept (wrapped as for `RuleSet`), `HA`/`AB` outside the root, `AW`, `AE` and `PL`
anywhere, a compressed point list such as `AB[dp:pd]`, and setup with a move in one node. `ToTree` writes
`HA[n]` and the `AB` points in placement order after `KM`. `GameRecord.CreateEngine(factory)` returns a new
game, or the handicap position loaded through `IGoEngineFactory.Load`; `Replay` is unchanged. Round trip
(SGF1) and replay (SGF4) cover handicap games. [§1 Nice to have; §3 Handicap; §5 SGF1, SGF4]

**Why.**
- **Count, not position:** a handicap game is fully described by its rules and stone count, so
  `GameRecord` stays a record of moves; free placement would need a position, which it cannot hold.
- **As a set:** FF[4] does not order point lists; other programs write handicap stones in other orders.
- **Compressed lists:** fixed handicap points are never a rectangle, so `[aa:cc]` support would only add
  code for files this mapper rejects anyway.
- **Setup with a move:** FF[4] forbids mixing setup and move properties in one node; reading one of them
  first would be a guess.
- **Orientation:** SGF rows count from the top, so the 19×19 two-stone handicap D4 Q16 is `AB[dp][pd]`; a
  test checks this text, because `AB[dd][pp]`, the other diagonal, is just as plausible a mistake.
- **Loaded, not played:** loading makes the handicap position the first superko entry and the bottom of
  `Undo` (§13).

## 11. Benson's algorithm

**Refines:** design.md §1 "Project scope" (Nice to have: Benson's algorithm), §2 "Domain" (Terms:
Unconditionally alive chain), §4 "Architecture" (Main Core types: BensonAnalyzer), §5 "Invariants and
properties" (Benson rows) and §6 "Testing strategy" (Techniques: Benson; Exhaustive testing on small boards).

### 11.1 Input: a PositionSnapshot, chains from ChainTracker

**Decision.** `BensonAnalyzer` (internal) takes a `PositionSnapshot` and a color, not an engine. It loads the
coloring into its own `ChainTracker` and takes the chains from it. [§4 BensonAnalyzer]

**Why.** The answer depends on the coloring alone, not on the history or the player to move, so a snapshot is
the whole input and any engine's position can be analysed. One chain implementation: a second flood fill for
chains would be code that could disagree with the move engine's.

### 11.2 A chain without liberties is rejected

**Decision.** A position with a chain of either color without liberties throws `ArgumentException` naming
the chain's point. [§5 Benson rows: "any legal board state"]

**Why.** Such a chain cannot arise in a game (the engines' load rejects it too, §3), and it would leave an
opponent region with no empty point, for which "vital" has no useful meaning (§11.3). The load and the check
are shared with the engines' load and with dead stone marking (§12.5).

### 11.3 Vital by counting the empty points touched

**Decision.** Regions are the maximal 4-connected sets of points that are not the analysed color (empty
points and opponent stones together). A region is vital to a chain when every empty point of the region is a
liberty of that chain. During the region's flood fill each bordering chain counts the empty points of the
region it touches; the region is vital to the chains whose count equals the region's number of empty
points. [§4 BensonAnalyzer: vital regions]

**Why.** A liberty is exactly an empty point next to the chain, so touching all empty points is the
definition, and the counts come from the same pass that finds the region: no second pass per chain.

### 11.4 A region without empty points cannot occur

**Decision.** No special case for a region without empty points. [§5 Benson rows]

**Why.** Such a region would consist of opponent stones alone, that is, an opponent chain without
liberties, which the load check (§11.2) rejects. Were one to reach the count, it would be vital to every
chain it borders (zero of zero empty points), the literal reading of the definition; a code comment says so.

### 11.5 Loop and work bound

**Decision.** Each iteration (1) removes every chain with fewer than two vital regions still present and
(2) removes every region that borders a removed chain. The loop repeats while step (1) removed a chain.
`BensonAnalysis` reports the counts, and a seeded property checks Iterations ≤ Chains + 1 and
Examinations ≤ (Chains + Regions) × Iterations. [§6 Performance tests]

**Why.** A region goes only in the iteration that removed a chain it borders, so an iteration without chain
removals changes nothing: every iteration but the last removes a chain. Each iteration examines every chain
and region still present at most once, so the work is linear in the board per iteration. As with the superko
and scoring counters (§8.5, §9.2), counting work is deterministic where timing is not.

### 11.6 Order independence by construction, hook for tests

**Decision.** Step (1) only reads the set of regions and only step (2) changes it, so within one step the
chains can be examined in any order. An internal `Analyze` overload takes the order of the chain roots as a
function (it must return a permutation, otherwise `ArgumentException`); the public path uses board order.
A seeded property compares board order, reversed order and several shuffles. [§5 Benson: "does not depend on
the order in which chains are processed"]

**Why.** Removing a chain in step (1) cannot change another chain's vital count in the same step, so order
independence holds by construction; the hook lets a test check it instead of trusting the argument.

### 11.7 An exact characterization, tested both ways against a brute-force oracle

**Decision.** With suicide forbidden, Benson's theorem says a chain is pass-alive exactly when the opponent
cannot capture it while its owner only passes. The tests check both directions against `PassAliveOracle`
(test code): every chain Benson marks is not capturable, and every chain the oracle cannot capture is
marked. The oracle searches breadth-first over the colorings reachable by opponent placements alone, each
judged by the Reference engine loaded on that coloring (suicide forbidden). A chain whose search hits the
state budget proves nothing and is only counted. [§5 Benson: exhaustive enumeration; §6 Techniques]

**Why.** Design.md §5 asks only for "pass-alive ⇒ not capturable", which an analyzer that marks nothing
satisfies; the converse catches that. The oracle shares no rule code with Core.

### 11.8 The oracle ignores superko

**Decision.** The oracle does not apply positional superko. [§7 Test oracle]

**Why.** The Reference engine only knows the loaded coloring, so the search may reach colorings a real game
forbids. That only gives the opponent more sequences: "not capturable" stays sound, and "capturable" could
in principle be too generous, but the both-directions check passes, so no such case occurs in the tested
positions.

### 11.9 3×3 every coloring, 4×4 a fixed-seed sample

**Decision.** On 3×3 every legal coloring (12 675) is checked for both colors in the fast suite. On 4×4 a
fixed-seed sample of 20 000 legal colorings is checked, tagged `Exhaustive`. [§6 Exhaustive testing on
small boards]

**Why.** All 3¹⁶ 4×4 colorings would take days with the oracle. A fixed seed (the suite's seed) makes the
sample the same on every run, so a failure reproduces.

### 11.10 Tested in the pass-only sense

**Decision.** "Cannot be captured" is tested in Benson's sense: the owner always passes and only the
opponent places stones. [§2 Terms: Unconditionally alive chain; §5 Benson row]

**Why.** That is Benson's definition and what the theorem characterizes. Design.md §5 says "any sequence of
the opponent's moves"; with the owner passing, every such sequence is one the oracle searches, so the
wording is met in this sense. Moves by the owner are not tested.

### 11.11 Suicide is assumed forbidden

**Decision.** The analysis is correct only when suicide is forbidden. The analyzer itself does not check the
rules: it takes no `RuleSet`. Its one production caller, dead stone marking, refuses a non-empty marking when
`RuleSet.AllowSuicide` is true (§12.6). The GTP adapter's rules always forbid suicide. [§1 Scope extension]

**Why.** With suicide allowed the opponent has more moves, and a chain the analysis calls pass-alive can be
captured. Counterexample on 3×3, White is the owner, rows from the top: `..X` / `OO.` / `.O.`. The analysis
marks A2 B2 B1 pass-alive. With suicide allowed Black plays A3 B3 C2 C1 (the last move is a suicide that
removes the five-stone chain, C3 included), the same four again, then A1, and captures the White chain.
Refusing the marking keeps the guard from rejecting a correct one; an empty marking does not use the analysis,
so the ordinary score is still given.

## 12. Dead stone marking

**Refines:** design.md §1 "Project scope" (Nice to have: manual dead stone marking; Scope extension), §3 "Rule decisions"
(Dead stone marking via GTP; Dead stones), §4 "Architecture" (Main Core types: DeadStoneMarker) and §5
"Invariants and properties" (Marking rows).

### 12.1 A static scorer on a snapshot

**Decision.** `DeadStoneMarker.Score(RuleSet, PositionSnapshot, IReadOnlyCollection<Point>)` is public
and static. It loads the coloring into its own `ChainTracker`, removes the marked chains with
`RemoveChain` and scores with `AreaScorer`, using the rules' komi. [§4 DeadStoneMarker]

**Why.** On a snapshot it works for any engine's position, so the GTP adapter and the Reference
differential use one entry point. Chains and scoring come from the existing code (§5, §9.1): marking adds
removal only, not a second chain or scoring rule. The snapshot is not changed (immutable, and a test checks).

### 12.2 Validation

**Decision.** `ArgumentNullException` for a null argument. `ArgumentException` (`position`) when the rules'
size differs from the position's. `ArgumentException` (`deadStones`) for a point off the board, an empty
point, or a chain only partly in the collection; the message names the first bad point in collection
order. Whole chains are judged against the whole collection, so a chain's stones may be spread over it.
Duplicates are ignored; an empty collection gives the ordinary area score. [§5 Marking: "Marking applies to
a whole chain; mixed or empty marking is rejected"]

**Why.** Tromp-Taylor comment 8: players remove dead stones by agreement, which acts on chains, so a partial
marking is a mistake to report, not to complete silently. Naming the first bad point in the caller's order
makes the message predictable.

### 12.3 Not captures

**Decision.** The removed stones do not change any removed-stone counter (see §4). [§2 Terms]

**Why.** They are removed by agreement, not by a move, and area scoring counts the board only (§9.3).

### 12.4 Tested against the Reference on a cleared board

**Decision.** A seeded property plays random games through Core (sizes 2–9, both suicide rules), marks each
chain that `BensonAnalyzer` does not find pass-alive with probability ½, and compares `DeadStoneMarker.Score`
with the Reference's `Score()` on the position with those chains physically removed. The marking is scored
with suicide forbidden (§11.11). Further properties: SC1, the 8 symmetries (marked points transformed) and
the color swap. [§5 Marking: differential row; §5 Scoring rows]

**Why.** The design states the property as "equals scoring the board from which these stones have been
physically removed"; the Reference shares no chain or scoring code with Core. Pass-alive chains are left
out because marking refuses them; the refusal itself is checked against the brute-force oracle (§12.6).

### 12.5 One load loop

**Decision.** `ChainTracker.Load` places a snapshot's stones and `ChainTracker.FirstChainWithoutLiberties`
returns the first point, in board order, whose chain has no liberties. The engines' load, `BensonAnalyzer`
and `DeadStoneMarker` all use them; each caller decides what to do with such a chain. [§4]

**Why.** The loop was written three times. Once marking uses Benson's result (§12.6) the two features are no
longer independent, and three copies could drift apart. `Load` goes through `Place`, so the engines' load is
journaled as before and the journal is still cleared afterwards (§1).

### 12.6 The pass-alive guard and Validate

**Decision.** A marking that contains a pass-alive chain is refused: `ArgumentException` (`deadStones`)
naming the first such point in collection order. Pass-alive is judged on the position as given, by running
`BensonAnalyzer` once per color, and only for a non-empty marking. The public `DeadStoneMarker.Validate`
makes every check without scoring and throws exactly what `Score` throws; `Score` is `Validate`, then the
removal and the scoring. The check order is: null arguments, size, a chain without liberties (`position`),
suicide allowed with a non-empty marking (`rules`, §11.11), then each point in collection order: off the
board, empty, partly marked, pass-alive. [§1 Scope extension; §5 Marking rows]

**Why.** A pass-alive chain cannot be captured even if its owner only passes, so it cannot be dead. Judging
on the given position, not after the other marked chains are removed, means one marking never makes another
chain markable. A chain without liberties is now refused as the engines' load refuses it (§3): such a
position cannot arise in a game, and Benson's analysis needs every chain to have a liberty. Before, a 9×9
board full of Black scored 81:0:0. `Validate` lets the GTP adapter check a mark before it changes anything
(§14.24). Tests: unit tests for each check and each adjacent pair of the order; a seeded property that
`Validate` and `Score` throw the same exception type and parameter name; and a fixed-seed sample of legal 3×3
and 4×4 colorings in which every chain marked alone is refused exactly when `PassAliveOracle` (§11.7) cannot
capture it.

### 12.7 Refused when marked, not when scored

**Decision.** The GTP adapter refuses a pass-alive chain in `tt-mark_dead` itself; it does not store the mark
and leave the refusal to `final_score`. [§1 Scope extension; §3 Dead stone marking via GTP]

**Why.** The error answers the command that names the wrong chain. Refused only in `final_score`, it would come
later, with several marks set, and block the score until the controller found and removed the bad one;
`final_status_list dead` would meanwhile list a chain that cannot be dead. The early check is enough: each chain
is judged on the position as given (§12.6), and every change of the position drops the marks (§14.25), so
marks once accepted, or any part of them left after unmarking, are still accepted by `DeadStoneMarker.Score`.

## 13. Fixed handicap

**Refines:** design.md §1 "Project scope" (Nice to have: handicap), §2 "Domain" (Terms: Handicap), §3
"Rule decisions" (Handicap), §4 "Architecture" (Main Core types: Handicap) and §5 "Invariants and properties"
(Handicap row).

### 13.1 The GTP v2 table

**Decision.** `Handicap.FixedPoints(size, stones)` returns the points of GTP v2 §4.1.1 `fixed_handicap` in
its order: on 19×19 D4 Q16 D16 Q4, then D10 Q10, K4 K16, and the centre K10 for 5, 7 and 9 stones. 13×13
and 9×9 mirror 19×19 with the edge stones on the 4th and the 3rd line. Sizes other than 9, 13 and 19 and
stone counts outside 2–9 give `ArgumentOutOfRangeException`, the size checked first. The tests write the
table out as GTP vertices, converted in the test project. [§3 Handicap; §5 Handicap row]

**Why.** GTP is the protocol the engine speaks, and its table is the most widely implemented fixed
placement. The design limits handicap to the standard sizes; GTP's own rules for other sizes (odd sizes from
7, even sizes up to 4 stones) are not needed.

### 13.2 Orientation

**Decision.** GTP rows count from the bottom and `Point.Y = 0` is the top row (as `Point`, `Diagram.Parse`
and the SGF mapper agree), so `Y = size − row`. Tests check that 2 and 3 stones lie on the
lower-left-to-upper-right diagonal and change under a vertical flip, while 4 to 9 stones do not. [§5
Handicap row]

**Why.** The pattern looks symmetric, which would make the orientation irrelevant; that holds only from 4
stones. D4 Q16 and D16 Q4 differ as point sets, and GTP's `fixed_handicap` must answer D4 Q16.

### 13.3 The centre for 5, 7 and 9 only

**Decision.** The centre is part of the placement exactly for 5, 7 and 9 stones. [§5 Handicap row]

**Why.** GTP places 3 stones on three corners (D4 Q16 D16); "centre for every odd count" is wrong at 3. A
test catches that rule.

### 13.4 The position: White to move, loaded

**Decision.** `Handicap.CreatePosition(rules, stones)` gives Black stones on the fixed points, White to move,
0 passes and 0 removed stones; a size the placement does not accept is reported against `rules`. Loaded
through `IGoEngineFactory.Load`, it is the first superko entry: `Undo` right after loading returns false,
and after a move it returns to exactly this state. [§3 Handicap; §5 Handicap row: "after the handicap White
moves first"; §3 IGoEngineFactory]

**Why.** Black places the handicap instead of a first move. Loading already makes a position the bottom of
`Undo` and the first history entry (§3, §8.4). That the position cannot be recreated by play is not tested
with moves: every capture leaves the capturing stones and the handicap stones enclose nothing, so no game
reaches it again; a Core-internal test reads the superko history instead.

## 14. GTP adapter

**Refines:** design.md §1 "Project scope" (MVP: basic GTP v2; Nice to have: handicap, manual dead stone
marking), §3 "Rule decisions" (Board size; Scoring; Move colour; Move after the game ends; Move selection
(genmove); Dead stone marking via GTP; Move undo; Handicap; Interface), §4 "Architecture"
(Solution structure: GoEngine.Gtp), §5 "Invariants and properties" (GTP rows) and §6 "Testing strategy"
(GoEngine.Gtp techniques; fixed FsCheck seed). Spec sections refer to the GTP v2 specification, draft 2.

The adapter was built and merged without an entry here; this section records its decisions as the code
implements them.

### 14.1 A line with only an id

**Decision.** A line holding only an id (`5`) is a command with an empty name, answered `?5 unknown command`.
[§5 GTP: id row]

**Why.** The line is not empty, so the spec expects a response, and the id must be echoed.

### 14.2 Ids

**Decision.** An id is a token of ASCII digits that fits an `int`; a larger number becomes the command name
(and so an unknown command). [§5 GTP: id row]

**Why.** `int.TryParse` alone would accept a sign and `char.IsDigit` other scripts' digits; an id that does
not fit cannot be echoed back unchanged.

### 14.3 Control characters and tokens

**Decision.** Control characters are removed with `char.IsControl`, C1 (U+0080–U+009F) included; a tab
becomes a space; tokens are split on spaces only. [§5 GTP: scenario, fuzzing row]

**Why.** Spec 3.1 says "control characters" without limiting them to ASCII, and none can be meaningful in a
command. After that preprocessing the only separator left is the space.

### 14.4 Response formatting

**Decision.** The formatter removes CR, trims the end of every line and drops empty lines inside a result. A
leading line break keeps the marker alone on its line (`showboard`). [§5 GTP: response form row]

**Why.** The controller reads a response up to the first empty line, so an empty line in the text (an
exception message, say) would cut it short.

### 14.5 Version

**Decision.** `version` answers `1.0`. [§1 MVP]

**Why.** The assembly's informational version carries `+<commit sha>`, which would change with every build.

### 14.6 Sorted list_commands

**Decision.** `list_commands` lists the commands sorted ordinally. [§5 GTP rows]

**Why.** The output does not depend on the order of registration, so tests can compare it exactly.

### 14.7 Case-sensitive names

**Decision.** Command names are case-sensitive: `PLAY` is an unknown command. [§5 GTP rows]

**Why.** Spec 6 defines the names in lower case only.

### 14.8 Fixed argument counts

**Decision.** Every command has a fixed argument count, checked once in the dispatcher; a wrong count is
`syntax error` with no effect (`quit now` does not quit). [§5 GTP: scenario, fuzzing row]

**Why.** One check covers every handler, so no handler can forget it.

### 14.9 Handler exceptions

**Decision.** An exception that leaves a handler becomes `?[id] <message>`, and the session continues. It is
also counted as a bug (§14.29). [§5 GTP: scenario, fuzzing row]

**Why.** No command may end the session, whatever goes wrong inside it. Bad input is not such a case: handlers
answer it with an error response of their own.

**Changed.** This entry used to call an unexpected error "just a failed command"; it is now counted as well.

### 14.10 Starting game

**Decision.** The adapter starts with 19×19 and komi 7.5, the `RuleSet.Create` default. [§3 Board size;
Scoring]

**Why.** 19×19 is GTP's standard board until `boardsize` is sent; taking komi from `RuleSet.Create` keeps one
default komi in the solution.

### 14.11 boardsize

**Decision.** An argument that is not an `int` is `syntax error`; only `RuleSet.Create` judges the range
(`unacceptable size`); the size changes only after the new game exists. [§3 Board size; §5 GTP: boundary
row; §6 Bug-lab row 6]

**Why.** A second range check in the adapter could drift from `RuleSet`'s (bug-lab row 6). Creating the game
first means a failing factory leaves the old game and size intact.

### 14.12 Komi lives in the adapter

**Decision.** The ±361 bound stays in Core's `RuleSet`; the adapter accepts any komi (spec 6.3.2). The komi is
the adapter's field: it survives `clear_board` and `boardsize`, and a change mid-game keeps the board and
the undo history. [§3 Scoring]

**Why.** `RuleSet` limits komi to the points on the board, while the spec requires accepting any komi;
rebuilding the game with a new `RuleSet` would lose the history.

### 14.13 final_score in the adapter

**Decision.** `final_score = BlackArea − WhiteArea − komi`, computed in the adapter from the engine's areas;
no `ScoreResult` or `RuleSet` is built from the adapter's komi. [§3 Scoring]

**Why.** The engine's `ScoreResult` carries the `RuleSet`'s komi, which may differ from the adapter's (14.12);
the areas are the only part that comes from the rules.

### 14.14 Komi bounds and parsing

**Decision.** |komi| > `decimal.MaxValue − 361` is `syntax error`, like overflow. Komi is parsed with the
invariant culture and `NumberStyles.Float`; NaN and infinities do not parse. [§3 Scoring]

**Why.** The bound keeps `BlackArea − WhiteArea − komi` inside `decimal`, so `final_score` can never throw.
Spec 3.2.1 makes komi a float, which may have an exponent; a decimal-comma locale must not change it.

### 14.15 Score format

**Decision.** The margin is written with the invariant culture as `0.` plus 28 `#`; a draw is `0`. [§3
Scoring]

**Why.** 28 digits cover `decimal`'s largest scale; `G29` would switch to exponent notation (`1E-07`) for
small values.

### 14.16 Vertices

**Decision.** Columns A–Z without I, rows 1–25 (spec 2.11), case-insensitive, no sign, no leading zeros;
`Point.Y = size − row`. A well-formed vertex off a smaller board is parsed and the move is illegal. [§3 Move
colour; §5 GTP rows]

**Why.** One spelling per vertex, as in the spec's examples. GTP rows count from the bottom and `Point.Y`
from the top (§13.2).

### 14.17 One message for play rejections

**Decision.** Every rejected `play` (off-board, occupied, suicide, superko, game over) answers `illegal move`.
[§3 Move after the game ends]

**Why.** Spec 6.3.3 names no other message; the engine leaves the game unchanged.

### 14.18 genmove

**Decision.** Candidates are the empty points except the mover's own eyes (every on-board neighbour is the
mover's stone), shuffled by a `Random` with a seed (constructor parameter, default 20261127) and tried
through `Play`; if none is accepted the engine passes. [§3 Move selection (genmove)]

**Why.** A rejected `Play` changes nothing, so trying candidates in random order picks a random legal move
without repeating the rules in the adapter. The seed makes a session replay identically.

**One generator per engine.** The `Random` is created once, in the constructor; `undo`, `clear_board` and
`boardsize` neither rewind nor reseed it, so `genmove` on the same position may answer differently later in a
session. Design §4 promises that the result depends on the `RuleSet` and the sequence of calls, and this keeps
it: the same commands from the start give the same answers. Rewinding on `undo` would need the generator's
state stored with every move, and §4 does not ask for it.

**Tests.** `Genmove_BackToTheSamePosition_ContinuesTheGenerator` expects exact answers (C6, then F8), which
depend on the algorithm of `System.Random` for a given seed and of `Random.Shuffle`. .NET keeps the seeded
algorithm for compatibility but does not guarantee it across major versions. The target framework `net10.0`
keeps the tests on the .NET 10 runtime; `global.json` sets only the minimum SDK (10.0.100, `latestMajor`), and
CI checks that the SDK is 10.0.x. After a move to a new major version these two values may need updating. The
own-eye check is tested in each of the four directions with one opponent stone next to the point.

### 14.19 genmove after the game is over

**Decision.** After two passes `genmove` answers `pass` and makes no move. [§3 Move after the game ends]

**Why.** genmove never fails (spec 6.3.3), but the engine accepts no move once the game is over.

### 14.20 showboard

**Decision.** Column letters on top, then rows from `size` down to 1; `X` Black, `O` White, `.` empty. [§3
Interface]

**Why.** It matches the vertex notation: row numbers as GTP counts them, the bottom row last.

### 14.21 Host

**Decision.** Lines end at LF only; a last line without LF is still processed; the output is flushed after
every response; nothing is read after `quit`. [§3 Interface; §5 GTP rows]

**Why.** `TextReader.ReadLine` would also end a line at a lone CR, which spec 3.1 removes instead. A
controller sends its next command only after reading the response.

### 14.22 Fixed seed for fuzzing

**Decision.** Gtp properties and fuzzing use `FixedSeed` (20261127, the seed of GoEngine.Tests);
`FSCHECK_SEED` is not read. [§6 fixed FsCheck seed]

**Why.** The test project must not reference GoEngine.Tests' internal `SeededPropertyAttribute`, so the seed
is repeated; a fixed seed keeps mutation runs free of flaky results.

### 14.23 fixed_handicap

**Decision.** `fixed_handicap n` loads `Handicap.CreatePosition(rules, n)` with the current size through
`IGoEngineFactory.Load` and answers the vertices in `Handicap.FixedPoints` order; the adapter has no table of
its own, and komi stays the adapter's. Errors in this order: not an `int` → `syntax error`; any stone on the
board, whatever the history → `board not empty`; a count or size Core rejects → `invalid number of stones`. A
failure changes nothing. Afterwards White is to move and `undo` answers `cannot undo`; `clear_board` and
`boardsize` start a plain game. [§3 Handicap; §1 Nice to have; decisions §13]

**Why.** One table in the solution (§13.1). Loading makes the handicap the first history entry, which matches
the spec: the stones are not part of the move history. Core accepts only 9, 13 and 19, where design §3 limits
handicap, although the spec defines fixed handicap on more sizes; of the spec's three messages only `invalid
number of stones` fits a size the engine does not place handicap on.

### 14.24 Marking commands

**Decision.** Private commands with the prefix `tt-` (Tromp-Taylor), as spec 2.13 recommends for extensions:
`tt-mark_dead <vertex>` marks the whole chain at the vertex, `tt-unmark_dead <vertex>` unmarks it,
`tt-clear_dead` clears all marks. An unparsable vertex is `syntax error`; pass, a vertex off a smaller board
and an empty point are `no stone at vertex`; a pass-alive chain is `cannot mark an unconditionally alive
chain dead`; a failure changes nothing, so earlier marks are kept. Marking a marked chain or unmarking an
unmarked one succeeds and changes nothing; unmarking never checks Benson's result. [§1 Scope extension; §3
Dead stone marking via GTP; §5 Marking rows]

**Why.** GTP v2 has no standard command to set dead stones. A chain is what players agree on (§12.2), so any
stone names it. The spec leaves the messages of private commands to the engine; one message for "names no
stone" keeps the three cases alike. Idempotent commands let a controller resend a mark without checking.
`tt-mark_dead` calls `DeadStoneMarker.Validate` with the session's rules, the current snapshot and the
earlier marks plus the new chain before the marks change (§12.6). Every other cause of refusal is ruled out
there: the marking is whole chains of stones on the board, the position comes from the engine, the sizes
match and the session's rules forbid suicide, so any refusal means a pass-alive chain.

### 14.25 Marks live in the adapter and follow the position

**Decision.** Marks are a set of points in the adapter. They are dropped by every command that changes the
position: an accepted `play`, a `genmove` that plays or passes, an accepted `undo`, `clear_board`, `boardsize`
and `fixed_handicap`. A command that leaves the position as it was keeps them: a rejected `play`, a failed
`undo`, `boardsize` or `fixed_handicap`, `komi`, and `genmove` after the game is over. [§3 Dead stone marking
via GTP]

**Why.** Marks name stones of one position; kept across a change, a mark could name an empty point or part of a
chain, which `DeadStoneMarker.Score` rejects. Marking happens after the game is over, when `genmove` makes no
move, so it must not lose the marks. `clear_board` and `boardsize` are tested with no move after the command,
because an accepted `play` would drop the marks and hide a missing drop. The `fixed_handicap` drop cannot be
observed by a test: it needs an empty board, which is reached only through commands that already drop the marks.

### 14.26 final_status_list

**Decision.** `final_status_list dead` lists the marked chains, `alive` the other chains, `seki` nothing; any
other word, the case included, is `syntax error`. One chain per line (spec 4.3: one string per line), chains
ordered by their first stone in reading order (top row first, left to right), stones in that order inside a
line. An empty list is an empty result (decision 14.4). It answers before the game is over too, like
`final_score`. Benson's result is used through marking (§14.24): a pass-alive chain is never in the `dead`
list, so it is always `alive`. [§1 Scope extension; §3 Dead stone marking via GTP; Dead stones]

**Why.** Spec 4.3: an engine that cannot tell seki from independent life reports those stones as alive. A fixed
order makes the output comparable in tests and independent of how chains are stored; the order inside a line is
tested with a bent chain (`C5 D5 C4`), dead and alive, because a chain in one column looks the same when sorted
by column first. Answering before the end lets a controller check marks at any time; the spec makes the result
meaningful only once the game is over but does not require a failure.

### 14.27 final_score with marks

**Decision.** The areas always come from `DeadStoneMarker.Score(rules, snapshot, marks)`, marks or not; the
margin is still `BlackArea − WhiteArea − komi` with the adapter's komi (14.13). [§3 Dead stone marking via GTP;
Scoring; decisions §12.1]

**Why.** One scoring path: with no marks it is the ordinary area score (§12.2), so there is no branch to keep
in step with the engine's `Score`.

### 14.28 FSCHECK_MAX_TEST

**Decision.** `FixedSeed` reads `FSCHECK_MAX_TEST` as `SeededPropertyAttribute` does (default 100; a
non-positive or non-integer value throws), and `FixedSeedPropertyAttribute` sets `Replay` and `MaxTest` in its
constructor; the Gtp properties use it instead of `[Property(Replay = FixedSeed.Replay)]`. The seed stays fixed.
The Sgf copy must be the same file except the namespace. [§6 fixed FsCheck seed, parameterised number of runs]

**Why.** Mutation runs need to lower the case count. Attribute arguments must be constants, so the environment
can reach FsCheck only through an attribute constructor, as in GoEngine.Tests.

### 14.29 Counter of unexpected exceptions

**Decision.** `GtpEngine` counts the exceptions its dispatcher catches (`UnexpectedExceptions`) and keeps the
full text of the last one, stack trace included (`LastUnexpectedException`). Both are `internal`; GTP output is
unchanged. The fuzz property asserts that the count is 0 after every session, and its generator also produces
`fixed_handicap`, `final_status_list`, `tt-mark_dead`, `tt-unmark_dead` and `tt-clear_dead` with valid and
invalid arguments. [§5 GTP: fuzzing row; §6 GoEngine.Gtp techniques]

**Why.** Handlers answer bad input themselves, so an exception that reaches the dispatcher is a bug. Its answer,
`? <message>`, is a well-formed GTP error, so a fuzz test that checks only the form of responses accepts it. The
counter makes such a bug visible to the test without ending the session (§14.9) or telling the controller more.

## 15. Performance tests

**Refines:** design.md §6 "Testing strategy" (Performance tests: scenarios, measurement method, threshold
rationale, run command; Bug-lab rows 16, 17, 20, 21).

The numbers below were measured on one shared machine. They are recorded as measured, with the range seen, not
as guarantees.

### 15.1 One measurement helper

**Decision.** `tests/Shared/Measurement.cs` is one source file linked into all three test projects
(`<Compile Include Link>`). For each benchmark it:
- warms up in rounds of 5 samples until the medians of two consecutive rounds agree within 5% (of the smaller),
  after at least 10 rounds; it also stops at 60 rounds or after 2 s, and the result is then printed as "not
  steady";
- recalibrates the repetitions per sample every warm-up round, so that a sample lasts at least 5 ms;
- takes `PERF_RUNS` samples (default 7; a value that is not a positive integer fails the run) and reports their
  median. With several benchmarks the samples alternate, and the benchmark sampled first rotates from run to run.

**Why.**
- One file, not three copies, so a threshold means the same in every project; not a shared project, because the
  test projects must not reference each other.
- 10 rounds give at least 250 ms of warm-up, past tiered compilation's 100 ms quiet period. The 2 s cap is for the
  bug-lab: a slow defect (seconds per sample) would otherwise need minutes of warm-up and hit the runner's 5-minute
  hang limit.
- One move takes microseconds, below timer and scheduler noise, so a sample repeats the operation.
- Alternating samples expose both sides of a ratio to the same changes in machine load and clock speed. The
  rotating start keeps one benchmark from always being sampled right after another's garbage piled up.

### 15.2 GC pauses subtracted, no forced collection

**Decision.** A sample is its time minus the GC pauses inside it (`GC.GetTotalPauseDuration`). No collection is
forced before a sample. Every ratio is printed with the median GC pause share of both benchmarks.

**Why.** SGF parse allocates a constant amount per move (8000 vs 1000 moves: 7.98× the bytes), but at 8000 moves
every call outgrows the gen0 budget and triggers a gen1 collection that copies its half-built tree. Time per move
doubled, while time without pauses stayed flat (0.74–1.03×). Forcing a collection before each sample instead added
the cost of re-touching released memory, and the parse ratio ranged 11.8–27.1.

**Cost.** A slowdown that shows only as GC pauses is not timed. The allocation counters (§15.3) cover it for the
SGF layer, and the printed pause share shows it.

### 15.3 Work counters in the fast suite

**Decision.** Deterministic counters check, in the fast suite, growth that the timing tests see only with noise:
- `MoveJournal.RolledBack` counts journal entries undone. `UndoWorkTests` plays a fixed-seed 1000-move 9×9 game
  and checks that undoing move 10 and move 1000 rolls back exactly the entries that move wrote.
- `SgfAllocationTests` counts the bytes of the second call (`GC.GetAllocatedBytesForCurrentThread`) at 1000 and
  8000 moves: parse ≤ 9 (linear is 8, measured 7.98), serialize ≤ 16 (measured 7.91; `string +=` is quadratic,
  about 64).
- They join `SuperkoHistory.Comparisons` (§8.5) and `AreaScorer.Visits` (§9.2).

**Why.** The journal length cannot show undo work: an undo that rolls everything back and replays the game ends at
the same length as one that reverts only the last move. The number of entries undone differs.

### 15.4 Thresholds that differ from design.md §6

**Decision.**

| Test | design.md §6 | Here | Correct code measured | Defect measured |
| :---- | :---- | :---- | :---- | :---- |
| Move series | t(19)/t(9) ≤ 2 | t(19)/t(9) and t(13)/t(9) ≤ 2.5 | 1.66–1.79 | row 16: 3.5–3.9 |
| SGF serialize | 1000 vs 2000, ≤ 3 | 1000 vs 8000, ≤ 16 | 8.3–8.9 | row 20: 30–48 |
| SGF parse | 1000 vs 2000, ≤ 3 | 1000 vs 8000, ≤ 24 | 6.0–15.8 | — |
| GTP play/undo | 1000 vs 2000, ≤ 3 | 1000 vs 8000, ≤ 24 | 7.3–17.6 | row 21: 77–87 |

Scoring also checks t(13)/t(9) ≤ 6 next to design.md's t(19)/t(9) ≤ 6.

**Why.**
- **Move series 2.5:** each accepted move copies the coloring into the superko history (§8.1, §15.5), a
  deliberate O(N²) term. Defect 16 stays short of (19/9)² = 4.5, because the fixed per-move costs grow with the
  board too. 2.5 leaves about 1.4× on both sides. The 19×19 ratio, the one design.md sets, is asserted first, so it
  is printed even when 13×13 fails.
- **8000, not 2000:** at 1000/2000 linear is 2 and quadratic 4, too close together for the noise. The
  instructor's midterm feedback (§7) measured a `string +=` serializer at 1000 vs 2000 moves at 2.97, 3.52 and
  3.02 against ≤ 3, so it was caught only in some runs. At 1000/8000 linear is 8 and quadratic 64.
- **Serialize 16:** twice linear.
- **Parse 24:** even without GC pauses an 8000-move parse allocates about 10 MB per call, beyond the processor
  caches. Bytes per move stay constant (§15.3), and no code path is superlinear: each phase is one pass.
- **GTP 24, not 16:** with 16, correct code failed about one run in 11 on a shared machine (the 8000-command median
  wandered 3.6–7.2 ms).

### 15.5 Move time depends on board size

**Finding.** Move time does depend on board size, mildly. Each accepted move copies the coloring (one byte per
point) into the superko history, to confirm a hash match (§8.1). With equal move counts, time per move rose
1.15–1.5× from 9×9 to 19×19 (two measurements with different game lengths). Allocation rose from about 0.5 KB to
1.7 KB per move (551 → 1762 B in one measurement). The decision of §8.1 stands; the move series threshold allows for
it (§15.4).

A fresh engine's time per move also grows with game length on 19×19: from 600 to 4800 moves it rose about 4×
(534 → 2098 ns in one measurement). With one engine reused and undone to the start, it did not grow.
**Hypothesis**, not confirmed: the growth comes from GC pressure of the history colorings and journal entries that
a fresh engine keeps. GC pauses were about a quarter of the time at 4800 moves, so pauses alone do not explain it.

### 15.6 Scenario setup

**Decision.**
- **Move series:** one engine per board size, undone to the start untimed before every repetition.
- **Captures:** the position is loaded once; every repetition undoes the previous capture untimed, then times the
  capturing move.
- **Captures, second position:** besides design.md's chain over almost the whole board, two interlocking combs of
  about half the board each.
- **Random games:** a move is a random empty point legal for the side to move, or a pass when no point is legal.

**Why.**
- **Reused engine:** a new engine per repetition re-grew the undo journal every time; past about 100 moves its
  arrays reach the large object heap, and per-move time jumped about 7× on every board size alike. That measured
  the allocator, not the move. The GTP test reuses its engine for the same reason.
- **One load:** a load per repetition took over a minute per test.
- **Combs:** defect 17 adds work on each chain that neighbours the captured one, so it needs a large neighbouring
  chain. In the almost-whole-board position the captured chain has none.
- **Passes:** without them a 19×19 game ends after about 670 moves, and the superko test needs 1000 positions on
  19×19.

### 15.7 Bug-lab rows 16, 17, 20, 21

**Decision.** Each performance patch names a `# filter:` that runs first (buglab/README.md):

| Row | Filter | Notes |
| :---- | :---- | :---- |
| 16 | `MoveSeriesPerformanceTests` | t(19)/t(9) measured 3.5–3.9 against 2.5. |
| 17 | `CapturePerformanceTests` | Reformulated (below); caught only by the comb position. |
| 20 | `SgfPerformanceTests.Serialize` | Timing minimum measured 30–48 against 16; the allocation counter measured 57.1 against 16. |
| 21 | `UndoWorkTests` | The undo counter, not the GTP timing test. |

**Why.**
- **Row 17:** design.md removes captured stones from a member list with `List.Remove`, but Core keeps chain
  members as a ring (a circular linked list in `ChainTracker`), so there is no list to remove from. The patch
  instead recounts each neighbouring chain's liberties by walking its whole ring, once per freed point it touches.
- **Row 20:** the allocation counter is the deterministic check and runs in the fast suite; the filter times the
  serializer first, and if that run ever passed, the full fast suite with the allocation test would still decide.
- **Row 21:** under the defect the GTP timing test takes 4–15 minutes, over the runner's 5-minute hang limit,
  though it still fails (77–87 against 24).

### 15.8 Run command

**Decision.** Performance tests run with `dotnet test -c Release -m:1 --filter "Category=Performance"`.

**Why.** `DisableParallelization` on the Performance collection applies only inside one test project. Without
`-m:1`, `dotnet test` started all three projects within 0.4 s, and their timings disturbed each other. With `-m:1`
each project started after the previous one had finished, so no script is needed.
