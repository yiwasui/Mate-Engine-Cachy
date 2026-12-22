#!/bin/bash
# ci.sh - one-command build and code checks for MateEngine-Linux-Port.
#
# Usage:
#   ./ci.sh check             static checks only (no Unity needed)
#   ./ci.sh build [OUT]       build the Linux player and verify the binary
#   ./ci.sh all [OUT]         check then build (default)
#
# Options:
#   -o, --output PATH         build output dir (default: <repo>/_build/ci)
#   -h, --help                show this help
#
# Environment:
#   UNITY_BIN                 Unity editor executable, passed through to build.sh
#   OUT                       default build output dir when --output is omitted
#
# Exit code is non-zero if any check or the build fails. Warnings alone do not
# fail the run. Designed to be the single entry point used locally and by CI.

set -uo pipefail

ROOT="$(cd "$(dirname "$(realpath "${BASH_SOURCE[0]}")")" && pwd)"
cd "$ROOT" || exit 1

if [ -t 1 ]; then
    C_RED=$'\033[31m'; C_GRN=$'\033[32m'; C_YEL=$'\033[33m'; C_BOLD=$'\033[1m'; C_OFF=$'\033[0m'
else
    C_RED=; C_GRN=; C_YEL=; C_BOLD=; C_OFF=
fi

FAILS=0
WARNS=0
CHECKS=0

section() { printf '\n%s== %s ==%s\n' "$C_BOLD" "$*" "$C_OFF"; }
pass()    { CHECKS=$((CHECKS + 1)); printf '  %s[ok]%s %s\n' "$C_GRN" "$C_OFF" "$*"; }
fail()    { CHECKS=$((CHECKS + 1)); FAILS=$((FAILS + 1)); printf '  %s[FAIL]%s %s\n' "$C_RED" "$C_OFF" "$*"; }
warnf()   { WARNS=$((WARNS + 1)); printf '  %s[warn]%s %s\n' "$C_YEL" "$C_OFF" "$*"; }

usage() {
    sed -n '2,/^$/p' "${BASH_SOURCE[0]}" | sed 's/^# \{0,1\}//'
}

# ---------------------------------------------------------------- checks ----

check_shell() {
    section "Shell scripts"
    local -a files=()
    local f
    while IFS= read -r f; do
        [ -n "$f" ] && files+=("$f")
    done < <(git ls-files '*.sh')
    if [ ${#files[@]} -eq 0 ]; then
        warnf "no tracked *.sh files"
        return
    fi
    for f in "${files[@]}"; do
        if bash -n "$f"; then pass "syntax ok: $f"; else fail "syntax error: $f"; fi
    done
    if command -v shellcheck >/dev/null 2>&1; then
        for f in "${files[@]}"; do
            if shellcheck --severity=error -x "$f"; then
                pass "shellcheck: $f"
            else
                fail "shellcheck errors: $f"
            fi
        done
    else
        warnf "shellcheck not installed - skipped (bash -n still ran)"
    fi
}

check_json() {
    section "JSON files"
    if ! command -v jq >/dev/null 2>&1; then
        warnf "jq not installed - skipped JSON validation"
        return
    fi
    local f
    while IFS= read -r f; do
        [ -z "$f" ] && continue
        if jq empty "$f" >/dev/null 2>&1; then
            pass "valid json: $f"
        else
            fail "invalid JSON: $f"
        fi
    done < <(git ls-files '*.json')
}

check_unity_assets() {
    section "Unity asset / meta integrity"
    if ! command -v python3 >/dev/null 2>&1; then
        warnf "python3 not installed - skipped asset/meta checks"
        return
    fi
    # The changes-only layer (Mate-Engine-Cachy) ships only overridden files, so
    # unchanged .meta files stay in the upstream snapshot. Missing-meta checks
    # are only meaningful for a complete Unity project.
    local partial=0
    [ -d "Assets/MATE ENGINE - Avatar" ] || partial=1
    local out rc
    out="$(python3 - "$partial" <<'PY'
import collections
import os
import re
import sys

ROOT = "Assets"
partial = len(sys.argv) > 1 and sys.argv[1] == "1"
if not os.path.isdir(ROOT):
    print("no Assets directory, skipped")
    sys.exit(0)

GUID_RE = re.compile(r"^guid:\s*([0-9a-fA-F]{32})\s*$", re.M)
missing, dangling = [], []
guids = collections.defaultdict(list)

for dirpath, dirnames, filenames in os.walk(ROOT):
    dirnames[:] = [d for d in dirnames if not d.startswith(".")]
    for name in filenames:
        path = os.path.join(dirpath, name)
        if name.endswith(".meta"):
            asset = path[:-5]
            base = os.path.basename(asset)
            if not base.startswith(".") and not os.path.exists(asset):
                dangling.append(path)
            try:
                text = open(path, encoding="utf-8", errors="replace").read()
            except OSError:
                text = ""
            m = GUID_RE.search(text)
            if m:
                guids[m.group(1)].append(path)
        else:
            if partial or name.startswith("."):
                continue
            # Unity imports a macOS .bundle as a single asset; its contents need no meta.
            if ".bundle" + os.sep in path:
                continue
            if not os.path.exists(path + ".meta"):
                missing.append(path)

dups = {g: v for g, v in guids.items() if len(v) > 1}

for p in missing:
    print("missing .meta: " + p)
for p in dangling:
    print("dangling .meta (asset gone): " + p)
for g, v in dups.items():
    print("duplicate GUID %s: %s" % (g, ", ".join(v)))

if partial:
    print("partial tree: missing-.meta check skipped")
print("summary missing=%d dangling=%d duplicate_guid=%d" % (len(missing), len(dangling), len(dups)))
# Hard failure on missing meta or duplicate GUIDs; dangling is only a warning.
sys.exit(2 if (missing or dups) else (1 if dangling else 0))
PY
)"
    rc=$?
    [ -n "$out" ] && printf '%s\n' "$out" | sed 's/^/  /'
    case "$rc" in
        0) if [ "$partial" -eq 1 ]; then warnf "changes-only layer - missing-.meta check skipped"; else pass "all Assets have .meta, no duplicate GUIDs"; fi ;;
        1) warnf "dangling .meta files (asset removed) - clean up if unintended" ;;
        *) fail "missing .meta or duplicate GUID" ;;
    esac
}

