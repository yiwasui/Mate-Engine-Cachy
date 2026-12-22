# 本机深度优化记录（2026-12-20）

本文件记录针对当前本机环境所做的一轮“小而美”优化：目标是在保持功能可用的前提下，获得更稳定的帧率、更低的 CPU/内存/磁盘占用、更快的界面响应和更顺手的交互。

## 测试环境

- CachyOS / KDE Plasma Wayland（Unity 通过 XWayland 运行，KWin 脚本后端自动启用）
- AMD Ryzen 7 8845H + Radeon 780M（Mesa 26.3.2 / radv）
- 2560×1600 @ 120 Hz，缩放 1.5
- Unity 6000.5.11f1，Linux Standalone 构建
- 数据目录：`~/.config/unity3d/Shinymoon/MateEngineX/`

## 实测对比

| 指标 | 优化前 | 优化后 |
| --- | --- | --- |
| 安装体积 | 约 441 MB | **204 MB**（−237 MB） |
| 稳态帧率（30 FPS 上限） | 30.0 FPS | 30.0 FPS |
| 帧时间 p95 | 33.3–36.3 ms | **33.3–33.5 ms** |
| 30 帧窗口内 GC 次数 | 约 2 次 | **0–1 次** |
| 稳态 CPU（15 s `/proc` 差分） | 基线 ps 累计均值 32–41% | **15.3–15.8%** |
| 常驻内存 RSS | 650–656 MB | **628–632 MB** |
| 设置页首次打开 | 151 ms | **47–54 ms** |
| 设置页侧栏切换分区 | 打开时一次性构建 | **约 2–3 ms**（首次进入该分区） |
| 首秒启动尖峰 | p95 381 ms / max 794 ms | p95 430 ms / max 796 ms（未改善，见下） |

说明：

- 稳态数据来自 `MATE_BS_PROFILE=1` 探针的每秒窗口；优化后连续 33 个采样窗口均为 `hitches=0`。
- CPU 基线是早期用 `ps` 统计的进程累计均值（含启动），优化后数值是启动稳定后 20 秒的 `/proc/<pid>/stat` 差分，因此两者不是完全相同的口径；但下降趋势与线程级观察一致（`Timer-S+`、`WinShape`、`KWin` 轮询相关线程明显下降或消失）。
- RSS 中约 360 MB 被透明大页（THP）计入匿名内存，`Pss` 口径的实际匿名占用约 490 MB；`malloc_trim` 不会强制把 JIT/GC 堆换出到 swap。
- 首秒启动仍有一次约 0.4–0.9 秒的尖峰，主要来自 Unity 首帧、Vulkan 管线编译、VRM 与场景资源加载，以及一次性的 UI/字体初始化；这一轮没有把它压掉，只是没有让它变得更差。日常使用中启动后的稳态时间全部为 30 FPS、无卡顿。

## 主要改动

### 1. KWin：常驻实时脚本取代反复加载脚本

`Assets/MATE ENGINE - Scripts/APIs/KWinManager.cs`

- 旧逻辑每 33 ms 通过 D-Bus 加载/运行/卸载一个临时 JS 脚本获取所有窗口、屏幕和鼠标位置，还带未取消的 `Task.Delay(2000)`。在 KDE 6 下这会持续制造 D-Bus 与脚本引擎负载。
- 现在启动一个常驻的 `KWin_MateLive_<pid>.js`：KWin 内每 33 ms 推送发生变化的窗口字段（`W|`）、层级顺序（`O|`）、屏幕信息（`S|`）和鼠标位置（`Mouse:`），宿主通过 D-Bus `Live` 回调接收并直接发布客户端快照。
- 窗口几何/层级变更即时发布；发布循环在实时模式下降低到 250 ms（只有初始化前短暂 50 ms），不再做 16/33 ms 轮询。
- 移除了窗口几何缓存读取上的 `Task.Run(...).GetAwaiter().GetResult()` 同步等待；新窗口状态仍走一次性脚本，但超时使用 `CancellationTokenSource`，不会再挂起 2 秒。
- 在 KWin 后端下，拖动和设置窗口位置直接走 X11（`XMoveWindow`/`XResizeWindow`，逻辑坐标乘缩放比），避免每次拖动都等一次 D-Bus 脚本往返；可用 `MATE_KWIN_X11_MOVE=0` 回退。
- 退出时卸载实时脚本并清理临时文件；启动时清理上次崩溃残留的 `KWin_*.js`。

### 2. WindowManager：窗口遮罩与输入

`Assets/MATE ENGINE - Scripts/APIs/WindowManager.cs`

