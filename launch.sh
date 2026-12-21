#!/bin/bash

# Single-instance guard: do not start a second copy if a MateEngineX binary is already running.
# Inspect each process's actual executable rather than its command line: a Unity editor
# build invocation carries "--output .../MateEngineX.x86_64" in its arguments and must not
# be mistaken for a running game instance.
already_running=0
for exe in /proc/[0-9]*/exe; do
    target="$(readlink "$exe" 2>/dev/null || true)"
    case "$(basename "$target")" in
        MateEngineX.*) already_running=1; break;;
    esac
done
if [ "$already_running" = 1 ]; then
    exit 0
fi

export GDK_BACKEND=x11
# Local fork: force the X11/XWayland backend for Unity. The engine detects the real
# KDE Wayland session via WAYLAND_DISPLAY and auto-enables the KWin scripting backend.
export XDG_SESSION_TYPE=x11
# XIM input method (fcitx5) for Unity 6000.5 IME support on the X11/XWayland backend.
export XMODIFIERS="${XMODIFIERS:-@im=fcitx}"

if [[ ${XDG_SESSION_DESKTOP:-} == "Hyprland"* ]]; then
  echo "Hyprland detected"
  # hyprland seems to need these variables as well to create a transparent xwayland window
  export XDG_BACKEND=x11
  export SDL_VIDEODRIVER=x11 
else
  echo "Unknown windowmanager"
fi

visual_id=$(glxinfo 2>/dev/null | grep -i "32 tc  0  32  0 r  y .   8  8  8  8 .  .   0 24  8" | head -n1 | awk '{print $1}')

if [ -z "$visual_id" ]; then
    visual_id=$(glxinfo 2>/dev/null | grep -i "32 tc  0  32  0 r  y" | head -n1 | awk '{print $1}')
fi

if [ -z "$visual_id" ]; then
    visual_id=$(xdpyinfo 2>/dev/null | grep -A 2 "visual id" | grep -B 5 "depth:.* .*32 planes" | grep "visual id" | awk '{print $3}' | head -n1)
fi

if [ -z "$visual_id" ]; then
    echo "Warning: no 32-bit ARGB visual found (glxinfo/xdpyinfo missing?); transparency may not work." >&2
fi

echo "Visual ARGB: $visual_id"

echo "\`\`\`"

export SDL_VIDEO_X11_VISUALID=$visual_id

binary="$(dirname "$(realpath "${BASH_SOURCE[0]}")")/MateEngineX.$(uname -m)"

# The default Unity job worker count (cores - 1) leaves ~14 worker threads spinning
# even when the frame only submits a handful of small jobs. A single worker is enough
# for the avatar's animation/skinning/spring-bone jobs at 30 fps and at Big Screen's
# 60 fps (verified with the frame probe: 30/60 fps, zero hitches), and it removes
# roughly 1.8 percentage points of worker CPU compared with the default.
# Override with MATE_JOB_WORKERS=<n>, or pass -job-worker-count yourself.
job_workers="${MATE_JOB_WORKERS:-1}"
case "$job_workers" in ''|*[!0-9]*) job_workers=1 ;; esac
has_job_workers=0
for arg in "$@"; do
    if [ "$arg" = "-job-worker-count" ]; then has_job_workers=1; break; fi
done
if [ "$has_job_workers" -eq 0 ]; then
    set -- -job-worker-count "$job_workers" "$@"
fi

SDL_VIDEO_X11_VISUALID=$visual_id "$binary" "$@" 2>&1 | grep -v --line-buffered '\[Vulkan init\] extensions: '

# Propagate the player's exit code; with a pipe, $? is grep's status (1 when every line was filtered).
exit "${PIPESTATUS[0]}"
