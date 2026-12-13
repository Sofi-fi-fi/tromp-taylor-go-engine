#!/usr/bin/env bash
# Mutation gate: Stryker.NET (local tool, version pinned in .config/dotnet-tools.json) over GoEngine.Core and
# GoEngine.Reference, using tests/GoEngine.Tests (fast suite; see the Reference filter below), and over
# GoEngine.Sgf, using tests/GoEngine.Tests.Sgf, once Sgf has code.
#
# Usage: bash scripts/mutation.sh [core|reference|sgf]   (no argument = core, reference, and sgf if it has code)
# Inputs: tests/GoEngine.Tests/stryker-config.json (Core), stryker-config.reference.json (Reference),
#         tests/GoEngine.Tests.Sgf/stryker-config.json (Sgf; created with the SGF module), and
#         tests/GoEngine.Tests/mutation-survivors.json (the one allowlist of accepted Survived/NoCoverage mutants
#         for all projects, classes in docs/mutation-survivors.md).
# Output: artifacts/mutation/<core|reference|sgf>/reports/mutation-report.{html,json}; per project the Timeout
#         mutants, any allowlist mismatch or unexpected Ignored mutant with its file:line, and one summary line.
# Exit code: non-zero if a guard trips (before Stryker runs), or any run failed, broke its threshold, wrote no
#         report, scored 0 mutants, does not match the allowlist or has a mutant Ignored for another reason
#         than Stryker's "block already covered" filter. A skipped sgf target (0 code lines) does not count.
#
# Config decisions and why (the JSON files carry no comments, so the rationale lives here):
# - test-case-filter is the fast suite, the same expression as scripts/coverage.sh: design doc §6 keeps the
#   Performance, Exhaustive and Heavy categories out of mutation testing, because every mutant reruns the suite.
# - Thresholds high 90 / low 85 / break 85: design doc §6 sets the mutation score target at 85%; Stryker
#   requires high >= low >= break, and 90 marks the "good" band the same as the coverage gate.
# - Reference has its own config with the same thresholds: it is the expected value of every differential
#   test, so a weak test suite for the oracle must fail the gate too. Its filter also excludes namespace
#   GoEngine.Tests.Core (FullyQualifiedName!~GoEngine.Tests.Core.): those tests compare the Reference with
#   ChainTracker, so a Reference mutant killed only there is caught by the second implementation, not by an
#   independent oracle test. The trailing dot keeps a future GoEngine.Tests.CoreX namespace in the run.
#   Rule: tests that compare Core with the Reference live in namespace GoEngine.Tests.Core.*; a test anywhere
#   else counts towards the Reference score.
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
# - Property cases: FSCHECK_MAX_TEST is MUTATION_FSCHECK_MAX_TEST, default 20, for the Stryker runs only. Design doc
#   §6 makes the number of property runs a parameter for balancing speed and depth: every mutant reruns the suite,
#   so cases are the main cost here, while ordinary test runs keep the default 100. The seed stays fixed, so every
#   mutant sees the same inputs and a run is reproducible. Thresholds, allowlist and filter do not change.
# - Memory: DOTNET_GCHeapHardLimit caps the managed heap of every .NET process started below at 2 GB. Some mutants
#   allocate without end: in ChainTracker.RemoveChain, `while (current != index)` -> `==` never leaves a one-stone
#   chain and journals every step. Measured for that mutant: 5.7 GB in one test host within seconds under a 6 GB
#   limit, 1.9 GB and Killed by OutOfMemoryException under this one. In full Core runs without a limit a single host
#   reached 11 GB, so fewer parallel runners alone would not help. The unmutated suite needs about 150 MB per host.
#   .NET reads the value as hexadecimal, so 2 GB is 0x80000000; a decimal 2147483648 would mean 0x2147483648,
#   about 133 GB, which is no cap at all.
# - MUTATION_CONCURRENCY, if set, goes to Stryker's --concurrency (parallel test runners). Unset leaves Stryker's
#   default, the core count; CI sets it to nproc so the value is visible in the log.
set -euo pipefail
cd "$(dirname "$0")/.."

case "${1:-}" in
  # sgf joins the default run below, once scripts/loc.sh counts code for it.
  "") targets=(core reference) ;;
  core | reference | sgf) targets=("$1") ;;
  *)
    echo "usage: $0 [core|reference|sgf]" >&2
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

