using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

/// <summary>
/// Fills in the remaining hard-coded English labels of the smaller engine panels (blendshapes,
/// dance player, clothes, chat engine picker, avatar library, mods, welcome, ...). Most of the
/// project already uses the localization tables; these few labels predate them. The pass only
/// touches exact known strings and leaves dynamic/user content alone.
/// </summary>
[DefaultExecutionOrder(1100)]
public class EngineUiLocalization : MonoBehaviour
{
    private sealed class Entry
    {
        public string english;
        public string chinese;
        public Font originalFont;
        public TMP_FontAsset originalTmpFont;
    }

    private static readonly Dictionary<string, string> Table = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        { "BLENDSHAPES", "表情" },
        { "Play a Custom Dance File!", "播放自定义舞蹈文件!" },
        { "Search song title...", "搜索歌曲标题..." },
        { "HEAD DRESS", "头饰" },
        { "LONG SLEEVE", "长袖" },
        { "DRESS", "连衣裙" },
        { "VOL.", "音量" },
        { "DANCE PLAYER", "舞蹈播放器" },

        { "Clothes 1", "服装 1" },
        { "Clothes 2", "服装 2" },
        { "Clothes 3", "服装 3" },
        { "Clothes 4", "服装 4" },
        { "Clothes 5", "服装 5" },
        { "Clothes 6", "服装 6" },
        { "Clothes 7", "服装 7" },
        { "Clothes 8", "服装 8" },

        { "LLMUnity (Default)", "LLMUnity (默认)" },
        { "Ollama (Experimental)", "Ollama (实验性)" },

        { "GO BACK", "返回" },
        { "BACK", "返回" },
        { "SKIP", "跳过" },
        { "FINISH", "完成" },
        { "NEXT", "下一步" },
        { "RESET", "重置" },
        { "MODELS", "模型" },

        { "Remove", "移除" },
        { "Load", "加载" },
        { "UPLOAD", "上传" },
        { "ADD", "添加" },
        { "LOAD MOD", "加载模组" },
        { "MOD_NAME", "模组名" },
        { "Uploading...", "上传中..." },
        { "Uploading", "上传中..." },

        { "Name: Avatar Name", "名字: 头像名字" },
        { "Author: Name", "作者: 名字" },
        { "Version: 1.5", "版本: 1.5" },
        { "Format: VRM0.X", "格式: VRM0.X" },
        { "Polygons: 100000", "多边形: 100000" },
        { "VRM: 0.X", "VRM: 0.X" },
        { "Bones: Check", "骨骼: 检查" },
        { "Polys: 00000000", "面数: 00000000" },
        { "MEV: 0.0.0", "MEV: 0.0.0" },

        { "UNSUPPORTED - GO TO USE WINDOWS", "不支持 - 请使用 Windows 版" },
        { "INFORMATION", "信息" },
        { "ULTRA", "极高" },
        { "VERY HIGH", "很高" },
        { "HIGH", "高" },
        { "NORMAL", "中" },
        { "LOW", "低" },
        { "STANDARD", "默认" },
        { "GALAXY", "星空" },
        { "OLLAMA MODEL", "Ollama 模型" },
        { "CONTEXT LENGTH", "上下文长度" },
        { "DEV DEBUGGING", "开发调试" },
        { "Debug AWH BaseOffSet", "AWH 偏移" },
        { "Debug AWH BaseScale", "AWH 缩放" },
        { "DEBUG ENABLE SLEEP (30 SEC)", "调试：30s 后待机" },

