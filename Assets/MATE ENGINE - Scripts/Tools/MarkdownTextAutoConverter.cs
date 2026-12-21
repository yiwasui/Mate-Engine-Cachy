using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;

[DisallowMultipleComponent]
public class MarkdownTextAutoConverter : MonoBehaviour
{
    [Header("General")]
    [Range(1, 60)] public int updateEveryXFrames = 10;
    private int frameCounter;

    [Header("Headings")]
    public bool enableHeadingColors = true;
    [Range(30, 200)] public int heading1Size = 60;
    [Range(30, 200)] public int heading2Size = 50;
    [Range(30, 200)] public int heading3Size = 40;
    public Color heading1Color = new(1f, 0.6f, 0.95f);
    public Color heading2Color = new(0.3f, 1f, 1f);
    public Color heading3Color = new(0.9f, 0.9f, 1f);

    [Header("Bold")]
    public bool enableBoldColor = false;
    public Color boldColor = Color.white;

    [Header("Italic")]
    public bool enableItalicColor = false;
    public Color italicColor = Color.white;

    [Header("Strikethrough")]
    public bool enableStrikeColor = false;
    public Color strikeColor = Color.gray;

    private readonly Dictionary<Text, string> rawText = new();
    private readonly Dictionary<Text, Color> baseTextColor = new();
    private readonly Dictionary<TMP_Text, string> rawTmpText = new();
    private readonly Dictionary<TMP_Text, Color> baseTmpColor = new();
    private struct ParseState
    {
        public string Raw;
        public string Output;
        public int Theme;
    }
    private readonly Dictionary<Text, ParseState> parsedText = new();
    private readonly Dictionary<TMP_Text, ParseState> parsedTmpText = new();
    private int themeVersion = 1;

    private static readonly Regex h3 = new(@"^### (.+)$", RegexOptions.Multiline | RegexOptions.Compiled);
    private static readonly Regex h2 = new(@"^## (.+)$", RegexOptions.Multiline | RegexOptions.Compiled);
    private static readonly Regex h1 = new(@"^# (.+)$", RegexOptions.Multiline | RegexOptions.Compiled);
    private static readonly Regex boldItalic = new(@"\*\*\*(.+?)\*\*\*", RegexOptions.Compiled);
    private static readonly Regex bold = new(@"\*\*(.+?)\*\*", RegexOptions.Compiled);
    private static readonly Regex italic = new(@"\*(.+?)\*", RegexOptions.Compiled);
    private static readonly Regex strike = new(@"~~(.+?)~~", RegexOptions.Compiled);

    private float lastHue = -2f, lastSat = -2f;

    void OnEnable()
    {
        frameCounter = 0;
        lastHue = lastSat = -2f;
        themeVersion++;
    }

    void Update()
    {
        float h, s;
        bool hasTheme = TryGetHueSat(out h, out s);
        bool hueChanged = hasTheme && (Mathf.Abs(lastHue - h) > 0.0005f || Mathf.Abs(lastSat - s) > 0.0005f);

        if (hueChanged)
        {
            lastHue = h;
            lastSat = s;
            themeVersion++;
            ConvertAllNow();
            frameCounter = 0;
            return;
        }

        frameCounter++;
        if (frameCounter % updateEveryXFrames == 0)
        {
            ConvertAllNow();
            frameCounter = 0;
        }
    }

    public void ConvertAllNow()
    {
        var texts = GetComponentsInChildren<Text>(true);
        var tmpTexts = GetComponentsInChildren<TMP_Text>(true);

        CleanupDictionaries();

        for (int i = 0; i < texts.Length; i++)
        {
            var t = texts[i];
            if (t == null) continue;
            t.supportRichText = true;

            if (!baseTextColor.ContainsKey(t)) baseTextColor[t] = t.color;

            string current = t.text ?? "";
            if (!rawText.TryGetValue(t, out var raw)) raw = current;
            bool hasCache = parsedText.TryGetValue(t, out var cache);
            // Our own output is cached. Anything else in the text field was written externally and
            // is therefore treated as new raw text (never strip literal "<b>" etc. from user input).
            if (!hasCache || current != cache.Output)
            {
                raw = current;
                rawText[t] = raw;
            }

            if (hasCache && cache.Theme == themeVersion && cache.Raw == raw && cache.Output == current)
            {
                t.color = HueShiftColor(baseTextColor[t]);
                continue;
            }

            string parsed = ParseMarkdown(raw, false);
            if (t.text != parsed) t.text = parsed;
            parsedText[t] = new ParseState { Raw = raw, Output = parsed, Theme = themeVersion };
            t.color = HueShiftColor(baseTextColor[t]);
        }

        for (int i = 0; i < tmpTexts.Length; i++)
        {
            var t = tmpTexts[i];
            if (t == null || !t.isActiveAndEnabled) continue;
            // Only chat bubble texts are handled here; leave all other TMP UI untouched.
            if (t.GetComponent<LLMUnitySamples.ChatBubbleTextTag>() == null) continue;
            if (t.GetComponentInParent<TMP_InputField>() != null) continue; // don't rewrite what the user is typing
            t.richText = true;

            if (!baseTmpColor.ContainsKey(t)) baseTmpColor[t] = t.color;

            string current = t.text ?? "";
            if (!rawTmpText.TryGetValue(t, out var raw)) raw = current;
            bool hasCache = parsedTmpText.TryGetValue(t, out var cache);
            if (!hasCache || current != cache.Output)
            {
                raw = current;
                rawTmpText[t] = raw;
            }

            if (hasCache && cache.Theme == themeVersion && cache.Raw == raw && cache.Output == current)
            {
                t.color = HueShiftColor(baseTmpColor[t]);
                continue;
            }

            string parsed = ParseMarkdown(raw, true);
            if (t.text != parsed) t.text = parsed;
            parsedTmpText[t] = new ParseState { Raw = raw, Output = parsed, Theme = themeVersion };
            t.color = HueShiftColor(baseTmpColor[t]);
        }
    }

