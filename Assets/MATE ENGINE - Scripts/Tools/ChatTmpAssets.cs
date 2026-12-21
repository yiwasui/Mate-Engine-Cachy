using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore;
using UnityEngine.TextCore.LowLevel;

/// <summary>
/// Creates the TextMeshPro font (LXGW WenKai) and color emoji sprite asset at runtime for
/// the chat bubbles. Emoji atlas / map are generated into Assets/Resources (EmojiAtlas.png/.txt).
/// </summary>
public static class ChatTmpAssets
{
    public static TMP_FontAsset FontAsset { get; private set; }
    public static TMP_SpriteAsset EmojiAsset { get; private set; }
    static bool initialized;

    struct EmojiEntry
    {
        public uint CodePoint;
        public int X;
        public int Y;
        public int Width;
        public int Height;
    }

    public static void Initialize(Font fallbackFont = null)
    {
        if (initialized) return;
        initialized = true;

        Font sourceFont = Resources.Load<Font>("Fonts/LXGWWenKai-Regular");
        if (sourceFont == null) sourceFont = fallbackFont;

        if (sourceFont != null)
        {
            try
            {
                FontAsset = TMP_FontAsset.CreateFontAsset(sourceFont, 90, 9, GlyphRenderMode.SDFAA, 2048, 2048,
                    AtlasPopulationMode.Dynamic, true);
                if (FontAsset != null) FontAsset.name = "LXGW WenKai SDF";
            }
            catch (Exception e)
            {
                Debug.LogWarning("[ChatTmp] failed to create TMP font asset: " + e);
            }
        }
        else
        {
            Debug.LogWarning("[ChatTmp] no chat font found; bubbles will use the TMP default font");
        }

        // LXGW WenKai covers CJK and Latin but not every symbol, modifier letter or
        // script the model may use in kaomoji. Add Noto fallbacks so characters like
        // ✧ (U+2727), ˃/˂/ᴗ/ᵕ (IPA and modifier letters), ๑ (Thai) and و (Arabic)
        // render as glyphs instead of tofu boxes.
        AddFallbackFont("NotoSans-Regular");
        AddFallbackFont("NotoSansSymbols-Regular");
        AddFallbackFont("NotoSansSymbols2-Regular");
        AddFallbackFont("NotoSansThai-Regular");
        AddFallbackFont("NotoSansArabic-Regular");

        try
        {
            EmojiAsset = BuildEmojiAsset();
        }
        catch (Exception e)
        {
            Debug.LogWarning("[ChatTmp] failed to build emoji sprite asset: " + e);
        }
    }

