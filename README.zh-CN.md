# Mate-Engine-Cachy

[English](README.md) | **简体中文**

MateEngine Linux 移植版的个人源码衍生分支，只针对我这台机器调优。
**不是通用发行版** —— 如果你的环境正好能跑，那很好；我不测试、也不承诺其它环境的兼容性。

| | |
|---|---|
| 起点 | [Marksonthegamer/Mate-Engine-Linux-Port](https://github.com/Marksonthegamer/Mate-Engine-Linux-Port) @ `ee4072a`（已停止维护） |
| 原始项目 | [shinyflvre/Mate-Engine](https://github.com/shinyflvre/Mate-Engine) |
| 目标环境 | CachyOS / KDE Plasma Wayland（Unity 走 XWayland）/ AMD（Mesa radv） |
| 状态 | 实验性个人源码衍生分支，可能随时过时 |

## 这个仓库是什么

本仓库收录这个个人源码衍生分支的**源代码、Unity 工程配置、构建/运行脚本和文档**。它以上面那个已停止维护的 Linux 移植为起点，包含本分支的代码改动、构建/运行脚本和文档。

**不包含第三方素材。** 美术、头像、DLC、音频、字体、动画控制器、场景及其它二进制/游戏素材不随这个公开仓库（及其历史）分发，因为它们并非由我们授权再分发——详见 `LICENSE` 的素材条款。维护者在本地版本控制之外保留了完整素材树。因此全新克隆**不能直接构建**；如需构建，请自行提供匹配的完整素材树（见下）。本仓库及其 release 均不附带预编译二进制或素材包。

## 构建

本仓库本身不是完整的 Unity 工程，需要先提供本地素材树。对维护者的树而言，就是从本地备份恢复被忽略的完整 `Assets/` 内容和纯素材目录。其他人请以上游 `ee4072a` 快照为基础，从你有权使用的来源补上构建所需素材。

素材树就位后，从仓库根目录开始：

1. 编译原生文件对话框插件：
   ```bash
   bash Plugins/StandaloneFileBrowser/build_sfb.sh
   mkdir -p "Assets/MATE ENGINE - Packages/StandaloneFileBrowser/Plugins/Linux/x86_64"
   cp Plugins/StandaloneFileBrowser/build/libStandaloneFileBrowser.so \
      "Assets/MATE ENGINE - Packages/StandaloneFileBrowser/Plugins/Linux/x86_64/"
   ```
2. 用 Unity Hub 安装 Unity 6000.5.11f1（含 Linux Build Support），然后在 Unity Hub 里打开工程构建 `MateEngineX.x86_64`，或运行 `./build.sh <输出目录>`（版本号读自 `ProjectSettings/ProjectVersion.txt`，可用 `UNITY_BIN` 覆盖）。
3. 运行依赖见上游 README：`libpulse`/`pipewire-pulse`、GTK 3、`libayatana-appindicator`，以及 X11/Xext/Xrender/Xdamage/Xcursor/Xrandr/Xcomposite 系列库，和一个支持混成的桌面环境。
4. 在构建输出里运行 `./install.sh`，会安装到 `/opt/MateEngineX` 并添加 `mateengine` 启动命令。

静态检查和构建包装脚本在仓库根目录：`./ci.sh check` 运行与 CI 相同的 shell/JSON/Unity `.meta`/跟踪文件检查，不需要 Unity；`./ci.sh build [输出目录]` 封装 `build.sh` 并校验产物。

## 本分支改了什么

按领域归类。

- **Unity / 平台** —— 移植到 Unity 6000.5.11f1：Linux 输入法支持与 6000.5 API 兼容；启动脚本强制使用 XWayland 后端，KDE 下自动启用 KWin 脚本后端。
- **KDE Plasma Wayland** —— 用一个常驻的 KWin 实时脚本取代每个 tick 反复加载脚本；直接走 X11 移动窗口；事件驱动的窗口遮罩（XDamage + poll）；KWin 托盘动作；窗口吸附与坐在程序坞上。
- **性能** —— 30 FPS 上限、Burst/Job 化弹簧骨骼、动画参数缓存、阻塞式 PulseAudio 主循环 + 8 kHz 单声道监听流、设置页分区懒加载与滑块应用合并、可取消的 AI 流式回答、内存削减。测量数据与口径见 [docs/PERFORMANCE.md](docs/PERFORMANCE.md)。安装体积约 441 MB → 204 MB；稳态 CPU 在我的测量里大约减半（口径说明见文档）。
- **界面** —— 设置页运行时重建（自动停靠、主题、Esc 关闭）；头像库改为细行式列表；简体中文本地化；LXGW WenKai + Noto Sans SC 字体；由 Twemoji 生成的表情图集；更易读的托盘菜单。
  （字体与表情图集等素材文件不在本仓库内分发。）
- **功能** —— 通过 PulseAudio/PipeWire 实时跳舞（需要 PulseAudio 或 pipewire-pulse）、按已安装应用设置跳舞白名单、AI 客户端清空聊天记录；可选通过 [magpie-agent-mateengine](https://github.com/yiwasui/magpie-agent-mateengine) 插件接入 Magpie。
- **移除** —— Minecraft 与投喂系统模块、Discord Rich Presence、Steam API、NAudio、捆绑的 llama.cpp/LLMUnity 本地推理（聊天改用 OpenAI 兼容网关，如 Magpie）；清理注释掉的脚本与无用素材（Assets 从约 1.8 GB 降到约 1.3 GB）。主场景已不再使用 `UniWindowController`，其遗留脚本和两个非构建场景中的引用仍保留。
- **开发辅助** —— `MATE_DEBUG=1 ./launch.sh` 渲染不透明背景便于清晰截图；`./screenshot.sh` 只截取 MateEngine 窗口（KWin + Spectacle）。

已知问题：Mod 可能无法正常加载；其它 Wayland 合成器仍不支持。

## 范围

只针对我这台机器调优：CachyOS、KDE Plasma Wayland（Unity 走 XWayland）、AMD 显卡。其它发行版/桌面也许能用，但我不测试，也不会处理那边的 bug。

## 许可与归属

- 本衍生分支及所有衍生自上游的部分都采用 **MateEngine Pro License v2.0**（[LICENSE](LICENSE)）：免费、非商业、copyleft。分发修改版时必须公开完整的对应源码；具体条件以许可原文为准。
- 本衍生分支纳入版本控制的源码就是本仓库（代码、工程配置、构建脚本和文档）。它**不**再分发第三方美术/音频/模型素材，包括 © Shiny 的素材；这些素材请另行从上游项目或相应权利人处取得。本仓库不发布预编译二进制。
- 上游：[Marksonthegamer/Mate-Engine-Linux-Port](https://github.com/Marksonthegamer/Mate-Engine-Linux-Port)；原始项目：[shinyflvre/Mate-Engine](https://github.com/shinyflvre/Mate-Engine)。第三方组件保留各自许可，见本仓库的 `Third Party Licenses/`、`Licenses/` 与 `NOTICE.txt`。
- 本分支使用的字体（字体文件不在本仓库内分发）：[LXGW WenKai 霞鹜文楷](https://github.com/lxgw/LxgwWenKai)（SIL OFL 1.1，[Licenses/OFL-LXGWWenKai.txt](Licenses/OFL-LXGWWenKai.txt)）与 [Noto Sans SC](https://fonts.google.com/noto/specimen/Noto+Sans+SC)（SIL OFL 1.1，[Licenses/OFL-NotoSansSC.txt](Licenses/OFL-NotoSansSC.txt)）。
- 聊天回退字体：Noto Sans、Noto Sans Symbols、Noto Sans Symbols 2、Noto Sans Thai、Noto Sans Arabic（Apache 2.0，见 [Licenses/APACHE-2.0-NotoSans.txt](Licenses/APACHE-2.0-NotoSans.txt)）。
- 表情图集由 [Twemoji](https://github.com/jdecked/twemoji) 图形生成（CC-BY 4.0）；见 [Licenses/Twemoji-CC-BY-4.0.txt](Licenses/Twemoji-CC-BY-4.0.txt)。