- 遮罩线程改为 `XPending` 事件循环 + `poll(X connection)`，由 XDamage 驱动，而不是阻塞 `XNextEvent` 后被动处理。节流期间不重复取图，超时后自动重试，避免“节流后丢一次更新导致鼠标穿透区域过期”的问题。
- XDamage 区域先合并为包围盒再处理；整窗更新复用 `_shapingBuffer`，不再每次分配整窗 `byte[]`（原来大屏时会产生约 16 MB 的 LOH 分配）。
- 输入轮询线程根据是否需要鼠标数据自适应：外部有 KWin/Hyprland 鼠标来源且不在拖动/悬停时降到 100 ms，否则 16 ms。
- 光标设置增加去重，避免在鼠标悬停时每帧重复 `XDefineCursor + XFlush`。
- 保留矩形合并（相邻行合并成高矩形）的遮罩构建，矩形数量从约 8500 降到约 1300。

### 3. PulseAudio：阻塞式主循环与轻量监听

`Assets/MATE ENGINE - Scripts/APIs/PulseAudioManager.cs`

- 主循环从每 3 ms `Thread.Sleep` 轮询（约 333 次/秒）改为 `pa_mainloop_prepare/poll/dispatch` 阻塞等待：无命令时 250 ms 超时，有命令用 `pa_mainloop_wakeup` 立刻唤醒，有扫描请求时 10 ms 重试，避免忙等。
- 音频监听流从 48 kHz 双声道、3840 字节分片改为 8 kHz 单声道、320 字节分片（约 12 倍数据量下降，峰值计算量同步下降）。
- 静音或 paused/corked 的流不创建监听；状态变化由 PulseAudio 订阅事件触发重新扫描。
- 清理时只在主循环线程仍存活时发送 wakeup，降低退出竞态。

### 4. 每帧热点与后台轮询

- 动画参数缓存：`AvatarStateObjector` 与 `AvatarDancePlayer` 不再每帧读取 `Animator.parameters` 数组，改为在 controller 变化时缓存 bool 参数集合；这是优化前约 2 次/秒 Gen0 GC 的主要来源之一。
- `MEManipulator` 的全场景查找降为 0.25 秒一次。
- `DesktopAmbientProbe` 改为读取设置项 `desktopAmbient`，关闭时 0.5 秒才检查一次设置变化，不再在后台 10 Hz 截屏。
- `PetVoiceReactionHandler` 的遮挡检测从每帧降到 0.1 秒一次。
- `AvatarBigScreenTimer` 的调试时钟标签改为 1 Hz 更新；`AvatarBigScreenScreenSaver` 的超时标签、`SettingsHandlerBigScreen` 的计时标签分别去重或降到 4 Hz。
- `UiTooltip` 复用 `Vector3[4]`，不再每帧分配；`MenuActions` 缓存音频处理器，减少 `FindFirstObjectByType`。
- `AvatarScaleController` 滚动缩放时的保存与全角色应用改为 0.4 秒合并，退出时强制写盘，避免每帧写 JSON。
- `FPSLimiter` 不再每次应用都把值写入 `PlayerPrefs` 并写日志；相同值直接跳过。
- `SaveLoadHandler.ApplyAllSettingsToAllAvatars` 不再在每个角色循环里重复查找处理器或克隆白名单，也不再顺带重置跳舞/拖拽状态。

### 5. 设置页与交互

`Assets/MATE ENGINE - Scripts/Settings/SettingsMenu/SettingsMenuLayout.cs`

- 侧栏各分区首次选中时才构建；首次打开从“构建全部 10 个分区”变为只构建当前分区。
- 修复首次打开时约 88 ms 的卡顿：设置页滚动位置复位不再调用 `ScrollRect.verticalNormalizedPosition`（会强制整页 bounds/layout 计算），改为直接复位 `content.anchoredPosition.y = 0`。
- 拖动滑块时，`ApplySettings()` 会触发全场景扫描；现在合并到约 8 Hz（120 ms 防抖），关闭面板时立即冲刷一次，滑块跟手、场景更新不堆积。
- 设置保存仍保留 250 ms 防抖。
- **Esc 现在一步关闭设置页**：有子页时先退子页；此前如果 EventSystem 里残留一个隐藏输入框的选中态，第一次 Esc 只会取消选中，需要按两次。
- AI 模型列表改为第一次打开设置页时才请求（原来场景启动时就请求 `/api/tags`）；启动时设置页的“应用并保存”也不再额外写一次磁盘。
- 大量诊断日志改为仅 `MATE_SETTINGS_LOG=1` 时输出。

### 6. 聊天（模块化 AI / Magpie）

