# tromp-taylor-go-engine
Go game engine in C# implementing Tromp-Taylor rules: positional superko, area scoring, SGF, GTP, differential testing against a reference oracle.

## Documents

- [Design document (English)](docs/design.en.md)
- [Design document (Ukrainian)](docs/design.md)


## Build and test

Prerequisite: the .NET SDK pinned in [global.json](global.json) (10.0.100 or a later feature band). The scripts are bash (Git Bash on Windows).

```bash
dotnet build -c Release
dotnet test -c Release --filter "Category!=Performance&Category!=Exhaustive&Category!=Heavy"   # fast suite (CI, Stryker)
```

Tests outside the fast suite carry a `Category` trait:

| Category | What | Run |
| :---- | :---- | :---- |
| Heavy | Large boards (13×13, 19×19) and long games | `dotnet test -c Release --filter Category=Heavy` |
| Exhaustive | Full enumerations, e.g. all 4×4 colourings | `dotnet test -c Release --filter Category=Exhaustive` |
| Performance | Timing thresholds; run alone on an idle machine | `dotnet test -c Release --filter Category=Performance` |

FsCheck properties (`[SeededProperty]`) run with a fixed seed. Environment variables for on-demand runs:

- `FSCHECK_MAX_TEST=1000`: number of cases per property (default 100).
- `FSCHECK_SEED=123,457`: another seed, in FsCheck's Replay format `seed,gamma[,size]` with an odd gamma.

Scripts:

- `bash scripts/coverage.sh`: fast suite of `GoEngine.Tests` with coverage; fails below 90% line or branch on `GoEngine.Core`. Report in `artifacts/coverage/report`.
- `bash scripts/loc.sh`: code lines per `src/` project, the core total (Core + Sgf) and all logic.
- `bash scripts/buglab.sh [patch ...]`: applies each `buglab/*.patch`, runs the tests and reports CAUGHT / SURVIVED / INVALID in `buglab/results.md` (see [buglab/README.md](buglab/README.md)).
