# Mate-Engine-Cachy

[English](README.md) | **简体中文**

MateEngine Linux 移植版的个人分支，只针对我这台机器调优。
**不是通用发行版** —— 如果你的环境正好能跑，那很好；我不测试、也不承诺其它环境的兼容性。

| | |
|---|---|
| 基准 | [Marksonthegamer/Mate-Engine-Linux-Port](https://github.com/Marksonthegamer/Mate-Engine-Linux-Port) @ `ee4072a` |
| 原始项目 | [shinyflvre/Mate-Engine](https://github.com/shinyflvre/Mate-Engine) |
| 目标环境 | CachyOS / KDE Plasma Wayland（Unity 走 XWayland）/ AMD（Mesa radv） |
| 状态 | 实验性个人分支，可能随时过时 |

## 这个仓库是什么

这是一个**仅包含改动的层（changes-only）**，不是完整的 Unity 工程。里面只放本分支在上游快照基础上改动或新增的文件，外加构建/运行脚本和文档；上游仓库里的第三方素材故意不在这里重复分发。

要得到完整、可构建的 Unity 工程：

```bash
./fetch-upstream.sh            # 默认生成 ../Mate-Engine-Cachy-full
```

脚本会下载 `ee4072a` 这个固定提交的上游源码，把本仓库的文件叠加上去，再按 `removed-files.txt` 删除本分支已移除的无用素材，最后打印生成路径。上游 tarball 约 560 MB（大部分是素材）。

## 构建

执行 `fetch-upstream.sh` 后，在生成的完整工程里：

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

静态检查和构建包装脚本在仓库根目录：`./ci.sh check` 运行与 CI 相同的 shell/JSON/跟踪文件检查，不需要 Unity（在改动层里会跳过 Unity `.meta` 检查）；`./ci.sh build [输出目录]` 封装 `build.sh`，在生成的完整工程里校验产物。

## 本分支改了什么

按领域归类；逐提交记录保留在私有的开发仓库里。

- **Unity / 平台** —— 移植到 Unity 6000.5.11f1：Linux 输入法支持与 6000.5 API 兼容；启动脚本强制使用 XWayland 后端，KDE 下自动启用 KWin 脚本后端。
- **KDE Plasma Wayland** —— 用一个常驻的 KWin 实时脚本取代每个 tick 反复加载脚本；直接走 X11 移动窗口；事件驱动的窗口遮罩（XDamage + poll）；KWin 托盘动作；窗口吸附与坐在程序坞上。
- **性能** —— 30 FPS 上限、Burst/Job 化弹簧骨骼、动画参数缓存、阻塞式 PulseAudio 主循环 + 8 kHz 单声道监听流、设置页分区懒加载与滑块应用合并、可取消的 AI 流式回答、内存削减。测量数据与口径见 [docs/PERFORMANCE.md](docs/PERFORMANCE.md)。安装体积约 441 MB → 204 MB；稳态 CPU 在我的测量里大约减半（口径说明见文档）。
- **界面** —— 设置页运行时重建（自动停靠、主题、Esc 关闭）；头像库改为细行式列表；简体中文本地化；LXGW WenKai + Noto Sans SC 字体；由 Twemoji 生成的表情图集；更易读的托盘菜单。
- **功能** —— 通过 PulseAudio/PipeWire 实时跳舞（需要 PulseAudio 或 pipewire-pulse）、按已安装应用设置跳舞白名单、AI 客户端清空聊天记录；可选通过 [magpie-agent-mateengine](https://github.com/yiwasui/magpie-agent-mateengine) 插件接入 Magpie。
- **移除** —— Minecraft 与投喂系统模块、Discord Rich Presence、Steam API、NAudio、UniWindowController、捆绑的 llama.cpp/LLMUnity 本地推理（聊天改用 OpenAI 兼容网关，如 Magpie）；清理注释掉的脚本与无用素材（Assets 从约 1.8 GB 降到约 1.3 GB）。
- **开发辅助** —— `MATE_DEBUG=1 ./launch.sh` 渲染不透明背景便于清晰截图；`./screenshot.sh` 只截取 MateEngine 窗口（KWin + Spectacle）。

已知问题：Mod 可能无法正常加载；其它 Wayland 合成器仍不支持。

## 范围

只针对我这台机器调优：CachyOS、KDE Plasma Wayland（Unity 走 XWayland）、AMD 显卡。其它发行版/桌面也许能用，但我不测试，也不会处理那边的 bug。

## 许可与归属

- 本分支及所有衍生自上游的部分都采用 **MateEngine Pro License v2.0**（[LICENSE](LICENSE)）：免费、非商业、copyleft。分发修改版时必须公开完整的对应源码；具体条件以许可原文为准。
- 本分支的对应源码 = 本仓库的改动层 **加上** `ee4072a` 的上游快照（公开仓库；`fetch-upstream.sh` 生成的正是这棵树）。两部分以同一许可公开，因此无需任何私有材料即可获得完整源码。
- 上游：[Marksonthegamer/Mate-Engine-Linux-Port](https://github.com/Marksonthegamer/Mate-Engine-Linux-Port)；原始项目：[shinyflvre/Mate-Engine](https://github.com/shinyflvre/Mate-Engine)。第三方组件保留各自许可，生成完整工程后见上游的 `Third Party Licenses/` 与 `NOTICE.txt`。
- 本分支新增字体：[LXGW WenKai 霞鹜文楷](https://github.com/lxgw/LxgwWenKai)（SIL OFL 1.1，[Licenses/OFL-LXGWWenKai.txt](Licenses/OFL-LXGWWenKai.txt)）与 [Noto Sans SC](https://fonts.google.com/noto/specimen/Noto+Sans+SC)（SIL OFL 1.1，[Licenses/OFL-NotoSansSC.txt](Licenses/OFL-NotoSansSC.txt)）。
- 聊天回退字体：Noto Sans、Noto Sans Symbols、Noto Sans Symbols 2、Noto Sans Thai、Noto Sans Arabic（Apache 2.0，见 [Licenses/APACHE-2.0-NotoSans.txt](Licenses/APACHE-2.0-NotoSans.txt)）。
- 表情图集由 [Twemoji](https://github.com/jdecked/twemoji) 图形生成（CC-BY 4.0）；见 `Assets/Resources/Fonts/Twemoji-LICENSE-GRAPHICS.txt`。
