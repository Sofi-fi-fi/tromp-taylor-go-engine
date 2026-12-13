# tromp-taylor-go-engine
Go game engine in C# implementing Tromp-Taylor rules: positional superko, area scoring, SGF, GTP, differential testing against a reference oracle.

## Documents

- [Design document (English)](docs/design.en.md)
- [Design document (Ukrainian)](docs/design.md)
- [Design decisions](docs/decisions.md): how the implementation refines the design document


## Build and test

Prerequisite: a .NET SDK, version 10.0.100 or later. [global.json](global.json) sets only this minimum and selects the newest installed stable SDK, a later major version included; CI checks that it runs on 10.0.x. The scripts are bash (Git Bash on Windows).

```bash
dotnet build -c Release
dotnet test -c Release --filter "Category!=Performance&Category!=Exhaustive&Category!=Heavy"   # fast suite (CI, Stryker)
```

Tests outside the fast suite carry a `Category` trait. All three categories are in use; the table says which tests carry each one.

| Category | What | Run |
| :---- | :---- | :---- |
| Heavy | Tests too slow for the fast suite: 100 000 fuzzed inputs to the SGF parser; random games on boards from 2×2 to 19×19, Core against the Reference; every move sequence one turn longer than in the fast suite (6 turns on 2×2, 4 on 3×3); every move on every legal 3×3 coloring after one pass; the Reference's symmetry property (random games up to 9×9, each replayed under all 8 board symmetries and scored by the Reference's per-point search after every step); 100 full games on 5×5, Monte Carlo move choice against a random player | `dotnet test -c Release --filter Category=Heavy` |
| Exhaustive | Enumerations too large for the fast suite: Benson's algorithm against its oracle on a fixed-seed sample of 20 000 legal 4×4 colorings (all 3¹⁶ would take days); Core against the Reference, every move on 20 000 4×4 colorings spread evenly over the 3¹⁶. `EXHAUSTIVE_4X4_LIMIT=<n>` sets another number for the second test, and `EXHAUSTIVE_4X4_LIMIT=all` runs every coloring: about 10 h 40 min on 20 threads, extrapolated from a sample; it has never been run in full. Every legal 3×3 coloring is checked in the fast suite (moves and Benson). | `dotnet test -c Release --filter Category=Exhaustive` |
| Performance | Timing thresholds; run alone on an idle machine | `dotnet test -c Release -m:1 --filter Category=Performance` |

`-m:1` makes `dotnet test` run the test projects one after another. Without it the three projects run at the same time and disturb each other's timings; the tests run sequentially only within one project. `PERF_RUNS=<n>` sets the number of samples per measurement, whose median is the result (default 7); a value that is not a positive integer fails the run.

### Property seeds

FsCheck properties (`[SeededProperty]`) run with a fixed seed, so CI and Stryker see the same inputs on every run. Environment variables for on-demand runs:

- `FSCHECK_MAX_TEST=1000`: number of cases per property (default 100).
- `FSCHECK_SEED=123,457`: another seed, in FsCheck's Replay format `seed,gamma[,size]` with an odd gamma.

The Sgf and Gtp test projects use `[FixedSeedProperty]` instead, which has the same default seed and reads `FSCHECK_MAX_TEST` but not `FSCHECK_SEED`.

A malformed value fails the run instead of falling back to the default. A failure found with another seed is pinned as a regression test (the failing input as an ordinary test), so the fixed-seed suite keeps checking it.

### Coverage gate

`bash scripts/coverage.sh` runs the fast suite once over the solution with Coverlet; CI runs the same script. Each test project sets its own Include and threshold in its csproj:

| Test project | Measures | Gate |
| :---- | :---- | :---- |
| GoEngine.Tests | GoEngine.Core | 90% line and branch |
| GoEngine.Tests.Sgf | GoEngine.Sgf | 90% line and branch |
| GoEngine.Tests.Gtp | GoEngine.Gtp | none, reported only |