check_tracked_hygiene() {
    section "Tracked-file hygiene"
    local bad line
    bad="$(git ls-files | grep -nE '(^|/)(\.recovery|_import|_mem0|dist|Library|Temp)/|\.(apk|x86_64|gguf|exe|unitypackage|stacktrace)$|(^|/)sysinfo\.txt$' || true)"
    if [ -n "$bad" ]; then
        while IFS= read -r line; do fail "forbidden personal/build artifact tracked: $line"; done <<< "$bad"
    else
        pass "no personal or build-artifact files tracked"
    fi

    if command -v du >/dev/null 2>&1; then
        local entry size path
        local -a big=()
        while IFS= read -r -d '' entry; do
            size="${entry%%$'\t'*}"
            path="${entry#*$'\t'}"
            if [ "$size" -gt 104857600 ]; then big+=("$(awk -v s="$size" 'BEGIN{printf "%.1f MB", s/1048576}')  $path"); fi
        done < <(git ls-files -z | xargs -0 -r du -b --null 2>/dev/null)
        if [ ${#big[@]} -gt 0 ]; then
            for line in "${big[@]}"; do fail "tracked file exceeds GitHub 100 MiB limit: $line"; done
        else
            pass "no tracked file exceeds 100 MiB"
        fi
    fi
}

check_conflicts() {
    section "Merge-conflict markers"
    local hits line
    hits="$(git grep -nI -E '^<<<<<<< |^>>>>>>> ' -- . 2>/dev/null || true)"
    if [ -n "$hits" ]; then
        while IFS= read -r line; do fail "conflict marker: $line"; done <<< "$hits"
    else
        pass "no conflict markers"
    fi
}

run_checks() {
    check_shell
    check_json
    check_unity_assets
    check_tracked_hygiene
    check_conflicts
}

# ----------------------------------------------------------------- build ----

do_build() {
    section "Build (Unity Linux player)"
    local out="${OUT:-$ROOT/_build/ci}"
    local bin
    if ! ./build.sh "$out"; then
        fail "build.sh failed"
        return
    fi
    if [[ "$out" != *.x86_64 ]]; then
        bin="${out%/}/MateEngineX.x86_64"
    else
        bin="$out"
    fi
    if [ -x "$bin" ]; then
        pass "built binary: $bin ($(du -h "$bin" 2>/dev/null | cut -f1))"
        if [ -d "${bin%/*}/MateEngineX_Data" ]; then
            pass "payload dir: ${bin%/*}/MateEngineX_Data"
        else
            warnf "expected payload dir not found next to binary"
        fi
    else
        fail "binary not produced: $bin"
    fi
}

# ----------------------------------------------------------------- main -----

ACTION="all"
ACTION_SET=0
OUTPUT=""
while [ $# -gt 0 ]; do
    case "$1" in
        check|build|all) ACTION="$1"; ACTION_SET=1 ;;
        -o|--output) shift; OUTPUT="${1:-}" ;;
        --output=*) OUTPUT="${1#*=}" ;;
        -h|--help) usage; exit 0 ;;
        -*) echo "unknown option: $1" >&2; usage >&2; exit 2 ;;
        *)
            if [ "$ACTION_SET" -eq 1 ] && [ -z "$OUTPUT" ]; then
                OUTPUT="$1"
            else
                echo "unknown argument: $1" >&2; usage >&2; exit 2
            fi
            ;;
    esac
    shift
done
[ -n "$OUTPUT" ] && OUT="$OUTPUT"

case "$ACTION" in
    check) run_checks ;;
    build) do_build ;;
    all) run_checks; do_build ;;
esac

printf '\n%sSummary:%s %d checks, %d failed, %d warning(s)\n' "$C_BOLD" "$C_OFF" "$CHECKS" "$FAILS" "$WARNS"
[ "$FAILS" -eq 0 ]
