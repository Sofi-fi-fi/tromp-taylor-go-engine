#!/usr/bin/env bash
# Counts code lines of src/ for the course volume requirement (algorithmic core >= 3000 lines).
#
# Counting rules and why:
# - Only src/**/*.cs; bin/ and obj/ are skipped: they hold generated code, which the course does not count.
#   Tests (tests/) are not counted either, by the same course rules.
# - Blank lines are not code.
# - Comments are not code: // and /// lines (XML docs would otherwise inflate the count) and every line
#   inside a /* */ block. A line with code and a trailing comment counts as code.
# - "//" or "/*" inside a "..." string or '...' char literal is not a comment (e.g. a URL in a string).
# - Core total = GoEngine.Core + GoEngine.Sgf (the algorithmic core per the design doc), the same "core"
#   that scripts/coverage.sh gates at 90%; Gtp (adapter) and Reference (test oracle) appear only in "All logic".
#
# The course staff counted with `cloc --by-file --exclude-dir=bin,obj src` and got 492 code lines for
# GoEngine.Core at commit 9675b9f; this script uses the same rules and should match cloc's "code" column.
#
# Known limitations (string state is tracked per line, and only for "..." and '...'):
# - "/*" inside a multi-line raw string ("""...""") starts a block comment that swallows the rest of the
#   file. This only undercounts.
# - In a verbatim string @"...", "\" is treated as an escape, so @"C:\" runs on and can hide a following
#   "/*" or "//": this can overcount.
# src/ has no raw or verbatim strings today, so the current totals are unaffected.
#
# Usage: bash scripts/loc.sh   (from anywhere inside the repo)
set -euo pipefail
cd "$(dirname "$0")/.."

# Per invocation prints "files code". A small state machine strips comments outside string/char literals.
AWK_PROG=$(cat <<'AWK'
FNR == 1 { inblock = 0; files++ }
{
  line = $0; out = ""; n = length(line); i = 1; instr = 0; inchr = 0
  while (i <= n) {
    c = substr(line, i, 1); c2 = substr(line, i, 2)
    if (inblock) { if (c2 == "*/") { inblock = 0; i += 2 } else i++; continue }
    if (instr || inchr) {
      out = out c
      if (c == "\\") { out = out substr(line, i + 1, 1); i += 2; continue }
      if (instr && c == "\"") instr = 0
      if (inchr && c == "'") inchr = 0
      i++; continue
    }
    if (c2 == "//") break
    if (c2 == "/*") { inblock = 1; i += 2; continue }
    if (c == "\"") instr = 1
    else if (c == "'") inchr = 1
    out = out c; i++
  }
  gsub(/^[ \t\r]+|[ \t\r]+$/, "", out)
  if (out != "") code++
}
END { printf "%d %d\n", files, code }
AWK
)

# find -exec ... + runs awk only when files exist (no GNU-only xargs -r) and may batch; sum the batches.
count_project() {
  find "$1" -name '*.cs' -not -path '*/bin/*' -not -path '*/obj/*' -exec awk "$AWK_PROG" {} + \
    | awk '{ f += $1; c += $2 } END { printf "%d %d\n", f, c }'
}

printf '%-24s %6s %8s\n' "Project" "Files" "Code"
printf '%-24s %6s %8s\n' "-------" "-----" "----"
core=0; all=0
for dir in src/*/; do
  proj=$(basename "$dir")
  read -r files code < <(count_project "$dir")
  printf '%-24s %6d %8d\n' "$proj" "$files" "$code"
  all=$((all + code))
  case "$proj" in GoEngine.Core | GoEngine.Sgf) core=$((core + code)) ;; esac
done

printf '\n%-46s %8d\n' "Core total (GoEngine.Core + GoEngine.Sgf)" "$core"
printf '%-46s %8d\n' "All logic (all src projects)" "$all"
