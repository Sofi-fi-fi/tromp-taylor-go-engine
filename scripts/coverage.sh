#!/usr/bin/env bash
# Coverage gate: fast suite of tests/GoEngine.Tests, line and branch >= 90% on GoEngine.Core.
# Only GoEngine.Core is measured: design doc §6 sets the targets for the algorithmic core,
# and GoEngine.Reference is a test oracle, not product code. Sgf and Gtp have their own test projects.
# Output: artifacts/coverage/coverage.cobertura.xml and artifacts/coverage/report (HTML + Summary.txt).
# Exits non-zero if the threshold is not met.
set -euo pipefail
cd "$(dirname "$0")/.."

OUT=artifacts/coverage
FILTER='Category!=Performance&Category!=Exhaustive&Category!=Heavy'

rm -rf "$OUT"
mkdir -p "$OUT"
dotnet tool restore

# -p: rather than /p: because Git Bash rewrites /p:... arguments as paths.
# CoverletOutput is relative to the test project directory.
status=0
dotnet test tests/GoEngine.Tests -c Release --filter "$FILTER" \
  -p:CollectCoverage=true \
  "-p:Include=[GoEngine.Core]*" \
  -p:CoverletOutputFormat=cobertura \
  "-p:CoverletOutput=../../$OUT/" \
  -p:Threshold=90 \
  -p:ThresholdType=line%2cbranch || status=$?

# Report even when the threshold fails, so the numbers are visible.
if [ -f "$OUT/coverage.cobertura.xml" ]; then
  dotnet tool run reportgenerator \
    "-reports:$OUT/coverage.cobertura.xml" \
    "-targetdir:$OUT/report" \
    "-reporttypes:Html;TextSummary"
  cat "$OUT/report/Summary.txt"
fi

exit "$status"
