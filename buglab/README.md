# Bug-lab

Deliberately injected defects that check the tests' ability to catch realistic logical errors
(design doc §6, "Bug-lab"). A defect is caught if at least one test fails with it applied.

- One patch = one realistic defect from the design doc table (or a new one), as a `git diff` against the current code.
- File name: `NN-short-name.patch`, e.g. `00-tracker-casts-colour.patch`.
- Optional first line `# filter: <dotnet test filter>` overrides the default fast-suite filter
  (`Category!=Performance&Category!=Exhaustive&Category!=Heavy`), e.g. for performance defects.

Run from a clean working tree (tracked files unchanged):

```bash
bash scripts/buglab.sh                                    # all patches
bash scripts/buglab.sh buglab/00-tracker-casts-colour.patch   # only these
```

For each patch the script applies it, builds and runs the tests in Release, records the result and reverts the patch:
CAUGHT (number of failed tests, first 3 names), SURVIVED, or INVALID (does not apply or does not compile).
Results go to `buglab/results.md` (overwritten on every run, so it lists only the patches of that run).
