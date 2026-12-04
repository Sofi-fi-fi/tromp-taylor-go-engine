#!/usr/bin/env bash
# Bug-lab runner: applies each defect patch, builds and runs the tests in Release, reverts the patch, and
# updates buglab/results.md. Verdicts and the patch header lines are described in buglab/README.md.
# Usage: bash scripts/buglab.sh [buglab/NN-name.patch ...]   (default: all buglab/*.patch)
set -euo pipefail
cd "$(dirname "$0")/.."

FAST_FILTER='Category!=Performance&Category!=Exhaustive&Category!=Heavy'
RESULTS=buglab/results.md
HEADER='| Patch | Result | Tests run | Failing tests | Commit | Date |'
WORK=artifacts/buglab

if [ "$#" -gt 0 ]; then
  patches=("$@")
else
  patches=(buglab/*.patch)
  [ -e "${patches[0]}" ] || { echo "buglab: no buglab/*.patch found." >&2; exit 2; }
fi

# The revert is git apply -R, so every file a patch touches must be in its committed state. Only those files
# are checked: results.md (tracked, rewritten by every run) and the runner itself may differ.
targets=$(for p in "${patches[@]}"; do git apply --numstat "$p" 2>/dev/null | cut -f3; done | sort -u)
if [ -n "$targets" ]; then
  # shellcheck disable=SC2086 # one path per word; repo paths have no spaces
  if ! git diff --quiet -- $targets || ! git diff --cached --quiet -- $targets; then
    echo "buglab: files touched by the patches have changes; commit or stash them first:" >&2
    git diff --name-only HEAD -- $targets >&2
    exit 2
  fi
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

# Value of a "# key: value" header line before the diff, empty if absent.
header() { # $1 = patch, $2 = key
  awk -v k="# $2:" '/^diff --git/ { exit } index($0, k) == 1 { sub(/^[^:]*:[ \t]*/, ""); print; exit }' "$1"
}

# Test names in trx are XML attribute values: decode the entities XmlWriter emits (&amp; last, so
# "&amp;quot;" stays "&quot;"), show control characters as \n \r \t, and escape "|" for the markdown table.
decode() {
  sed -e 's/&quot;/"/g' -e "s/&apos;/'/g" -e 's/&lt;/</g' -e 's/&gt;/>/g' \
      -e 's/&#xA;/\\n/g' -e 's/&#xD;/\\r/g' -e 's/&#x9;/\\t/g' -e 's/&amp;/\&/g' -e 's/|/\\|/g'
}

