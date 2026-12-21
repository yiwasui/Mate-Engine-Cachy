#!/bin/bash
set -euo pipefail

if [ $# -eq 0 ]; then
    echo "Usage: $0 <output_path>"
    echo "  output_path may be a directory (MateEngineX.x86_64 is appended) or an explicit executable path."
    exit 1
fi

PROJECT_DIR="$(cd "$(dirname "$(realpath "${BASH_SOURCE[0]}")")" && pwd)"

# Treat anything that is not an executable-style path as a directory.
OUTPUT_PATH="$1"
if [[ "$OUTPUT_PATH" != *.x86_64 ]]; then
    OUTPUT_PATH="${OUTPUT_PATH%/}/MateEngineX.x86_64"
fi
mkdir -p "$(dirname "$OUTPUT_PATH")"
OUTPUT_PATH="$(realpath -m "$OUTPUT_PATH")"

# Read the editor version from ProjectVersion.txt so the script keeps working after a Unity upgrade.
EDITOR_VERSION="$(sed -n 's/^m_EditorVersion:[[:space:]]*//p' "$PROJECT_DIR/ProjectSettings/ProjectVersion.txt" | head -n 1)"
if [ -z "$EDITOR_VERSION" ]; then
    echo "Error: could not read m_EditorVersion from ProjectSettings/ProjectVersion.txt" >&2
    exit 1
fi

UNITY_BIN="${UNITY_BIN:-$HOME/Unity/Hub/Editor/$EDITOR_VERSION/Editor/Unity}"
if [ ! -x "$UNITY_BIN" ]; then
    echo "Error: Unity $EDITOR_VERSION not found at $UNITY_BIN" >&2
    echo "Install it via Unity Hub, or set UNITY_BIN to the editor executable." >&2
    exit 1
fi

"$UNITY_BIN" -batchmode -quit -nographics \
    -projectPath "$PROJECT_DIR" \
    -executeMethod CliBuilder.Build \
    --output "$OUTPUT_PATH"