"Core" means GoEngine.Core + GoEngine.Sgf here and in `scripts/loc.sh`. A gated module with 0 coverable lines fails the gate (Coverlet would score 0/0 as 100%, e.g. after an Include typo) unless `scripts/loc.sh` counts 0 code lines for it, which gives a warning; today both gated modules have code. Reports: `artifacts/coverage/<TestProject>/` and the combined HTML in `artifacts/coverage/report`.

### Mutation testing

`bash scripts/mutation.sh [core|reference|sgf]` runs Stryker.NET 5.1.0 (a local tool): Core with the fast suite of tests/GoEngine.Tests, Reference with the same suite minus namespace `GoEngine.Tests.Core`, and Sgf with the fast suite of tests/GoEngine.Tests.Sgf. Rule: tests that compare Core with the Reference live in namespace `GoEngine.Tests.Core.*`; a test anywhere else counts towards the Reference score, so it must check the oracle independently. With no argument the script runs all three targets, and fails if any of them fails. Property tests run with 20 cases each under Stryker (`MUTATION_FSCHECK_MAX_TEST` overrides it; ordinary test runs keep 100), and `MUTATION_CONCURRENCY`, if set, is passed to Stryker's `--concurrency`. The script limits the managed heap of each .NET process to 2 GB (`DOTNET_GCHeapHardLimit`), because some mutants allocate without end.

The gate (`bash scripts/mutation.sh`, its thresholds and the allowlist) is run locally before every merge, and in CI on demand through the "Mutation" workflow (Actions → Mutation → Run workflow). It is not a pull-request check because a full run takes 25+ minutes on a CI runner and grows with every module. The workflow runs the same script, one matrix job per target (core, reference, sgf), and uploads each report as artifact `mutation-report-<target>`.

| Config (in `tests/`) | Mutates | Thresholds (high / low / break) |
| :---- | :---- | :---- |
| `GoEngine.Tests/stryker-config.json` | GoEngine.Core | 90 / 85 / 85 |
| `GoEngine.Tests/stryker-config.reference.json` | GoEngine.Reference | 90 / 85 / 85 |
| `GoEngine.Tests.Sgf/stryker-config.json` | GoEngine.Sgf | 90 / 85 / 85 |

Break at 85 is the design doc §6 mutation score target. The Reference is gated too, because it supplies the expected values for differential tests: a weak test suite for it would make those tests weak as well. Reports: `artifacts/mutation/<core|reference|sgf>/reports/` (HTML and JSON).

After each run, `scripts/check-mutation-report.cs` (a .NET file-based app) compares the report with the allowlist `tests/GoEngine.Tests/mutation-survivors.json`. The run fails on any Survived or NoCoverage mutant that is not in the allowlist, and on any entry with no matching mutant at all; each mismatch is printed with its `file:line`. An entry is also satisfied by a matching Timeout mutant (a slow survivor can time out on a loaded machine), printed as an info line. The reasons for each accepted class are in [docs/mutation-survivors.md](docs/mutation-survivors.md). Before Stryker starts, the script fails if `Stryker disable`/`restore` comments appear under `src/`, if any `stryker-config*.json` uses `ignore-mutations`, `ignore-methods`, `mutate`, `since`, `baseline` or `mutation-level`, or if GoEngine.Sgf has code but no mutation config. A run that scores 0 mutants, or has a mutant Ignored for any reason other than Stryker's "block already covered" filter, is an error.

### Line count

`bash scripts/loc.sh`: code lines per `src/` project (cloc rules: no blank or comment lines), the core total (Core + Sgf) and all logic.

### Bug-lab

`bash scripts/buglab.sh [patch ...]` applies each `buglab/*.patch` (one injected defect each), runs the tests, reverts the patch and updates its row in `buglab/results.md`:

| Verdict | Meaning |
| :---- | :---- |
| CAUGHT | At least one test failed. |
| CAUGHT (aborted) | The test run crashed or hung without a failed test. |
| SURVIVED | The full fast suite passed with the defect in place. |
| INVALID | The patch does not apply or compile, or no test ran. |

A patch marked `(calibration)` checks the runner: its catching test was written for that defect, so it does not count toward the design doc's 15 defects. Details: [buglab/README.md](buglab/README.md).