    private void CleanupDictionaries()
    {
        if (rawText.Count > 0 || baseTextColor.Count > 0)
        {
            var toRemove = new List<Text>();
            foreach (var kv in rawText) if (kv.Key == null) toRemove.Add(kv.Key);
            foreach (var t in toRemove) rawText.Remove(t);
            toRemove.Clear();
            foreach (var kv in baseTextColor) if (kv.Key == null) toRemove.Add(kv.Key);
            foreach (var t in toRemove) baseTextColor.Remove(t);
            toRemove.Clear();
            foreach (var kv in parsedText) if (kv.Key == null) toRemove.Add(kv.Key);
            foreach (var t in toRemove) parsedText.Remove(t);
        }
        if (rawTmpText.Count > 0 || baseTmpColor.Count > 0)
        {
            var toRemove = new List<TMP_Text>();
            foreach (var kv in rawTmpText) if (kv.Key == null) toRemove.Add(kv.Key);
            foreach (var t in toRemove) rawTmpText.Remove(t);
            toRemove.Clear();
            foreach (var kv in baseTmpColor) if (kv.Key == null) toRemove.Add(kv.Key);
            foreach (var t in toRemove) baseTmpColor.Remove(t);
            toRemove.Clear();
            foreach (var kv in parsedTmpText) if (kv.Key == null) toRemove.Add(kv.Key);
            foreach (var t in toRemove) parsedTmpText.Remove(t);
        }
    }

    public void AppendText(Text target, string appendStr)
    {
        if (target == null) return;

        if (!baseTextColor.ContainsKey(target))
            baseTextColor[target] = target.color;

        // 尝试获取缓存的原始文本
        if (!rawText.TryGetValue(target, out var raw))
        {
            string current = target.text == "..." ? "" : (target.text ?? "");
            raw = current;
        }
        else if (raw == "...")
        {
            // 如果缓存的是占位符，重置为空
            raw = "";
        }

        // 追加新字符
        raw += appendStr;
        rawText[target] = raw;

        // 直接解析并赋值，绕过 ConvertAllNow 的防覆盖冲突
        string parsed = ParseMarkdown(raw, false);
        target.text = parsed;
        parsedText[target] = new ParseState { Raw = raw, Output = parsed, Theme = themeVersion };
        target.color = HueShiftColor(baseTextColor[target]);
    }

    public void AppendText(TMP_Text target, string appendStr)
    {
        if (target == null) return;

        if (!baseTmpColor.ContainsKey(target))
            baseTmpColor[target] = target.color;

        if (!rawTmpText.TryGetValue(target, out var raw))
        {
            string current = target.text == "..." ? "" : (target.text ?? "");
            raw = current;
        }
        else if (raw == "...")
        {
            raw = "";
        }

        raw += appendStr;
        rawTmpText[target] = raw;

        string parsed = ParseMarkdown(raw, true);
        target.text = parsed;
        parsedTmpText[target] = new ParseState { Raw = raw, Output = parsed, Theme = themeVersion };
        target.color = HueShiftColor(baseTmpColor[target]);
    }

    /// <summary>
    /// Legacy UnityEngine.UI.Text cannot lay out non-BMP characters (emoji, surrogate pairs):
    /// missing glyphs make Unity 6.5 corrupt the line advance so glyphs overlap. Drop them from
    /// legacy display text (saved history keeps the original content).
    /// </summary>
    public static string SanitizeForLegacyText(string input)
    {
        if (string.IsNullOrEmpty(input)) return input;
        var sb = new StringBuilder(input.Length);
        for (int i = 0; i < input.Length; i++)
        {
            char c = input[i];
            if (char.IsHighSurrogate(c))
            {
                if (i + 1 < input.Length && char.IsLowSurrogate(input[i + 1])) i++;
                continue;
            }
            if (char.IsLowSurrogate(c)) continue;
            if (c == '\uFE0E' || c == '\uFE0F' || c == '\u200D') continue;
            sb.Append(c);
        }
        return sb.ToString();
    }