        { "Author: Unknown", "作者: 未知" },
        { "Type: Unknown", "类型: 未知" },
        { "Type: Unity3D", "类型: Unity3D" },
        { "Type: Dance", "类型: 舞蹈" },
        { "Format: Built-in", "格式: 内置" },
    };

    private readonly Dictionary<TMP_Text, Entry> managed = new Dictionary<TMP_Text, Entry>();
    private readonly Dictionary<Text, Entry> managedLegacy = new Dictionary<Text, Entry>();
    private float nextScan;
    private Transform root;
    private Transform settingsCanvasRoot;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
        {
            if (t.name != "SettingsMenuCanvas") continue;
            var parent = t.parent;
            if (parent == null) return;
            var loc = parent.GetComponent<EngineUiLocalization>();
            if (loc == null) loc = parent.gameObject.AddComponent<EngineUiLocalization>();
            loc.settingsCanvasRoot = t;
            return;
        }
    }

    private void OnEnable()
    {
        root = transform;
        if (settingsCanvasRoot == null) settingsCanvasRoot = transform.Find("SettingsMenuCanvas");
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
        nextScan = 0f;
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
    }

    private void OnLocaleChanged(UnityEngine.Localization.Locale locale)
    {
        Scan();
    }

    private void Update()
    {
        if (Time.unscaledTime < nextScan) return;
        nextScan = Time.unscaledTime + 1.0f;
        Scan();
    }

    private void Scan()
    {
        if (root == null) root = transform;
        PruneDestroyed();
        bool chinese = SettingsLocalization.IsChinese;
        // The legacy scene UI under the settings canvas (640+ inactive objects) is skipped while
        // the new runtime settings page is closed; scanning it every tick was pure allocation.
        bool includeInactive = settingsCanvasRoot == null || settingsCanvasRoot.gameObject.activeInHierarchy;
        var texts = root.GetComponentsInChildren<TMP_Text>(includeInactive);
        for (int i = 0; i < texts.Length; i++)
        {
            var text = texts[i];
            if (text == null) continue;
            if (IsSettingsV2(text.transform)) continue;
            if (text.GetComponentInParent<TMP_InputField>() != null) continue;
            if (IsChatBubble(text.transform)) continue;

            if (managed.TryGetValue(text, out var entry))
            {
                if (!SameEnglish(text.text, entry.english) && text.text != entry.chinese)
                {
                    managed.Remove(text);
                    continue;
                }
                string desired = chinese ? entry.chinese : entry.english;
                if (text.text != desired) text.text = desired;
                if (chinese)
                {
                    var cjk = SettingsLocalization.ChineseTmpFont;
                    if (cjk != null && text.font != cjk) text.font = cjk;
                }
                else if (entry.originalTmpFont != null && text.font != entry.originalTmpFont)
                {
                    text.font = entry.originalTmpFont;
                }
                continue;
            }

            if (text.text == null) continue;
            if (Table.TryGetValue(text.text, out string localized))
            {
                entry = new Entry { english = text.text, chinese = localized, originalTmpFont = text.font };
                managed[text] = entry;
                if (chinese)
                {
                    var cjk = SettingsLocalization.ChineseTmpFont;
                    if (cjk != null && text.font != cjk) text.font = cjk;
                    text.text = localized;
                }
            }
        }

        var legacy = root.GetComponentsInChildren<Text>(includeInactive);
        for (int i = 0; i < legacy.Length; i++)
        {
            var text = legacy[i];
            if (text == null) continue;
            if (IsSettingsV2(text.transform)) continue;
            if (IsChatBubble(text.transform)) continue;
            var input = text.GetComponentInParent<InputField>();
            if (input != null && input.textComponent == text) continue;
            if (managedLegacy.TryGetValue(text, out var entry))
            {
                if (!SameEnglish(text.text, entry.english) && text.text != entry.chinese)
                {
                    managedLegacy.Remove(text);
                    continue;
                }
                string desired = chinese ? entry.chinese : entry.english;
                if (text.text != desired) text.text = desired;
                if (chinese)
                {
                    var cjk = SettingsLocalization.ChineseLegacyFont;
                    if (cjk != null && text.font != cjk) text.font = cjk;
                }
                else if (entry.originalFont != null && text.font != entry.originalFont)
                {
                    text.font = entry.originalFont;
                }
                continue;
            }
            if (string.IsNullOrEmpty(text.text)) continue;
            if (Table.TryGetValue(text.text, out string localized))
            {
                entry = new Entry { english = text.text, chinese = localized, originalFont = text.font };
                managedLegacy[text] = entry;
                if (chinese)
                {
                    var cjk = SettingsLocalization.ChineseLegacyFont;
                    if (cjk != null && text.font != cjk) text.font = cjk;
                    text.text = localized;
                }
            }
        }

    }

    private static bool IsChatBubble(Transform t)
    {
        for (; t != null; t = t.parent)
        {
            if (t.name == "Chat Bubbles" || t.name == "ChatMessages") return true;
        }
        return false;
    }

    private static bool IsSettingsV2(Transform t)
    {
        for (; t != null; t = t.parent)
        {
            if (t.name == "SettingsV2Root") return true;
        }
        return false;
    }

    private void PruneDestroyed()
    {
        if (managed.Count + managedLegacy.Count < 128) return;
        var deadTmp = new List<TMP_Text>();
        foreach (var key in managed.Keys) if (key == null) deadTmp.Add(key);
        foreach (var key in deadTmp) managed.Remove(key);
        var deadLegacy = new List<Text>();
        foreach (var key in managedLegacy.Keys) if (key == null) deadLegacy.Add(key);
        foreach (var key in deadLegacy) managedLegacy.Remove(key);
    }

    private static bool SameEnglish(string value, string english)
    {
        return string.Equals(value, english, StringComparison.OrdinalIgnoreCase);
    }
}