# Runs the tests once; sets code, executed, failed (names, one per line) and nfailed.
run_tests() { # $1 = results dir, $2 = filter
  set +e
  dotnet test -c Release --no-build --filter "$2" --logger trx --results-directory "$1" \
    --blame-hang-timeout 5m --blame-hang-dump-type none > "$1.log" 2>&1
  code=$?
  set -e
  executed=$(cat "$1"/*.trx 2>/dev/null | grep -o '<Counters [^>]*>' \
    | sed 's/.* executed="\([0-9]*\)".*/\1/' | awk '{ s += $1 } END { print s + 0 }')
  failed=$(cat "$1"/*.trx 2>/dev/null | grep -o '<UnitTestResult [^>]*outcome="Failed"[^>]*>' \
    | sed 's/.* testName="\([^"]*\)".*/\1/' | decode || true)
  nfailed=$(printf '%s' "$failed" | grep -c . || true)
}

commit=$(git rev-parse --short HEAD)
# The Commit column must say what was tested. Any change outside HEAD (tracked or untracked, root build files
# included) means the hash alone does not, so it is recorded as "<hash>+dirty". buglab/ is excluded because a new
# patch is committed together with its results row, and the runner itself does not affect the verdict.
dirty=$(git status --porcelain -- . ':!buglab' ':!scripts/buglab.sh')
if [ -n "$dirty" ]; then
  commit="$commit+dirty"
  echo "buglab: warning: the tree differs from HEAD; results are recorded as $commit. Changed files:" >&2
  printf '%s\n' "$dirty" >&2
fi
date=$(date -u +%Y-%m-%d)
rm -rf "$WORK"
mkdir -p "$WORK"
new_rows=()

for patch in "${patches[@]}"; do
  name=$(basename "$patch" .patch)
  echo "=== $name"
  label=$name
  [ -n "$(header "$patch" calibration)" ] && label="$name (calibration)"
  filter=$(header "$patch" filter)
  row() { new_rows+=("| $label | $1 | $2 | $3 | $commit | $date |"); }

  if ! git apply --check "$patch"; then
    row INVALID 0 "patch does not apply"
    continue
  fi
  git apply "$patch"
  applied=$patch

  if ! dotnet build -c Release -nologo -v q > "$WORK/$name.build.log" 2>&1; then
    revert
    row INVALID 0 "build failed (see $WORK/$name.build.log)"
    continue
  fi

  # A filter only shortcuts a CAUGHT verdict; if the filtered run passes, the full fast suite decides,
  # so SURVIVED always means the whole fast suite passed with the defect in place.
  scope=full
  if [ -n "$filter" ]; then
    run_tests "$WORK/$name-filter" "$filter"
    scope=filtered
  fi
  if [ -z "$filter" ] || { [ "$nfailed" -eq 0 ] && [ "$code" -eq 0 ]; }; then
    run_tests "$WORK/$name-full" "$FAST_FILTER"
    scope=full
  fi
  revert

  run="$executed ($scope)"
  if [ "$nfailed" -gt 0 ]; then
    names=$(printf '%s\n' "$failed" | head -n 3 | paste -sd ';' - | sed 's/;/; /g')
    row CAUGHT "$run" "$nfailed: $names"
  elif [ "$code" -ne 0 ]; then
    # The run crashed or hung (blame timeout) before any test reported a failure: the defect is
    # detected, but not by an assertion, so it is kept apart from CAUGHT.
    row "CAUGHT (aborted)" "$run" "test run aborted, exit $code (see $WORK/$name-$scope.log)"
  elif [ "$executed" -eq 0 ]; then
    # Nothing ran (e.g. a broken filter or discovery), so a pass says nothing about the defect.
    row INVALID "$run" "no tests executed"
  else
    row SURVIVED "$run" ""
  fi
done

# results.md is keyed by patch name (first word of the Patch cell): this run replaces its own rows and keeps
# the rest. Rows from an older column layout are dropped. New rows go through ENVIRON, not awk -v,
# which would turn the "\|" and "\n" escapes in test names back into "|" and newlines.
tmp=$(mktemp)
{
  if [ -f "$RESULTS" ] && grep -qF "$HEADER" "$RESULTS"; then
    awk -v h="$HEADER" 'f && /^\| / { print } $0 == h { getline; f = 1 }' "$RESULTS"
  fi
} | NEW_ROWS=$(printf '%s\n' "${new_rows[@]}") awk '
  function key(r,   a) { split(r, a, "|"); sub(/^ +/, "", a[2]); split(a[2], w, " "); return w[1] }
  BEGIN { n = split(ENVIRON["NEW_ROWS"], nr, "\n"); for (i = 1; i <= n; i++) if (nr[i] != "") mine[key(nr[i])] = nr[i] }
  { k = key($0); if (!(k in mine)) rows[k] = $0 }
  END { for (k in mine) rows[k] = mine[k]; for (k in rows) print k "\t" rows[k] }' \
  | LC_ALL=C sort | cut -f2- > "$tmp"
{
  echo "# Bug-lab results"
  echo
  echo "Calibration patches check the runner and do not count toward the design doc §6 defects (see buglab/README.md)."
  echo
  echo "$HEADER"
  echo "| :---- | :---- | :---- | :---- | :---- | :---- |"
  cat "$tmp"
} > "$RESULTS"
rm -f "$tmp"
cat "$RESULTS"