    /// <summary>
    /// Prepare text for TextMeshPro: keep single-codepoint emoji (rendered by the sprite asset),
    /// drop variation selectors / ZWJ / skin-tone modifiers / regional indicators that the
    /// per-codepoint sprite atlas cannot render.
    /// </summary>
    public static string SanitizeForTmpText(string input)
    {
        if (string.IsNullOrEmpty(input)) return input;
        var sb = new StringBuilder(input.Length);
        for (int i = 0; i < input.Length; i++)
        {
            char c = input[i];
            if (char.IsHighSurrogate(c) && i + 1 < input.Length && char.IsLowSurrogate(input[i + 1]))
            {
                int cp = char.ConvertToUtf32(c, input[i + 1]);
                i++;
                if (cp == 0x200D) continue;
                if (cp >= 0x1F3FB && cp <= 0x1F3FF) continue; // skin tone modifiers
                if (cp >= 0x1F1E6 && cp <= 0x1F1FF) continue; // regional indicators (flags)
                if (cp >= 0xE0000 && cp <= 0xE007F) continue; // tag chars
                if (cp >= 0x10000)
                {
                    sb.Append(c);
                    sb.Append(input[i]);
                    continue;
                }
            }
            if (char.IsSurrogate(c)) continue;
            if (c == '\uFE0E' || c == '\uFE0F' || c == '\u200D' || c == '\u20E3') continue;
            sb.Append(c);
        }
        return sb.ToString();
    }

    /// <summary>
    /// Keep literal angle brackets in user-authored text from being consumed as TMP rich text
    /// tags. Each '<' is wrapped in a tiny noparse segment so it renders as typed.
    /// </summary>
    public static string EscapeRichText(string input)
    {
        if (string.IsNullOrEmpty(input) || input.IndexOf('<') < 0) return input;
        return input.Replace("<", "<noparse><</noparse>");
    }

    private string ParseMarkdown(string input, bool forTmp)
    {
        if (string.IsNullOrEmpty(input)) return "";
        input = forTmp ? SanitizeForTmpText(input) : SanitizeForLegacyText(input);

        Color h1C = HueShiftColor(heading1Color);
        Color h2C = HueShiftColor(heading2Color);
        Color h3C = HueShiftColor(heading3Color);
        Color boldC = HueShiftColor(boldColor);
        Color italicC = HueShiftColor(italicColor);
        Color strikeC = HueShiftColor(strikeColor);

        string text = input;

        if (enableHeadingColors)
        {
            if (forTmp)
            {
                // TMP uses absolute/additive sizes; keep headings colored + bold.
                text = h3.Replace(text, $"<color={ColorToHex(h3C)}><b>$1</b></color>");
                text = h2.Replace(text, $"<color={ColorToHex(h2C)}><b>$1</b></color>");
                text = h1.Replace(text, $"<color={ColorToHex(h1C)}><b>$1</b></color>");
            }
            else
            {
                text = h3.Replace(text, $"<color={ColorToHex(h3C)}><size={heading3Size}%><b>$1</b></size></color>");
                text = h2.Replace(text, $"<color={ColorToHex(h2C)}><size={heading2Size}%><b>$1</b></size></color>");
                text = h1.Replace(text, $"<color={ColorToHex(h1C)}><size={heading1Size}%><b>$1</b></size></color>");
            }
        }
        else
        {
            if (forTmp)
            {
                text = h3.Replace(text, "<b>$1</b>");
                text = h2.Replace(text, "<b>$1</b>");
                text = h1.Replace(text, "<b>$1</b>");
            }
            else
            {
                text = h3.Replace(text, $"<size={heading3Size}%><b>$1</b></size>");
                text = h2.Replace(text, $"<size={heading2Size}%><b>$1</b></size>");
                text = h1.Replace(text, $"<size={heading1Size}%><b>$1</b></size>");
            }
        }

        text = boldItalic.Replace(text, $"<b><i>$1</i></b>");
        text = enableBoldColor
            ? bold.Replace(text, $"<color={ColorToHex(boldC)}><b>$1</b></color>")
            : bold.Replace(text, "<b>$1</b>");
        text = enableItalicColor
            ? italic.Replace(text, $"<color={ColorToHex(italicC)}><i>$1</i></color>")
            : italic.Replace(text, "<i>$1</i>");
        text = enableStrikeColor
            ? strike.Replace(text, $"<color={ColorToHex(strikeC)}><s>$1</s></color>")
            : strike.Replace(text, "<s>$1</s>");

        return text;
    }

    private Color HueShiftColor(Color original)
    {
        float h, s;
        if (!TryGetHueSat(out h, out s)) return original;
        Color.RGBToHSV(original, out float hh, out float ss, out float vv);
        hh = (hh + h) % 1f;
        ss = Mathf.Clamp01(ss * s);
        Color result = Color.HSVToRGB(hh, ss, vv);
        result.a = original.a;
        return result;
    }

    private bool TryGetHueSat(out float h, out float s)
    {
        h = 0f; s = 1f;
        if (ThemeManager.Instance != null)
        {
            h = ThemeManager.Instance.hue;
            s = ThemeManager.Instance.saturation;
            return true;
        }
        return false;
    }

    private static string ColorToHex(Color c) => $"#{ColorUtility.ToHtmlStringRGB(c)}";
}