`Assets/MATE ENGINE - Scripts/AI/{AiConfig,AiClient,AiChat,ChatOllama}.cs`

- AI 接入已模块化：`AiConfig` 读写 `ai.json`（`baseUrl`/`apiKey`/`model`，可用 Magpie agent 插件或游戏内设置写入），`AiClient` 走 OpenAI 兼容的 `/v1/models` 与 `/v1/chat/completions`（SSE），`AiChat` 保留原 `ZomeAI.json` 历史格式。默认连接本机 Magpie 网关 `http://127.0.0.1:3425/v1`，不再依赖 `11434` 反向代理，也不再依赖本地 Ollama 服务。
- 不再每帧强制抢输入焦点；只有应用从失焦恢复时才重新激活输入框，用户去点设置或别处不会被瞬间拉回。
- 实现 `CancelRequests()`：流式生成支持 `CancellationToken`，取消时 `AiClient` 中止 `UnityWebRequest`，保留已生成的部分回答，否则移除尚未得到回复的用户消息，保持对话历史合法。
- 输入框在生成期间按 Esc 可中止当前请求，避免模型卡住聊天界面；气泡显示“（已停止）”或已生成的部分内容。
- 聊天历史改为在主线程序列化、工作线程原子写文件（临时文件 + 替换）；写入串行化，避免并发保存互相覆盖。
- 加载历史时不再为每个气泡单独启动滚动协程，只在最后滚动一次。

### 7. 体积与内存

- 移除未使用的 LLMUnity/llama.cpp：删掉 `Assets/LLMUnity` 与 `Assets/StreamingAssets/undreamai-v1.2.5-llamacpp`（约 234 MB 运行时）；聊天层现位于 `MateEngine.AI` 命名空间，只走 OpenAI 兼容网关。
- 原来位于 LLMUnity 的 `ChatMessage`、`ChatListWrapper` 移入 `MateEngine.AI`；`Bubble`/`InputBubble` 复制为 `Assets/MATE ENGINE - Scripts/Tools/ChatBubble.cs`，不再依赖 LLMUnity。
- `AISystemPromptBinder` 只保存系统提示词到 `ZomeAI_prompt.txt`，不再持有本地 LLM 引用；`MEVoicePack` 的聊天音频覆盖目标改为 `ChatOllama`。
- 清除 `LiberationSans SDF` 对 4 个静态 CJK fallback 字体的引用（约 22 MB 资源），统一用 2048×2048 的动态 Noto Sans SC fallback（采样 48 px，比 64 px 降低约 40% 字形生成工作）。中文界面、设置、AI 页已截图验证无缺字。
- 移除开发/未使用包：collab-proxy、feature.development、memoryprofiler、multiplayer.center、visualscripting，以及 androidjni/terrain/tilemap/xr 等未使用模块；显式保留 UniGLTF 编译所需的 Burst。
- 内存自动清理默认推迟到启动 30 秒后，并且去掉了对全部匿名映射的 `madvise(MADV_PAGEOUT)`：那会把 Mono GC 堆和 JIT 代码换出，下一次交互又换回来，造成可见卡顿。现在只做 GC + `UnloadUnusedAssets` + `malloc_trim`，需要时仍可在设置里开启自动清理。

## 启动时间（2026-12-22，v79）

双击图标到"小宠物可见可交互"的时间几乎全部花在启动之前与引擎内部。这一轮先做**逐阶段计时**，再只动测得最贵、且可以安全改动的两处 `launch.sh` 开销。

### 实测对比

口径：从 `launch.sh` 开始执行算起，用 8–10 ms 轮询 `~/.config/unity3d/Shinymoon/MateEngineX/Player.log` 的里程碑行；每条跑 3 次取范围。两版脚本跑的是同一个二进制、同一份场景，只有 `launch.sh` 不同。

| 里程碑（Player.log） | 旧 `launch.sh` | 新 `launch.sh` | 变化 |
| --- | --- | --- | --- |
| `Loading player data from …/data.unity3d` | 0.95–0.97 s | 0.25–0.27 s | −0.70 s |
| `[Receiver] Awake! Avatar` + `Unity window handle`（宠物出现） | 1.92–1.96 s | 1.22–1.25 s | −0.70 s |
| `[BSProbe] probe ready`（可交互/可对话） | 2.21–2.26 s | 1.52–1.54 s | −0.70 s |
| `launch.sh` 自身开销（首个引擎日志之前） | 0.749 s | 0.096 s | −0.65 s |

即：**到宠物出现 1.94 s → 1.23 s（约 −37%），到完全就绪 2.23 s → 1.53 s（约 −31%）**。

### 1. 单实例守卫：562 ms → 11 ms

