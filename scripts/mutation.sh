#!/usr/bin/env bash
# Mutation gate: Stryker.NET (local tool, version pinned in .config/dotnet-tools.json) over GoEngine.Core and
# GoEngine.Reference, using the fast suite of tests/GoEngine.Tests.
#
# Usage: bash scripts/mutation.sh [core|reference]   (no argument = both)
# Inputs: tests/GoEngine.Tests/stryker-config.json (Core) and stryker-config.reference.json (Reference).
# Output: artifacts/mutation/<core|reference>/reports/mutation-report.{html,json} and one
#         summary line per project. Exit code: non-zero if any run failed, broke its threshold or wrote no report.
#
# Config decisions and why (the JSON files carry no comments, so the rationale lives here):
# - test-case-filter is the fast suite, the same expression as scripts/coverage.sh: design doc §6 keeps the
#   Performance, Exhaustive and Heavy categories out of mutation testing, because every mutant reruns the suite.
# - Thresholds high 90 / low 85 / break 85: design doc §6 sets the mutation score target at 85%; Stryker
#   requires high >= low >= break, and 90 marks the "good" band the same as the coverage gate.
# - Reference has its own config with the same thresholds: it is the expected value of every differential
#   test, so a weak test suite for the oracle must fail the gate too. Its filter also excludes namespace
#   GoEngine.Tests.Core (FullyQualifiedName!~GoEngine.Tests.Core.): those tests compare the Reference with
#   GroupTracker, so a Reference mutant killed only there is caught by the second implementation, not by an
#   independent oracle test. The trailing dot keeps a future GoEngine.Tests.CoreX namespace in the run.
# - Default mutation level (Standard) and default concurrency; nothing is disabled with `// Stryker disable`,
#   accepted survivors are listed in docs/mutation-survivors.md instead, so the score is not inflated.
# - break-on-initial-test-failure: true. Stryker's default is to drop failing tests and carry on, which would
#   score mutants against a red suite; a failing test must fail the gate instead.
# - Reporters: Html and Json (artifacts; Json is the source for docs/mutation-survivors.md) and ClearText as
#   the console reporter: it prints the per-file score table once at the end, which reads well in CI logs,
#   unlike Progress, whose redrawn progress bar turns into noise there. In 5.1.0 its "# survived" column also
#   counts Ignored and CompileError mutants; the summary line below, computed from the JSON report, is exact.
# - The report path is set with Stryker's --output (CLI only, not a config key), so no StrykerOutput/<timestamp>
#   directory has to be searched for the newest run.
set -euo pipefail
cd "$(dirname "$0")/.."

case "${1:-}" in
  "") targets=(core reference) ;;
  core | reference) targets=("$1") ;;
  *)
    echo "usage: $0 [core|reference]" >&2
    exit 2
    ;;
esac

# Before Stryker: it is a local tool and is not installed on a clean runner.
dotnet tool restore

OUT=artifacts/mutation
status=0
summaries=()

for target in "${targets[@]}"; do
  if [ "$target" = core ]; then
    config=stryker-config.json
  else
    config=stryker-config.reference.json
  fi
  dir="$OUT/$target"
  # A stale report from an earlier run must not be summarised as this run's result.
  rm -rf "$dir"

  # Both runs always happen: a failing Core run must not hide the Reference result.
  run=0
  (cd tests/GoEngine.Tests && dotnet stryker --config-file "$config" --output "../../$dir") || run=$?
  [ "$run" -eq 0 ] || status=1

  report="$dir/reports/mutation-report.json"
  if [ ! -f "$report" ]; then
    summaries+=("$target: no report (stryker exit $run)")
    status=1
    continue
  fi
  # grep instead of jq: jq is not installed in Git Bash on Windows. Every mutant has exactly one "status".
  # Score as Stryker defines it: (killed + timeout) / (killed + timeout + survived + no coverage).
  line=$(grep -oE '"status" *: *"[A-Za-z]+"' "$report" | sed -E 's/.*"([A-Za-z]+)"$/\1/' | awk -v t="$target" -v rc="$run" '
    { n[$1]++ }
    END {
      k = n["Killed"] + 0; to = n["Timeout"] + 0; s = n["Survived"] + 0; nc = n["NoCoverage"] + 0
      ce = n["CompileError"] + 0; valid = k + to + s + nc
      score = valid ? 100 * (k + to) / valid : 0
      printf "%s: score %.2f%%, killed %d, survived %d, timeout %d, no coverage %d, compile errors %d (stryker exit %d)",
        t, score, k, s, to, nc, ce, rc
    }')
  summaries+=("$line")
done

printf '\n== Mutation summary ==\n'
printf '%s\n' "${summaries[@]}"
exit "$status"
