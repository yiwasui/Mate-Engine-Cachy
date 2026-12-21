// Magpie agent plugin for Mate Engine (the Unity desktop pet, Linux port).
//
// Mate Engine ships a small OpenAI-compatible AI client. Its connection
// settings live in `~/.config/unity3d/Shinymoon/MateEngineX/ai.json`
// (Unity's persistentDataPath) and are re-read for every message, so a model
// picked here takes effect on the next message without restarting the app.
//
// This module is loaded by Magpie's agent runtime (moejs), not Node.js or Bun:
// there are no Node APIs, imports are limited to files in this plugin, and
// `connect()` runs without I/O. Keep it a pure mapping.
//
// Deliberately no `main`/`exports` in package.json: a file referenced by
// `magpie.agent` is loaded as an agent. Adding `main` would make Magpie load
// it as a provider plugin too and call every export as a plugin hook.

export const agent = {
  id: "mateengine",
  name: "Mate Engine",
  // The installed Linux port. Used by Magpie to tell whether the app is
  // installed; Mate Engine is a GUI app, so there is no useful CLI probe.
  dir: "~/.local/opt/mateengine",
  // Dedicated AI config file written by Mate Engine and by this plugin.
  // It is not settings.json, so Magpie-written keys survive the game saving
  // its own settings.
  config: "~/.config/unity3d/Shinymoon/MateEngineX/ai.json",
  format: "json",
  // Model id is written to the `model` key, e.g.
  // "group/auto-deepseek-v4-1-flash-1017" or "provider/model".
  model: "model",
  // Mate Engine's UnityWebRequest default User-Agent. Once connected the
  // bearer key attributes requests, but this also recognises unauthenticated
  // requests in Magpie's usage log.
  ua: ["UnityPlayer"],
  notice:
    "Mate Engine reads ai.json for every message, so a new model applies on the next message; no restart needed. / Mate Engine 每条消息都会重新读取 ai.json，切换模型后下一条消息即生效，无需重启。",
}

// Magpie writes the returned keys into ai.json. On Disconnect it restores or
// removes only the keys it wrote here (baseUrl, apiKey) and the picked model.
export function connect({ gateway }) {
  return {
    baseUrl: gateway.v1,
    apiKey: gateway.key,
  }
}
