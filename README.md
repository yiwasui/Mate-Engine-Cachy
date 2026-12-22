# Mate-Engine-Cachy

**English** | [简体中文](README.zh-CN.md)

Personal source-only derivative of the Linux port of MateEngine, tuned for my own machine.
**Not a general-purpose distribution** — if it happens to work on your setup, great; I do not test or promise compatibility elsewhere.

| | |
|---|---|
| Based on | [Marksonthegamer/Mate-Engine-Linux-Port](https://github.com/Marksonthegamer/Mate-Engine-Linux-Port) @ `ee4072a` (unmaintained) |
| Original project | [shinyflvre/Mate-Engine](https://github.com/shinyflvre/Mate-Engine) |
| Target environment | CachyOS / KDE Plasma Wayland (Unity on XWayland) / AMD (Mesa radv) |
| Status | experimental personal source-only derivative; may be stale |

## What this repository is

This repository tracks the **source code, Unity project configuration, build/run scripts and documentation** of a personal source-only derivative. It begins from the unmaintained upstream Linux port above and carries this derivative's changes, build/run scripts and docs.

**Third-party assets are not included.** Art, avatars, DLCs, audio, fonts, animation controllers, scenes and other binary/game assets are excluded from this public repository (and its history) because they are not ours to redistribute — see the assets section of `LICENSE`. The maintainer keeps a full local asset tree outside version control. A fresh clone is therefore **not directly buildable**; to build, supply a matching full asset tree for your own use (see below). No prebuilt binaries or asset packs are distributed here or in the releases.

## Build

The repository alone is not a complete Unity project until the local asset tree is supplied. For the maintainer's tree, that means restoring the ignored full `Assets/` content and asset-only folders from a local backup. For anyone else, start from the upstream `ee4072a` snapshot and add the assets your build needs from sources you are entitled to use.

From the repository root, with the full asset tree in place:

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
shell/JSON/Unity `.meta`/tracked-file checks as CI without Unity, and
`./ci.sh build [OUT]` wraps `build.sh` and verifies the produced binary.

## What this branch changes

Grouped by area.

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
  Noto Sans SC fonts; Twemoji-derived emoji atlas; readable tray menu. (The font
  and emoji asset files are not redistributed in this repository.)
- **Features** — real-time audio-reactive dancing via PulseAudio/PipeWire (PulseAudio
  or pipewire-pulse), installed-app whitelist for the dance feature, chat history
  clearing in the AI client; optional Magpie integration via the
  [magpie-agent-mateengine](https://github.com/yiwasui/magpie-agent-mateengine) plugin.
- **Removed** — Minecraft and food-system modules, Discord Rich Presence, Steam API,
  NAudio, bundled llama.cpp/LLMUnity local inference (chat uses an OpenAI-compatible
  gateway such as Magpie now); commented-out scripts and dead assets cleaned up
  (Assets ~1.8 GB → ~1.3 GB). The main scene no longer uses `UniWindowController`;
  its legacy script and the two non-build scenes that reference it remain.
- **Dev helpers** — `MATE_DEBUG=1 ./launch.sh` opaque backdrop for clean captures;
  `./screenshot.sh` captures only the MateEngine window (KWin + Spectacle).

Known issues: mods may not load correctly; other Wayland compositors remain unsupported.

## Scope

Tuned only against my machine: CachyOS, KDE Plasma Wayland (Unity on XWayland), AMD
graphics. Other distros/desktops may work, but I do not test them and will not chase
bugs there.

## License & attribution

- This derivative branch and everything derived from upstream is under the **MateEngine Pro
  License v2.0** ([LICENSE](LICENSE)): free, non-commercial, copyleft. If you
  distribute a modified build you must publish the full corresponding source. See the
  licence text for the exact conditions.
- The version-controlled source for this branch is this repository (code, project
  settings, build scripts and docs). It does **not** redistribute third-party
  art/audio/model assets, including assets © Shiny; obtain those separately from
  the upstream project or the respective rights holders. No prebuilt binary is
  published here.
- Upstream: [Marksonthegamer/Mate-Engine-Linux-Port](https://github.com/Marksonthegamer/Mate-Engine-Linux-Port),
  original: [shinyflvre/Mate-Engine](https://github.com/shinyflvre/Mate-Engine).
  Third-party components keep their own licences — see `Third Party Licenses/`,
  `Licenses/` and `NOTICE.txt` in this repository.
- Fonts used by this branch (font files are not redistributed here):
  [LXGW WenKai](https://github.com/lxgw/LxgwWenKai)
  (SIL OFL 1.1, [Licenses/OFL-LXGWWenKai.txt](Licenses/OFL-LXGWWenKai.txt)) and
  [Noto Sans SC](https://fonts.google.com/noto/specimen/Noto+Sans+SC)
  (SIL OFL 1.1, [Licenses/OFL-NotoSansSC.txt](Licenses/OFL-NotoSansSC.txt)).
- Additional chat fallback fonts: Noto Sans, Noto Sans Symbols, Noto Sans Symbols 2,
  Noto Sans Thai and Noto Sans Arabic (Apache 2.0,
  [Licenses/APACHE-2.0-NotoSans.txt](Licenses/APACHE-2.0-NotoSans.txt)).
- The emoji atlas is generated from [Twemoji](https://github.com/jdecked/twemoji)
  graphics (CC-BY 4.0); see
  [Licenses/Twemoji-CC-BY-4.0.txt](Licenses/Twemoji-CC-BY-4.0.txt).