旧实现对 `/proc/[0-9]*/exe` 逐个 `readlink`，本机 412 个进程就是 412 次 fork，实测 562 ms，占旧启动脚本 75% 的时间。现在用一条 `ls -l /proc/[0-9]*/exe | grep -q 'MateEngineX\.x86_64'`（同样解析真实可执行文件路径，而不是命令行，所以 Unity 编辑器构建时 argv 里的 `--output …/MateEngineX.x86_64` 不会被误判为已运行的实例），实测 10.9 ms。

### 2. ARGB visual 探测：184 ms → 88 ms

旧脚本第一次 `glxinfo` 的正则写成单空格（`32 tc  0  32 …`），而 Mesa 实际输出在 `0x077 32 tc  0` 之后是单空格、其余分隔不定，导致第一次必然匹配失败，于是又跑了一次 `glxinfo`，合计约 184 ms。现在只跑一次、用 `+` 宽松匹配（`32 tc +0 +32 +0 r +y +\. +8 +8 +8 +8`），88 ms 左右；`xdpyinfo` 兜底保持不变。取到的 visual 仍是 `0x077`（与旧脚本、`xdpyinfo` 的 `0x77` 一致），透明背景行为不变。

### 3. 启动阶段分解（新脚本，实测）

- `0.00–0.13 s`：bash 脚本（守卫 + 单次 `glxinfo` + `realpath`/`uname`）与 exec。
- `0.13–0.25 s`：Unity 首行日志（`System Language: zh_CN` 等）→ `Loading player data`；引擎侧 `localectl` 子进程随之启动。
- `0.25–0.52 s`：Mono 域重置、PhysX 初始化、窗口 1536×1024 与交换链创建。
- `0.52–0.74 s`：场景反序列化（安静期，无日志），结束时打印 `UnloadTime`。
- `0.74–1.21 s`：全部 `Awake`/`OnEnable`/`Start` 回调（`PulseAudio mainloop initialized` 1.11 s、`FPS set to: 30` 与 Avatar 绑定 1.21 s）。
- `1.21–1.52 s`：首帧渲染与探针就绪。

`perf` 采样（`task-clock:u --all-user` + jitmap 钩子）显示这段以引擎/Mono 内部为主：`monoeg_g_hash_table_lookup_extended` 3.15%、`mono_metadata_decode_row_col`、`mono_conc_hashtable_lookup` 等元数据查找，UnityPlayer 23.6%、libc 11.8%，应用脚本（`[JIT]`）只占 4.94% —— 场景加载与激活不吃 job worker（`MATE_JOB_WORKERS=1/4/8/12` 启动时间完全一致），也不是字形生成（启动采样中没有任何 `glyph`/`font`/`FreeType` 符号）。

### 4. 首秒 14 fps 的真相

探针首个窗口仍报 `fps=14 max≈780 ms`，但那是**加载帧**的 `Time.unscaledDeltaTime`：窗口里 26 帧是 33.3 ms，另外两帧是 333/780 ms，正好等于场景加载与首帧渲染的时间。加载完成后没有复现性的卡顿（`hitches=0`，`perf` 显示主线程再无 >69 ms 的阻塞）。所以"首秒 14 fps"是计时口径问题，不是可修的逐帧卡顿。

## 验证方式

```bash
# 构建
./build.sh ~/build/mateengine-verify

# 性能探针（首秒 + 每秒窗口）
cd ~/build/mateengine-verify
MATE_BS_PROFILE=1 MATE_BS_AUTO=9999 MATE_BS_AUTO_OFF=9999 MATE_QUIT_AFTER=120 setsid ./launch.sh

# 设置页（不透明背景，便于截图）
MATE_DEBUG=1 MATE_AUTO_OPEN_SETTINGS=1 MATE_QUIT_AFTER=20 setsid ./launch.sh
./screenshot.sh /tmp/mateengine.png
```

已在本机验证：

- v74 构建成功（203.3 MB）。
- 稳态 30 FPS、无 hitch；CPU 约 15.8%，RSS 约 628 MB。
- KWin 实时脚本成功启动（`[KWinManager] live window stream started`），窗口可被直接 X11 移动，屏幕/缩放信息为 `1707×1067 @ 1.5`。
- 设置页首开约 50 ms，各分区切换 2–3 ms，中文字形正常，单次 Esc 可关闭。
- 安装到 `~/.local/opt/mateengine` 后以 `mateengine` 启动正常；旧版本保留在 `~/.local/opt/mateengine.prev`。

## 调试开关

