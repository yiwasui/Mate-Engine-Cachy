# Mate-Engine-Cachy

**English** | [简体中文](README.zh-CN.md)

Personal fork of the Linux port of MateEngine, tuned for my own machine.
**Not a general-purpose distribution** — if it happens to work on your setup, great; I do not test or promise compatibility elsewhere.

| | |
|---|---|
| Base | [Marksonthegamer/Mate-Engine-Linux-Port](https://github.com/Marksonthegamer/Mate-Engine-Linux-Port) @ `ee4072a` |
| Original project | [shinyflvre/Mate-Engine](https://github.com/shinyflvre/Mate-Engine) |
| Target environment | CachyOS / KDE Plasma Wayland (Unity on XWayland) / AMD (Mesa radv) |
| Status | experimental personal branch; may be stale |

## What this repository is

This is a **changes-only layer**, not a complete Unity project. It holds the files this branch changed or added on top of the upstream snapshot above, plus the build/run scripts and docs. It deliberately does not ship the third-party assets that live in the upstream repository.

To get a full, buildable Unity project:

```bash
./fetch-upstream.sh            # materialises ../Mate-Engine-Cachy-full
```

The script downloads the upstream source at the pinned commit (`ee4072a`), overlays this repository's files on top, applies `removed-files.txt` (the dead assets this branch dropped), and prints where the result is. The upstream tarball is ~560 MB (mostly assets).

## Build

After `fetch-upstream.sh`, from the full tree:

1. Build the native file-dialog plugin:
   ```bash
   bash Plugins/StandaloneFileBrowser/build_sfb.sh
   mkdir -p "Assets/MATE ENGINE - Packages/StandaloneFileBrowser/Plugins/Linux/x86_64"
   cp Plugins/StandaloneFileBrowser/build/libStandaloneFileBrowser.so \
      "Assets/MATE ENGINE - Packages/StandaloneFileBrowser/Plugins/Linux/x86_64/"
   ```
2. Install Unity 6000.5.11f1 (Linux Build Support) via Unity Hub, then either
   open the project in Unity Hub and build `MateEngineX.x86_64`, or run
   `./build.sh <output_dir>` (reads the version from `ProjectSettings/ProjectVersion.txt`,
   overridable with `UNITY_BIN`).
3. Runtime dependencies follow the upstream README: `libpulse`/`pipewire-pulse`, GTK 3,
   `libayatana-appindicator`, the X11/Xext/Xrender/Xdamage/Xcursor/Xrandr/Xcomposite
   libraries, and a compositing desktop.
4. `./install.sh` (from the build output) installs to `/opt/MateEngineX` and adds the
   `mateengine` launcher.

Static checks and a build wrapper live in the repo root: `./ci.sh check` runs the same
shell/JSON/tracked-file checks as CI without Unity (in this changes-only layer the Unity
`.meta` check is skipped), and `./ci.sh build [OUT]` wraps `build.sh` and verifies the
binary in the materialised full tree.

## What this branch changes

Grouped by area; the commit-by-commit record is kept in the private development repo.

- **Unity / platform** — port to Unity 6000.5.11f1: Linux IME support and 6000.5 API
  compatibility; XWayland backend forced by the launcher, KWin scripting backend
  auto-enabled on KDE.
- **KDE Plasma Wayland** — one persistent KWin live script instead of per-tick script
  loads; direct X11 window moves; event-driven window shaping (XDamage + poll); KWin
  tray actions; window snapping and dock sitting.
- **Performance** — 30 FPS cap, Burst/Job-based spring bones, cached animator
  parameters, blocking PulseAudio mainloop with 8 kHz mono monitor streams, lazy
  settings sections with a coalesced slider apply, cancellable AI streaming,
  memory trim. Measurements and caveats: [docs/PERFORMANCE.md](docs/PERFORMANCE.md).
  Installed footprint roughly 441 MB → 204 MB; steady-state CPU roughly halved in my
  runs (see the doc for measurement caveats).
- **UI** — settings page rebuilt at runtime (auto-docking, themes, Esc to close);
  avatar library as slim rows; simplified-Chinese localisation; LXGW WenKai +
  Noto Sans SC fonts; Twemoji-derived emoji atlas; readable tray menu.
- **Features** — real-time audio-reactive dancing via PulseAudio/PipeWire (PulseAudio
  or pipewire-pulse), installed-app whitelist for the dance feature, chat history
  clearing in the AI client; optional Magpie integration via the
  [magpie-agent-mateengine](https://github.com/yiwasui/magpie-agent-mateengine) plugin.
- **Removed** — Minecraft and food-system modules, Discord Rich Presence, Steam API,
  NAudio, UniWindowController, bundled llama.cpp/LLMUnity local inference (chat uses
  an OpenAI-compatible gateway such as Magpie now); commented-out scripts and dead
  assets cleaned up (Assets ~1.8 GB → ~1.3 GB).
- **Dev helpers** — `MATE_DEBUG=1 ./launch.sh` opaque backdrop for clean captures;
  `./screenshot.sh` captures only the MateEngine window (KWin + Spectacle).

Known issues: mods may not load correctly; other Wayland compositors remain unsupported.

## Scope

Tuned only against my machine: CachyOS, KDE Plasma Wayland (Unity on XWayland), AMD
graphics. Other distros/desktops may work, but I do not test them and will not chase
bugs there.

## License & attribution

- This fork and everything derived from upstream is under the **MateEngine Pro
  License v2.0** ([LICENSE](LICENSE)): free, non-commercial, copyleft. If you
  distribute a modified build you must publish the full corresponding source. See the
  licence text for the exact conditions.
- Corresponding source for this branch = this repository's changes layer **plus** the
  upstream snapshot at `ee4072a` (public; `fetch-upstream.sh` materialises exactly
  that tree). Both parts are available under the same licence, so the complete source
  is obtainable without any private material.
- Upstream: [Marksonthegamer/Mate-Engine-Linux-Port](https://github.com/Marksonthegamer/Mate-Engine-Linux-Port),
  original: [shinyflvre/Mate-Engine](https://github.com/shinyflvre/Mate-Engine).
  Third-party components keep their own licences — see upstream's `Third Party
  Licenses/` and `NOTICE.txt` once materialised.
- Fonts added by this branch: [LXGW WenKai](https://github.com/lxgw/LxgwWenKai)
  (SIL OFL 1.1, [Licenses/OFL-LXGWWenKai.txt](Licenses/OFL-LXGWWenKai.txt)) and
  [Noto Sans SC](https://fonts.google.com/noto/specimen/Noto+Sans+SC)
  (SIL OFL 1.1, [Licenses/OFL-NotoSansSC.txt](Licenses/OFL-NotoSansSC.txt)).
- Additional chat fallback fonts: Noto Sans, Noto Sans Symbols, Noto Sans Symbols 2,
  Noto Sans Thai and Noto Sans Arabic (Apache 2.0,
  [Licenses/APACHE-2.0-NotoSans.txt](Licenses/APACHE-2.0-NotoSans.txt)).
- The emoji atlas is generated from [Twemoji](https://github.com/jdecked/twemoji)
  graphics (CC-BY 4.0); see
  `Assets/Resources/Fonts/Twemoji-LICENSE-GRAPHICS.txt`.
