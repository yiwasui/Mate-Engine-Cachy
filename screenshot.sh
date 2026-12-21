#!/bin/bash
# Capture ONLY the running MateEngine window (not the whole desktop).
#
# Usage:
#   ./screenshot.sh [output.png]
#
# Why not fullscreen: MateEngine is a transparent ARGB window, so a full-screen grab
# mixes the avatar/UI with whatever happens to be behind it. This script activates the
# MateEngine window by its own window class and lets Spectacle capture just that window.
#
# For clean, opaque screenshots run the engine in debug mode:
#   MATE_DEBUG=1 ./launch.sh
#   ./screenshot.sh /tmp/mateengine.png
# (MATE_AUTO_OPEN_SETTINGS=1 also enables the opaque debug backdrop.)

set -euo pipefail

OUT="${1:-/tmp/mateengine.png}"
if [[ "$OUT" != /* ]]; then
    OUT="$PWD/$OUT"
fi

if ! pgrep -f '[M]ateEngineX\.' >/dev/null 2>&1; then
    echo "MateEngine is not running. Start it first (e.g. ./launch.sh)." >&2
    exit 1
fi

if ! command -v spectacle >/dev/null 2>&1; then
    echo "spectacle (KDE Spectacle) is required for window capture." >&2
    exit 1
fi

# Activate the MateEngine window through KWin scripting, matching by window class.
# Do NOT match captions containing "mateengine": a browser tab titled
# "mateengine ..." would otherwise win and Spectacle would capture the wrong window.
activate_mateengine() {
    if ! command -v qdbus6 >/dev/null 2>&1; then
        echo "qdbus6 is required to activate the MateEngine window reliably." >&2
        exit 1
    fi
    if ! qdbus6 org.kde.KWin /Scripting >/dev/null 2>&1; then
        echo "KWin scripting is unavailable; cannot target the MateEngine window." >&2
        exit 1
    fi

    local script plugin id path
    script="$(mktemp /tmp/mateengine-screenshot-XXXXXX.js)"
    plugin="mateengine-screenshot-$$"
    cat > "$script" <<'JS'
for (let i = 0; i < workspace.stackingOrder.length; i++) {
    const w = workspace.stackingOrder[i];
    const cls = (w.resourceClass || '').toLowerCase();
    if (cls.startsWith('mateenginex') || cls === 'mateengine') {
        workspace.activeWindow = w;
        break;
    }
}
JS

    # Use the same per-script API as the engine (load -> Script<id>.run -> unload).
    # Do NOT call Scripting.start(): the legacy start() path runs every script loaded in
    # KWin and, together with repeated loads, leaves the KWin scripting engine in a state
    # where the engine's own scripts time out (laggy window / dragging stops working).
    id="$(qdbus6 org.kde.KWin /Scripting org.kde.kwin.Scripting.loadScript "$script" "$plugin" 2>/dev/null || true)"
    if [[ -z "$id" || "$id" == "-1" ]]; then
        rm -f "$script"
        echo "Could not load the KWin activation script." >&2
        exit 1
    fi
    if [[ "${KDE_SESSION_VERSION:-6}" == "5" ]]; then
        path="/$id"
    else
        path="/Scripting/Script$id"
    fi
    qdbus6 org.kde.KWin "$path" org.kde.kwin.Script.run >/dev/null 2>&1 || true
    sleep 0.4
    # Unload until KWin confirms the script is gone.
    for _ in 1 2 3; do
        qdbus6 org.kde.KWin /Scripting org.kde.kwin.Scripting.unloadScript "$plugin" >/dev/null 2>&1 || true
        [[ "$(qdbus6 org.kde.KWin /Scripting org.kde.kwin.Scripting.isScriptLoaded "$plugin" 2>/dev/null || true)" == "true" ]] || break
    done
    rm -f "$script"
}

activate_mateengine

rm -f "$OUT"
spectacle -b -n -a -o "$OUT"

if [[ ! -s "$OUT" ]]; then
    echo "Screenshot failed: $OUT was not created." >&2
    exit 1
fi

if command -v identify >/dev/null 2>&1; then
    identify "$OUT"
fi
echo "$OUT"
