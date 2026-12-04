#!/usr/bin/env bash
# Mutation gate: Stryker.NET (local tool, version pinned in .config/dotnet-tools.json) over GoEngine.Core and
# GoEngine.Reference, using tests/GoEngine.Tests (fast suite; see the Reference filter below).
#
# Usage: bash scripts/mutation.sh [core|reference]   (no argument = both)
# Inputs: tests/GoEngine.Tests/stryker-config.json (Core), stryker-config.reference.json (Reference) and
#         mutation-survivors.json (the allowlist of accepted Survived/NoCoverage mutants, classes in
#         docs/mutation-survivors.md).
# Output: artifacts/mutation/<core|reference>/reports/mutation-report.{html,json}; per project the Timeout
#         mutants, any allowlist mismatch with its file:line, and one summary line.
# Exit code: non-zero if a guard trips (before Stryker runs), or any run failed, broke its threshold, wrote no
#         report, scored 0 mutants or does not match the allowlist.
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
# - Default mutation level (Standard) and default concurrency. Nothing is disabled with `// Stryker disable` or
#   config keys; accepted survivors live in the allowlist instead, so the score is not inflated (guards below).
# - break-on-initial-test-failure: true. Stryker's default is to drop failing tests and carry on, which would
#   score mutants against a red suite; a failing test must fail the gate instead.
# - Reporters: Html and Json (artifacts; Json is what scripts/check-mutation-report.cs reads) and ClearText as
#   the console reporter: it prints the per-file score table once at the end, which reads well in CI logs,
#   unlike Progress, whose redrawn progress bar turns into noise there. In 5.1.0 its "# survived" column also
#   counts Ignored and CompileError mutants; the checker's summary line, computed from the JSON report, is exact.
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

ALLOWLIST=tests/GoEngine.Tests/mutation-survivors.json
CLASSES=docs/mutation-survivors.md

# Guards run before Stryker for any argument: they check the repository, not one run, and fail in seconds
# instead of after a full mutation run. All are reported before exiting.
guard=0

# Accepted survivors live in the allowlist; a disable comment would hide mutants from the score instead.
# Case-insensitive, so a variant spelling such as "stryker Disable" cannot slip past.
if hits=$(grep -rniE --include='*.cs' --exclude-dir=bin --exclude-dir=obj 'Stryker (disable|restore)' src); then
  echo "ERROR: Stryker disable/restore comments under src/ (accepted survivors belong in $ALLOWLIST):"
  echo "$hits"
  guard=1
fi

# These keys drop mutants before scoring, hiding them the same way. Every stryker-config*.json counts, so a
# new project's config cannot reintroduce them either.
mapfile -t configs < <(find . -name 'stryker-config*.json' -not -path './artifacts/*' -not -path '*/bin/*' -not -path '*/obj/*')
if [ "${#configs[@]}" -gt 0 ] &&
  hits=$(grep -nE '"(ignore-mutations|ignore-methods|mutate)"[[:space:]]*:' "${configs[@]}"); then
  echo "ERROR: Stryker configs exclude mutants (ignore-mutations, ignore-methods or mutate):"
  echo "$hits"
  guard=1
fi

# Design: core = GoEngine.Core + GoEngine.Sgf, so Sgf gets the 85% gate from its first line of code. Its config
# arrives with the SGF stage; until then code without a config fails here. Code lines as scripts/loc.sh counts
# them; no row (e.g. a renamed project) counts as code, the same rule as scripts/coverage.sh.
sgf_code=$(bash scripts/loc.sh | awk '$1 == "GoEngine.Sgf" { print $3 }')
if [ "$sgf_code" = "0" ]; then
  echo "WARNING: GoEngine.Sgf has 0 code lines; it has no mutation gate yet."
elif [ ! -f tests/GoEngine.Tests.Sgf/stryker-config.json ]; then
  echo "ERROR: GoEngine.Sgf has ${sgf_code:-unknown} code lines but tests/GoEngine.Tests.Sgf/stryker-config.json does not exist."
  guard=1
fi

if [ "$guard" -ne 0 ]; then
  exit 1
fi

# Before Stryker: it is a local tool and is not installed on a clean runner.
dotnet tool restore

OUT=artifacts/mutation
status=0
summaries=()

for target in "${targets[@]}"; do
  if [ "$target" = core ]; then
    config=stryker-config.json
    project=GoEngine.Core
  else
    config=stryker-config.reference.json
    project=GoEngine.Reference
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
    summaries+=("$project: no report (stryker exit $run)")
    status=1
    continue
  fi

  # The checker prints Timeout mutants and allowlist mismatches, then the summary line as its last line
  # (also on failure); see its header for the matching rules.
  printf '\n== %s: allowlist check ==\n' "$project"
  check=0
  out=$(dotnet run scripts/check-mutation-report.cs -- "$project" "$report" "$ALLOWLIST" "$CLASSES" "$run") || check=$?
  printf '%s\n' "$out"
  [ "$check" -eq 0 ] || status=1
  line=$(grep "^$project: " <<< "$out" | tail -n 1 || true)
  summaries+=("${line:-$project: checker failed (exit $check)}")
done

printf '\n== Mutation summary ==\n'
printf '%s\n' "${summaries[@]}"
exit "$status"
