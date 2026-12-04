#!/usr/bin/env bash
# Coverage gate: one `dotnet test` over the solution (fast suite) with Coverlet, then a summary per test project.
# "Core" = GoEngine.Core + GoEngine.Sgf, the same definition as scripts/loc.sh uses for the volume count.
# The gate (line and branch >= 90%, design doc §6) applies to the core only: GoEngine.Tests gates GoEngine.Core
# and GoEngine.Tests.Sgf gates GoEngine.Sgf. Other test projects print coverage without a threshold;
# GoEngine.Reference is a test oracle and is never measured.
# Include, Threshold and the output path are set in each test csproj, not here: a solution-wide Include
# would make every test project instrument every core module and fail on modules it does not test.
# Output: artifacts/coverage/<TestProject>/coverage.cobertura.xml and report/ (HTML + Summary.txt) per project,
# and a combined HTML report in artifacts/coverage/report. Exits non-zero if any gate fails.
set -euo pipefail
cd "$(dirname "$0")/.."

OUT=artifacts/coverage
FILTER='Category!=Performance&Category!=Exhaustive&Category!=Heavy'

rm -rf "$OUT"
mkdir -p "$OUT"
# Before the tests: reportgenerator is a local tool and is not installed on a clean runner.
dotnet tool restore

# -p: rather than /p: because Git Bash rewrites /p:... arguments as paths.
status=0
dotnet test -c Release --filter "$FILTER" -p:CollectCoverage=true || status=$?

# Reports even when a gate fails, so the numbers are visible.
shopt -s nullglob
files=("$OUT"/*/coverage.cobertura.xml)
for f in "${files[@]}"; do
  dir=$(dirname "$f")
  dotnet tool run reportgenerator "-reports:$f" "-targetdir:$dir/report" "-reporttypes:TextSummary" > /dev/null
  printf '\n== %s ==\n' "$(basename "$dir")"
  cat "$dir/report/Summary.txt"
done

# Coverlet scores a module with 0 coverable lines as 100%, so a vacuous 0/0 would pass the gate silently,
# e.g. after an Include typo or a renamed assembly. For each gated test project (one with a <Threshold>),
# 0 coverable lines, or no report at all, fails unless its src project has 0 code lines as counted by
# scripts/loc.sh. That keeps GoEngine.Sgf a warning while it is empty and makes it fail as soon as it has code.
loc=$(bash scripts/loc.sh)
for csproj in tests/*/*.csproj; do
  grep -q '<Threshold>' "$csproj" || continue
  proj=$(basename "$csproj" .csproj)
  module=$(sed -n 's|.*<Include>\[\([^]]*\)\]\*</Include>.*|\1|p' "$csproj")
  report="$OUT/$proj/coverage.cobertura.xml"
  if [ -f "$report" ] && ! grep -q 'lines-valid="0"' "$report"; then
    continue
  fi
  # Empty if loc.sh has no row for the module (e.g. a typo in Include): unknown counts as code.
  code=$(awk -v m="$module" '$1 == m { print $3 }' <<< "$loc")
  if [ "$code" = "0" ]; then
    echo "WARNING: $proj gates $module, which has 0 code lines; its threshold passes vacuously."
  else
    echo "ERROR: $proj gates [$module] but measured 0 coverable lines (src code lines: ${code:-no such project}); check its Include."
    status=1
  fi
done
if [ "${#files[@]}" -gt 0 ]; then
  reports=$(IFS=';'; echo "${files[*]}")
  dotnet tool run reportgenerator "-reports:$reports" "-targetdir:$OUT/report" "-reporttypes:Html;TextSummary" > /dev/null
fi

exit "$status"