    static void AddFallbackFont(string resourceName)
    {
        if (FontAsset == null) return;
        Font fallbackFont = Resources.Load<Font>("Fonts/" + resourceName);
        if (fallbackFont == null)
        {
            Debug.LogWarning("[ChatTmp] fallback font not found: " + resourceName);
            return;
        }
        try
        {
            TMP_FontAsset fallback = TMP_FontAsset.CreateFontAsset(fallbackFont, 90, 9,
                GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
            if (fallback == null) return;
            fallback.name = resourceName + " SDF";
            if (FontAsset.fallbackFontAssetTable == null)
                FontAsset.fallbackFontAssetTable = new List<TMP_FontAsset>();
            if (!FontAsset.fallbackFontAssetTable.Contains(fallback))
                FontAsset.fallbackFontAssetTable.Add(fallback);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[ChatTmp] failed to create fallback font asset " + resourceName + ": " + e);
        }
    }

    static TMP_SpriteAsset BuildEmojiAsset()
    {
        Texture2D atlas = Resources.Load<Texture2D>("EmojiAtlas");
        TextAsset map = Resources.Load<TextAsset>("EmojiAtlas");
        if (atlas == null || map == null)
        {
            Debug.LogWarning("[ChatTmp] EmojiAtlas.png/.txt not found in Resources; emoji disabled");
            return null;
        }

        atlas.filterMode = FilterMode.Bilinear;
        atlas.wrapMode = TextureWrapMode.Clamp;

        // The map coordinates are authored against the source image, but the texture importer may
        // have scaled it (non-power-of-two textures are resized to the nearest POT by default).
        // Scale the glyph rects to the actual texture size so emoji never sample the wrong cell.
        List<EmojiEntry> entries = ParseEmojiMap(map.text, out int mapWidth, out int mapHeight);
        if (entries.Count == 0)
        {
            Debug.LogWarning("[ChatTmp] EmojiAtlas.txt has no valid entries; emoji disabled");
            return null;
        }

        float scaleX = mapWidth > 0 ? (float)atlas.width / mapWidth : 1f;
        float scaleY = mapHeight > 0 ? (float)atlas.height / mapHeight : 1f;

        TMP_SpriteAsset asset = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
        asset.name = "ChatEmoji";

        // Mark the asset as already upgraded so UpdateLookupTables() does not run the legacy
        // spriteInfoList conversion (which would wipe the tables we are about to fill).
        PropertyInfo versionProp = typeof(TMP_Asset).GetProperty("version",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (versionProp != null) versionProp.SetValue(asset, "1.1.0", null);

        int atlasH = atlas.height;
        List<TMP_SpriteGlyph> glyphs = asset.spriteGlyphTable;
        List<TMP_SpriteCharacter> chars = asset.spriteCharacterTable;
        glyphs.Clear();
        chars.Clear();

        var seen = new HashSet<uint>();
        foreach (var entry in entries)
        {
            if (!seen.Add(entry.CodePoint)) continue;

            int x = Mathf.RoundToInt(entry.X * scaleX);
            int w = Mathf.Max(1, Mathf.RoundToInt(entry.Width * scaleX));
            int h = Mathf.Max(1, Mathf.RoundToInt(entry.Height * scaleY));
            int top = Mathf.RoundToInt(entry.Y * scaleY);
            int y = atlasH - top - h; // map y is measured from the top edge, TMP rects from the bottom

            if (x < 0 || y < 0 || x + w > atlas.width || y + h > atlasH) continue;

            uint index = (uint)glyphs.Count;
            // metrics: advance slightly wider than glyph, mostly above baseline so emoji sits
            // optically in line with CJK glyphs.
            GlyphMetrics metrics = new GlyphMetrics(w, h, 0f, h * 0.84f, w * 1.06f);
            GlyphRect rect = new GlyphRect(x, y, w, h);
            TMP_SpriteGlyph glyph = new TMP_SpriteGlyph(index, metrics, rect, 1f, 0);
            glyphs.Add(glyph);

            TMP_SpriteCharacter character = new TMP_SpriteCharacter(entry.CodePoint, glyph);
            character.name = entry.CodePoint.ToString("X4");
            character.scale = 1f;
            chars.Add(character);
        }

        if (chars.Count == 0)
        {
            Debug.LogWarning("[ChatTmp] no emoji glyphs could be created; emoji disabled");
            return null;
        }

        Shader shader = Shader.Find("TextMeshPro/Sprite");
        if (shader == null)
        {
            Debug.LogWarning("[ChatTmp] TextMeshPro/Sprite shader not found; emoji disabled");
            return null;
        }
        Material material = new Material(shader);
        material.name = "ChatEmoji Material";
        // TMP normally initializes these lazily in TMP_Text.Awake; this asset can be built first,
        // so make sure the shader property IDs exist before assigning the atlas texture.
        ShaderUtilities.GetShaderPropertyIDs();
        material.SetTexture(ShaderUtilities.ID_MainTex, atlas);

        asset.spriteSheet = atlas;
        asset.material = material;
        asset.UpdateLookupTables();

        if (scaleX != 1f || scaleY != 1f)
            Debug.Log($"[ChatTmp] emoji atlas rescaled from {mapWidth}x{mapHeight} to {atlas.width}x{atlas.height}");

        return asset;
    }

    /// <summary>Parses "codepoint x y width height" lines (hex codepoint, pixel coordinates).</summary>
    static List<EmojiEntry> ParseEmojiMap(string text, out int mapWidth, out int mapHeight)
    {
        var entries = new List<EmojiEntry>();
        var xs = new List<int>();
        var ys = new List<int>();
        var xSet = new HashSet<int>();
        var ySet = new HashSet<int>();
        int maxRight = 0, maxBottom = 0;

        foreach (string rawLine in text.Split('\n'))
        {
            string line = rawLine.Trim();
            if (line.Length == 0) continue;

            string[] p = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (p.Length < 5) continue; // skip malformed lines instead of failing the whole atlas

            if (!uint.TryParse(p[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint codePoint)) continue;
            if (!int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int x)) continue;
            if (!int.TryParse(p[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int y)) continue;
            if (!int.TryParse(p[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int w)) continue;
            if (!int.TryParse(p[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out int h)) continue;
            if (w <= 0 || h <= 0) continue;

            entries.Add(new EmojiEntry { CodePoint = codePoint, X = x, Y = y, Width = w, Height = h });
            if (xSet.Add(x)) xs.Add(x);
            if (ySet.Add(y)) ys.Add(y);
            maxRight = Math.Max(maxRight, x + w);
            maxBottom = Math.Max(maxBottom, y + h);
        }

        // Reconstruct the atlas canvas from the regular cell grid. Relying on the content extent
        // would be wrong because the right/bottom margin of the grid is empty.
        mapWidth = GridExtent(xs, maxRight);
        mapHeight = GridExtent(ys, maxBottom);
        return entries;
    }

    static int GridExtent(List<int> coordinates, int fallback)
    {
        if (coordinates.Count < 2) return fallback;

        coordinates.Sort();
        int pitch = int.MaxValue;
        for (int i = 1; i < coordinates.Count; i++)
        {
            int delta = coordinates[i] - coordinates[i - 1];
            if (delta > 0) pitch = Math.Min(pitch, delta);
        }

        if (pitch <= 0 || pitch == int.MaxValue) return fallback;
        return coordinates.Count * pitch;
    }
}
