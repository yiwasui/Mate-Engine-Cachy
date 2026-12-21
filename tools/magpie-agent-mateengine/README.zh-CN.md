# magpie-agent-mateengine

[English](README.md) | **简体中文**

一个 [Magpie](https://github.com/yetone/magpie) agent 插件，将 **Mate Engine** 加入 Magpie 的 Agents 页面。在 Magpie 中选择模型后，插件会将其写入 Mate Engine 的 `ai.json`；Mate Engine 随后通过 Magpie 的 OpenAI 兼容网关进行对话。

Mate Engine 是一个 Unity 桌面宠物。本插件面向带有模块化 AI 客户端（`MateEngine.AI` 模块）的 Linux 移植版；该版本读取 `ai.json`，而不是写死本地 Ollama 端点。

## 安装

从 GitHub 安装（仓库带 `magpie-plugin` topic）：

```sh
magpie plugin add github:yiwasui/magpie-agent-mateengine
```

或从本地检出安装：

```sh
magpie plugin add ./magpie-agent-mateengine
```

然后打开 **Magpie → Agents**，选择 **Mate Engine**，再选择模型。Magpie 的模型选择器中，模型 id 形如 `provider/model` 或 `group/<id>`；选中的 id 会写入 `ai.json`。

## 工作原理

插件这样声明 Mate Engine：

```js
{
  id: "mateengine",
  name: "Mate Engine",
  dir: "~/.local/opt/mateengine",
  config: "~/.config/unity3d/Shinymoon/MateEngineX/ai.json",
  format: "json",
  model: "model",
  ua: ["UnityPlayer"],
}
```

点击 **Connect** 时，Magpie 会向 `~/.config/unity3d/Shinymoon/MateEngineX/ai.json` 写入：

```json
{
  "baseUrl": "http://127.0.0.1:3425/v1",
  "apiKey": "magpie-mateengine",
  "model": "group/auto-deepseek-v4-1-flash-1017"
}
```

其中 `baseUrl` 和 `apiKey` 来自 `connect({ gateway })`；`model` 是在 Magpie 中选择的模型。

点击 **Disconnect** 时，Magpie 会把由它写入的键恢复为之前的值（若这些键原本不存在则删除）。你手动添加到 `ai.json` 的其他键会被保留。

Mate Engine 每条消息都会重新读取 `ai.json`，因此切换模型无需重启。`apiKey` 是 Magpie 为 agent 生成本地网关密钥，不是供应商 API key；供应商凭据始终保存在 Magpie 内。

## 要求

- 支持 agent 插件的 Magpie（本插件基于 0.1.6651 开发）。
- 带有 OpenAI 兼容 AI 模块（读取 `ai.json` 的 `MateEngine.AI` 模块）的 Mate Engine 构建。上游只支持本地 Ollama 的构建不会读取 `ai.json`。个人改动层见 [Mate-Engine-Cachy](https://github.com/yiwasui/Mate-Engine-Cachy)。

## 文件

- `package.json` —— npm 元数据，含 `"magpie": {"agent": "./mateengine.agent.js"}`。
- `mateengine.agent.js` —— agent 描述与 `connect()` 映射，运行在 Magpie 的 moejs 运行时中。

## 许可证

MIT