- `MATE_BS_PROFILE=1`：启用帧率探针；`MATE_BS_AUTO` / `MATE_BS_AUTO_OFF` 控制自动放大屏，`MATE_QUIT_AFTER` 控制自动退出秒数（需探针启用）。
- `MATE_DEBUG=1`：不透明调试背景；`MATE_AUTO_OPEN_SETTINGS=1` 自动打开设置页（同时隐含调试背景）。
- `MATE_SETTINGS_LOG=1`：输出设置页构建耗时与部分布局日志；`MATE_SETTINGS_SECTION=<key|index>`、`MATE_SETTINGS_THEME=light|dark`、`MATE_SETTINGS_DROPDOWN=...` 等用于自动化检查。
- `MATE_KWIN_X11_MOVE=0`：禁用 KWin 下的直接 X11 移动，回退到 KWin 脚本路径。
- `MATE_SHAPE_THROTTLE_MS` / `MATE_SHAPE_THROTTLE_BS_MS` / `MATE_INPUT_POLL_MS`：遮罩与输入轮询节流参数（保留原有默认值）。

## 已知限制与后续方向

- 启动尖峰已从"脚本开销"里摘掉（见上节：到宠物出现 1.94 s → 1.23 s）；剩下的 1.0–1.2 s 全部在引擎内部：约 0.27 s 引擎/Mono 初始化、约 0.47 s 场景反序列化与 `Awake`、约 0.3 s 首帧渲染。想再往下压需要构建侧改动（例如把不立即使用的 UI/配件拆成首帧之后再加载的场景或 AssetBundle，或用 Instrumentation 构建逐个测场景脚本的 `Awake` 耗时），本轮未做。
- 旧脚本的首帧尖峰记录（约 0.4–0.9 秒）中，约 0.7 秒其实是 `launch.sh` 自身开销，已被本轮消除。
- CPU 稳态约 15% 对一个 30 FPS 的 Unity 桌宠仍偏高；剩余热点可用 Unity Profiler / Linux `perf` 进一步定位（主线程约 5%，Job.Worker 约 5%）。
- 内存中约 490 MB 匿名占用主要来自解压后的资源与 Unity 引擎；如需继续压缩，需要逐项审计资源包（纹理、动画、插件）。
- 设置页大分区首次构建仍需 2–3 ms，已完成懒加载；如果未来增加更多控件，可考虑进一步分块构建。
- 自动 XTest 鼠标点击在当前 XWayland 会话中不能可靠送达窗口，因此鼠标点击类交互主要靠调试开关与代码审查验证；键盘 Esc、窗口移动、截图均已实测。

## 代码/资源清理记录（2026-12-22）

目标：在不破坏功能的前提下尽量精简代码。先说结论——**无法删掉“一半代码”**：仓库 C# 共 226,881 行，其中 VRM/VRM10/UniGLTF 运行时约 54.6%、Poiyomi/lilToon/kage/Mochie 着色器约 26.6%，合计 81% 是“不破坏功能”必须保留的第三方底座；项目自有代码仅约 18.5%。删掉一半行数只能整块移除 VRM 加载或着色器，等于破坏功能。

实际执行（三重门槛：GUID 图 + 类名/字符串全库检索 + 构建验证）：

- 删除 4 个确认死代码文件：`KeyBindHandler.cs`、`ImageSizeFixer.cs`、`AnimatorParameterHelper.cs`、空的 `MEValueChangerEditor.cs`（全库 GUID、类名、反射/AddComponent 均无引用）。
- 删除明显未用的示例资源（GUID/字符串均 0 外部引用、且不在构建场景内）：`UMotionExamples/`（22 MB）、`UniGLTF/Runtime/Scenes/`（LookDev 示例场景 5.8 MB）、`StandaloneFileBrowser/Sample/`、`VRM/MToon/Samples/`、Poiyomi `Presets/Examples`、ThryEditor `Examples`、`VRM10/Runtime/Scenes/`。
- 合计删除 152 个文件（含 .meta），Assets 约 −30 MB，C# 由 226,417 行降至 225,703 行（−714 行）。

验证：

- `./build.sh ~/build/mateengine-verify` 成功，产物 **204.0 MB**（与清理前 203.3 MB 基本一致——示例资源本就不入构建）。
- 运行冒烟 15 s：模型 `DEFAULT AVATAR (VRMModel)` 正常加载，稳态 **30.0 FPS**、p95 33.3 ms、hitches 0，`QUIT` 正常，无脚本异常（仅环境类 DPI/PulseAudio 告警）。
- 构建自动改写的 lilToon `lts*.shader` 与 `Thry/*.txt` 已 `git checkout HEAD --` 还原，最终工作树仅剩本次删除。
