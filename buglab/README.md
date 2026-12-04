# Bug-lab

Deliberately injected defects that check the tests' ability to catch realistic logical errors
(design doc §6, "Bug-lab"). A defect is caught if at least one test fails with it applied.

## Patches

- One patch = one realistic defect from the design doc table (or a new one), as a `git diff` against the current code.
- File name: `NN-short-name.patch`, e.g. `00-tracker-casts-colour.patch`.
- Optional header lines before the diff (`git apply` ignores text before the first `diff --git`):
  - `# filter: <dotnet test filter>`: run this filter first, e.g. for performance defects. It can only shorten a
    CAUGHT verdict: if the filtered run passes, the full fast suite runs, so SURVIVED always means the whole
    fast suite (`Category!=Performance&Category!=Exhaustive&Category!=Heavy`) passed with the defect in place.
  - `# calibration: <reason>`: a patch that checks the runner and the tests rather than finding a gap,
    because the catching test was written for that very defect. Calibration patches are marked in
    `results.md` and do not count toward the 15 defects of design doc §6.
    `00-tracker-casts-colour` is one: it re-creates the instructor's sabotage 21.

## Running

From a clean working tree (tracked files unchanged):

```bash
bash scripts/buglab.sh                                       # all patches
bash scripts/buglab.sh buglab/00-tracker-casts-colour.patch  # only these
```

For each patch the script applies it, builds in Release, runs the tests, then reverts the patch (also on
failure or Ctrl+C). Verdicts:

| Verdict | Meaning |
| :---- | :---- |
| CAUGHT | At least one test failed. |
| CAUGHT (aborted) | The test run crashed or hung (5 min blame timeout) with no failed test reported. The defect is detected, but not by an assertion, so it is kept apart from CAUGHT. |
| SURVIVED | The full fast suite ran at least one test and all passed. |
| INVALID | The patch does not apply, does not compile, or no test was executed. A compile error is not a test catching the bug, and a run of 0 tests proves nothing. |

`results.md` has one row per patch (Patch, Result, Tests run, Failing tests, Commit, Date). A run replaces only
the rows of the patches it ran, so running one patch keeps the others. Commit is `HEAD` before the patch
was applied, as `<hash>+dirty` (with a warning listing the files) if anything outside `buglab/` and the runner
differs from `HEAD`, tracked or untracked, so a result is never attributed to a commit it was not run on.
`buglab/` is excluded because a new patch is committed together with its results row.
Tests run says whether the verdict came from the filtered or the full run.
Logs and trx files are in `artifacts/buglab/`.
