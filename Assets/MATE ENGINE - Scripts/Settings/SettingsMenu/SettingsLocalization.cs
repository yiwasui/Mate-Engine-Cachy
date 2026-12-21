using System;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.TextCore.LowLevel;

/// <summary>
/// Small locale-aware label helpers for values that are generated in code rather than by a
/// LocalizeStringEvent (graphics quality, particle theme, screensaver timeout, etc.).
/// </summary>
public static class SettingsLocalization
{
    private static Font chineseLegacyFont;
    private static TMP_FontAsset dynamicFallback;
    private static bool fontsInitialized;


    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InitFonts()
    {
        EnsureFonts();
    }

    /// <summary>
    /// Noto Sans SC with a dynamic glyph atlas. The settings page previously used a static
    /// subset of Noto Sans SC and some labels (and the legacy UnityEngine.UI.Text controls on
    /// the dance page) had no glyphs for newly added copy. This font fills those gaps at runtime.
    /// </summary>
    public static TMP_FontAsset ChineseTmpFont
    {
        get
        {
            EnsureFonts();
            return dynamicFallback;
        }
    }

    public static Font ChineseLegacyFont
    {
        get
        {
            EnsureFonts();
            return chineseLegacyFont;
        }
    }

    public static void EnsureFonts()
    {
        if (fontsInitialized) return;
        fontsInitialized = true;

        chineseLegacyFont = Resources.Load<Font>("Fonts/NotoSansSC-Medium");
        if (chineseLegacyFont == null)
        {
            Debug.LogWarning("[SettingsLocalization] Fonts/NotoSansSC-Medium not found in Resources.");
            return;
        }

        try
        {
            // A 2048 atlas (4 MB instead of 16 MB) is plenty for the visible UI; multi-atlas mode
            // adds another page on demand only when a very glyph-heavy panel is shown.
            // 48 px SDF is still crisp for the 14-28 px UI labels and needs ~40% less glyph
            // rasterization work (which showed up as the first-open hitch) than 64 px.
            dynamicFallback = TMP_FontAsset.CreateFontAsset(chineseLegacyFont, 48, 8, GlyphRenderMode.SDFAA, 2048, 2048,
                AtlasPopulationMode.Dynamic, true);
            if (dynamicFallback != null)
            {
                dynamicFallback.name = "Noto Sans SC Dynamic";
                dynamicFallback.isMultiAtlasTexturesEnabled = true;
                var fallbacks = TMP_Settings.fallbackFontAssets;
                if (fallbacks != null && !fallbacks.Contains(dynamicFallback)) fallbacks.Add(dynamicFallback);
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[SettingsLocalization] Failed to create Noto Sans SC fallback: " + e);
        }
    }

    public static bool IsChinese
    {
        get
        {
            var locale = LocalizationSettings.SelectedLocale;
            if (locale == null) return false;
            string code = locale.Identifier.Code;
            return !string.IsNullOrEmpty(code) && code.StartsWith("zh", System.StringComparison.OrdinalIgnoreCase);
        }
    }

    public static string Tr(string english, string chinese)
    {
        return IsChinese ? chinese : english;
    }

    public static readonly string[] QualityEnglish = { "ULTRA", "VERY HIGH", "HIGH", "NORMAL", "LOW" };
    public static readonly string[] QualityChinese = { "极高", "很高", "高", "中", "低" };

    public static string Quality(int index)
    {
        if (index < 0 || index >= QualityEnglish.Length) return string.Empty;
        return IsChinese ? QualityChinese[index] : QualityEnglish[index];
    }

    public static string ParticleTheme(string id)
    {
        if (!IsChinese) return id;
        switch (id)
        {
            case "Standard": return "效果:默认";
            case "Galaxy": return "效果:星空";
            default: return id;
        }
    }

    public static readonly string[] TimeoutEnglish =
    {
        "30s", "1 min", "5 min", "15 min", "30 min", "45 min", "1 h", "1.5 h", "2 h", "2.5 h", "3 h"
    };

    public static readonly string[] TimeoutChinese =
    {
        "30s", "1 分钟", "5 分钟", "15 分钟", "30 分钟", "45 分钟", "1 小时", "1.5 小时", "2 小时", "2.5 小时", "3 小时"
    };

    public static string Timeout(int index)
    {
        if (index < 0 || index >= TimeoutEnglish.Length) return string.Empty;
        return IsChinese ? TimeoutChinese[index] : TimeoutEnglish[index];
    }
}
