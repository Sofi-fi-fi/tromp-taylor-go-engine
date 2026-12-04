#!/usr/bin/env bash
# Bug-lab runner: applies each defect patch, runs the tests in Release, reverts the patch.
# CAUGHT = at least one test failed; SURVIVED = all passed; INVALID = the patch does not apply or does not compile
# (a compile error is not a test catching the bug). Writes buglab/results.md and prints it.
# Usage: bash scripts/buglab.sh [buglab/NN-name.patch ...]   (default: all buglab/*.patch)
set -euo pipefail
cd "$(dirname "$0")/.."

DEFAULT_FILTER='Category!=Performance&Category!=Exhaustive&Category!=Heavy'
RESULTS=buglab/results.md
WORK=artifacts/buglab

# The revert below is git apply -R, so it must start from the committed state.
if ! git diff --quiet || ! git diff --cached --quiet; then
  echo "buglab: tracked files have changes; commit or stash them first." >&2
  exit 2
fi

if [ "$#" -gt 0 ]; then
  patches=("$@")
else
  patches=(buglab/*.patch)
  [ -e "${patches[0]}" ] || { echo "buglab: no buglab/*.patch found." >&2; exit 2; }
fi

applied=""
revert() {
  if [ -n "$applied" ]; then
    git apply -R "$applied" || echo "buglab: could not revert $applied; run: git apply -R $applied" >&2
    applied=""
  fi
}
trap revert EXIT
trap 'revert; exit 130' INT
trap 'revert; exit 143' TERM

rm -rf "$WORK"
mkdir -p "$WORK"
rows=()
date=$(date -u +%Y-%m-%d)

for patch in "${patches[@]}"; do
  name=$(basename "$patch" .patch)
  echo "=== $name"
  filter=$DEFAULT_FILTER
  first=$(head -n 1 "$patch")
  case "$first" in "# filter:"*) filter=$(printf '%s' "${first#\# filter:}" | sed 's/^ *//; s/ *$//') ;; esac

  if ! git apply --check "$patch"; then
    rows+=("| $name | INVALID | patch does not apply | $date |")
    continue
  fi
  git apply "$patch"
  applied=$patch

  if ! dotnet build -c Release -nologo -v q > "$WORK/$name.build.log" 2>&1; then
    revert
    rows+=("| $name | INVALID | build failed (see $WORK/$name.build.log) | $date |")
    continue
  fi

  set +e
  dotnet test -c Release --no-build --filter "$filter" \
    --logger trx --results-directory "$WORK/$name" \
    --blame-hang-timeout 5m --blame-hang-dump-type none > "$WORK/$name.test.log" 2>&1
  code=$?
  set -e
  revert

  # Failed test names from the trx files (XmlWriter escapes '>' in attribute values).
  failed=$(cat "$WORK/$name"/*.trx 2>/dev/null \
    | grep -o '<UnitTestResult [^>]*outcome="Failed"[^>]*>' \
    | sed 's/.* testName="\([^"]*\)".*/\1/' || true)
  count=$(printf '%s' "$failed" | grep -c . || true)

  if [ "$count" -gt 0 ]; then
    names=$(printf '%s\n' "$failed" | head -n 3 | sed 's/|/\|/g' | paste -sd ';' - | sed 's/;/; /g')
    rows+=("| $name | CAUGHT | $count: $names | $date |")
  elif [ "$code" -ne 0 ]; then
    rows+=("| $name | CAUGHT | test run aborted (exit $code, see $WORK/$name.test.log) | $date |")
  else
    rows+=("| $name | SURVIVED | | $date |")
  fi
done

{
  echo "# Bug-lab results"
  echo
  echo "| Patch | Result | Failing tests | Date |"
  echo "| :---- | :---- | :---- | :---- |"
  printf '%s\n' "${rows[@]}"
} > "$RESULTS"
cat "$RESULTS"