# These keys shrink the mutant set: ignore-mutations, ignore-methods and mutate drop mutants before scoring;
# since and baseline test only changed code; a lower mutation-level never creates some mutants at all, without
# even marking them Ignored, so the default level is the decision. with-baseline is the CLI name of baseline,
# listed in case it is written as a key. Every stryker-config*.json counts, so a new project's config cannot
# reintroduce them either.
mapfile -t configs < <(find . -name 'stryker-config*.json' -not -path './artifacts/*' -not -path '*/bin/*' -not -path '*/obj/*')
if [ "${#configs[@]}" -gt 0 ] &&
  hits=$(grep -nE '"(ignore-mutations|ignore-methods|mutate|since|baseline|with-baseline|mutation-level)"[[:space:]]*:' "${configs[@]}"); then
  echo "ERROR: Stryker configs shrink the mutant set (ignore-mutations, ignore-methods, mutate, since, baseline, with-baseline or mutation-level):"
  echo "$hits"
  guard=1
fi

# Design: core = GoEngine.Core + GoEngine.Sgf, so Sgf gets the 85% gate from its first line of code. Its config
# is created when the SGF module is implemented; until then code without a config fails here. Code lines as scripts/loc.sh counts
# them; no row (e.g. a renamed project) counts as code, the same rule as scripts/coverage.sh.
# With 0 code lines the sgf target is skipped, even when asked for: Stryker would find nothing to mutate, and an
# empty project is not a failure.
sgf_code=$(bash scripts/loc.sh | awk '$1 == "GoEngine.Sgf" { print $3 }')
if [ "$sgf_code" = "0" ]; then
  echo "WARNING: GoEngine.Sgf has 0 code lines; sgf target skipped, it has no mutation gate yet."
  remaining=()
  for t in "${targets[@]}"; do
    [ "$t" = sgf ] || remaining+=("$t")
  done
  targets=("${remaining[@]}")
elif [ ! -f tests/GoEngine.Tests.Sgf/stryker-config.json ]; then
  echo "ERROR: GoEngine.Sgf has ${sgf_code:-unknown} code lines but tests/GoEngine.Tests.Sgf/stryker-config.json does not exist."
  guard=1
elif [ -z "${1:-}" ]; then
  targets+=(sgf)
fi

if [ "$guard" -ne 0 ]; then
  exit 1
fi
if [ "${#targets[@]}" -eq 0 ]; then
  exit 0
fi

# Before Stryker: it is a local tool and is not installed on a clean runner.
dotnet tool restore

OUT=artifacts/mutation

# Exported, so the test hosts Stryker starts inherit it; SeededPropertyAttribute rejects a non-positive value.
export FSCHECK_MAX_TEST="${MUTATION_FSCHECK_MAX_TEST:-20}"
# Hexadecimal: 2 GB. Inherited the same way; see "Memory" above.
export DOTNET_GCHeapHardLimit=0x80000000
stryker_args=()
if [ -n "${MUTATION_CONCURRENCY:-}" ]; then
  stryker_args+=(--concurrency "$MUTATION_CONCURRENCY")
fi
echo "Property cases per test: $FSCHECK_MAX_TEST; concurrency: ${MUTATION_CONCURRENCY:-Stryker default}; heap limit: $DOTNET_GCHeapHardLimit"
status=0
summaries=()

for target in "${targets[@]}"; do
  case "$target" in
    core) tests=tests/GoEngine.Tests config=stryker-config.json project=GoEngine.Core ;;
    reference) tests=tests/GoEngine.Tests config=stryker-config.reference.json project=GoEngine.Reference ;;
    sgf) tests=tests/GoEngine.Tests.Sgf config=stryker-config.json project=GoEngine.Sgf ;;
  esac
  dir="$OUT/$target"
  # A stale report from an earlier run must not be summarised as this run's result.
  rm -rf "$dir"

  # Every target runs: a failing Core run must not hide the Reference or Sgf result. Both test projects sit at
  # tests/<name>, so "../../" leads back to the repo root.
  run=0
  (cd "$tests" && dotnet stryker --config-file "$config" --output "../../$dir" "${stryker_args[@]}") || run=$?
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
