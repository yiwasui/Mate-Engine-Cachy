using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

/// <summary>
/// Minimal settings page built at runtime. The old scene UI stays in the file only as the
/// data/logic source (handlers and the handful of special controls); its visuals are hidden
/// and replaced by a clean sidebar + content layout with light/dark themes.
/// </summary>
[DefaultExecutionOrder(1000)]
public class SettingsMenuLayout : MonoBehaviour
{
    // Panel geometry in canvas (reference) units.
    private const float PanelW = 620f;
    private const float PanelH = 520f;
    private const float PanelX = 390f;
    private const float PanelY = -10f;
    private const float MainW = 620f;
    // The inner page starts 10 px below the panel top and ends just above the footer row.
    private const float MainH = 437f;
    private const float MainY = 21.5f;

    private const float RowW = 426f;
    private const float ContentX = 176f;
    private const float ContentY = 62f;
    private const float ContentW = 426f;
    private const float ContentH = 363f;
    private const float SidebarX = 20f;
    private const float SidebarY = 62f;
    private const float SidebarW = 140f;
    private const float SidebarH = 360f;
    private const float DockMargin = 20f;
    private const float HeaderH = 60f;

    private enum Role
    {
        Panel,
        Surface,
        Divider,
        TextPrimary,
        TextSecondary,
        TextMuted,
        Accent,
        AccentText,
        SelectedBg,
        Track,
        Knob,
        InputBg,
        ButtonBg,
        ButtonText,
        SwitchOff
    }

    private struct Palette
    {
        public Color panel, surface, divider, textPrimary, textSecondary, textMuted;
        public Color accent, accentText, selectedBg, track, knob, inputBg, buttonBg, buttonText, switchOff;
    }

    private static readonly Palette DarkPalette = new Palette
    {
        panel = new Color(0.098f, 0.106f, 0.125f, 1f),
        surface = new Color(0.145f, 0.157f, 0.184f, 1f),
        divider = new Color(0.19f, 0.20f, 0.24f, 1f),
        textPrimary = new Color(0.945f, 0.953f, 0.97f, 1f),
        textSecondary = new Color(0.65f, 0.68f, 0.73f, 1f),
        textMuted = new Color(0.44f, 0.47f, 0.52f, 1f),
        accent = new Color(0.486f, 0.55f, 0.97f, 1f),
        accentText = Color.white,
        selectedBg = new Color(0.153f, 0.173f, 0.251f, 1f),
        track = new Color(0.20f, 0.22f, 0.26f, 1f),
        knob = new Color(0.96f, 0.97f, 0.99f, 1f),
        inputBg = new Color(0.133f, 0.145f, 0.17f, 1f),
        buttonBg = new Color(0.145f, 0.157f, 0.184f, 1f),
        buttonText = new Color(0.86f, 0.88f, 0.92f, 1f),
        switchOff = new Color(0.25f, 0.27f, 0.32f, 1f)
    };

    private static readonly Palette LightPalette = new Palette
    {
        panel = new Color(1f, 1f, 1f, 1f),
        surface = new Color(0.953f, 0.96f, 0.976f, 1f),
        divider = new Color(0.898f, 0.91f, 0.933f, 1f),
        textPrimary = new Color(0.11f, 0.125f, 0.16f, 1f),
        textSecondary = new Color(0.37f, 0.40f, 0.46f, 1f),
        textMuted = new Color(0.55f, 0.58f, 0.64f, 1f),
        accent = new Color(0.31f, 0.39f, 0.91f, 1f),
        accentText = Color.white,
        selectedBg = new Color(0.933f, 0.945f, 1f, 1f),
        track = new Color(0.863f, 0.878f, 0.91f, 1f),
        knob = Color.white,
        inputBg = new Color(0.949f, 0.957f, 0.973f, 1f),
        buttonBg = new Color(0.949f, 0.957f, 0.973f, 1f),
        buttonText = new Color(0.14f, 0.16f, 0.2f, 1f),
        switchOff = new Color(0.784f, 0.804f, 0.847f, 1f)
    };

    // The model library and the allowed-apps page are always dark media panels, even when the
    // main settings page uses the light theme (matching the avatar thumbnails).
    private static readonly Color AllowedPageBg = new Color(0.055f, 0.066f, 0.085f, 1f);
    private static readonly Color AllowedSurfaceColor = new Color(0.10f, 0.12f, 0.16f, 1f);
    private static readonly Color AllowedRowSelectedColor = new Color(0.15f, 0.18f, 0.29f, 1f);
    private static readonly Color AllowedTextColor = new Color(0.96f, 0.97f, 1f, 1f);
    private static readonly Color AllowedSecondaryColor = new Color(0.64f, 0.70f, 0.84f, 1f);
    private static readonly Color AllowedAccentColor = new Color(0.486f, 0.55f, 0.97f, 1f);
    private static readonly Color AllowedWarnColor = new Color(1f, 0.72f, 0.4f, 1f);

    private sealed class SectionDef
    {
        public string key, navZh, navEn, titleZh, titleEn;
        public SectionDef(string key, string navZh, string navEn, string titleZh, string titleEn)
        {
            this.key = key; this.navZh = navZh; this.navEn = navEn; this.titleZh = titleZh; this.titleEn = titleEn;
        }
    }

    private static readonly SectionDef[] Defs =
    {
        new SectionDef("general", "常规", "General", "常规", "General"),
        new SectionDef("appearance", "外观", "Appearance", "外观", "Appearance"),
        new SectionDef("audio", "音频", "Audio", "音频", "Audio"),
        new SectionDef("movement", "移动", "Movement", "移动", "Movement"),
        new SectionDef("dancing", "舞蹈", "Dancing", "舞蹈", "Dancing"),
        new SectionDef("window", "窗口", "Window", "窗口", "Window"),
        new SectionDef("screensaver", "屏保", "Screensaver", "屏保", "Screensaver"),
        new SectionDef("ai", "AI", "AI", "AI 对话", "AI Chat"),
        new SectionDef("steam", "Steam", "Steam", "Steam 内容", "Steam Content"),
        new SectionDef("debug", "调试", "Debug", "调试", "Debug")
    };

    private sealed class LocalizedText
    {
        public TMP_Text text;
        public string zh, en;
    }

    private sealed class ThemedGraphic
    {
        public Graphic graphic;
        public Role role;
    }

    private sealed class ToggleWidget
    {
        public Func<bool> get;
        public Image track;
        public Image knob;
    }

    private sealed class SliderWidget
    {
        public Slider slider;
        public Image track, fill, handle;
        public TMP_Text valueText;
        public Func<float> get;
        public Func<float, string> format;
        public Action<float> set;
        public Slider mirrorOld;
        public bool suppress;
    }

    private sealed class DropdownWidget
    {
        public TMP_Dropdown dropdown;
        public Image rootImage, arrow, templateBg, viewportImage, itemBg, itemCheck, scrollBg, scrollHandle;
        public TMP_Text caption, itemText;
    }

    private sealed class ButtonStyle
    {
        public Image image;
        public TMP_Text label;
        public bool primary;
    }

    private sealed class NavButton
    {
        public RectTransform root;
        public Image background;
        public TMP_Text label;
        public Button button;
    }

    private sealed class SectionInfo
    {
        public SectionDef def;
        public RectTransform root;
        public float height;
        public bool built;
    }

    private sealed class ThemeSegment
    {
        public Image background;
        public TMP_Text label;
        public bool light;
        public Button button;
    }

    private sealed class SectionCtx
    {
        public RectTransform root;
        public float y;
    }

    // Runtime references.
    private bool built;
    private bool lightTheme;
    private int currentSection = -1;

    private RectTransform outer, main, root, contentRT;
    private Transform oldViewport;
    private Transform headerToggles;
    private ScrollRect scroll;
    private Image outerImage;

    private SettingsHandlerToggles togglesHandler;
    private SettingsHandlerSliders slidersHandler;
    private SettingsHandlerAudio audioHandler;
    private SettingsHandlerAccessory accessoryHandler;
    private SettingsHandlerBigScreen bigScreenHandler;
    private SettingsHandlerDropdowns dropdownsHandler;
    private SystemStartHandler systemStartHandler;

    private TMP_Dropdown graphicsDropdown, langDropdown, contextDropdown, ollamaDropdown, particleDropdown;
    private InputField aiPrompt;
    private Image aiImage;
    private Text aiText, aiPlaceholder;
    private Button danceSettingsButton;
    private GCCollect gcCollect;
    private DeleteAIHistory deleteHistory;
    private Button modelsButton, loadModelButton, resetButton, modelsBackButton;
    private RectTransform panelFrame;
    private RectTransform clickBlocker;
    private Vector2 lastBoundsSize;
    private int lastWinX, lastWinY, lastWinW, lastWinH;
    private float nextWindowCheck;
    private bool placementPending;
    private float placementRetryAt;
    private float placementDeadline;
    private RectTransform allowedPage, allowedListContent;
    private TMP_Text allowedStatus;
    private Image allowedAllSeg, allowedWhitelistSeg;
    private TMP_Text allowedAllLabel, allowedWhitelistLabel;
    private bool allowedListDirty = true;
    private readonly List<InstalledAppCatalog.InstalledApp> allowedInstalled = new List<InstalledAppCatalog.InstalledApp>();
    private readonly List<string> allowedLegacy = new List<string>();
    private enum Subpage { None, Models, Allowed }
    private Subpage subpage = Subpage.None;
    private ScrollRect allowedScroll;
    private readonly List<AllowedRow> allowedRows = new List<AllowedRow>();
    private sealed class AllowedRow
    {
        public string key;
        public bool legacy;
        public bool selected;
        public Image background;
        public Image box;
        public TMP_Text label;
        public TMP_Text check;
        public Button button;
    }

    // Prototype visuals reused from the original scene so the new page matches the art kit.
    private TMP_FontAsset baseFont;
    private Sprite panelSprite, buttonSprite, sliderHandleSprite;
    private Image.Type panelType = Image.Type.Sliced, buttonType = Image.Type.Sliced;
    private float panelPpu = 1f, buttonPpu = 1f;

    private readonly List<LocalizedText> localized = new List<LocalizedText>();
    private readonly List<ThemedGraphic> themed = new List<ThemedGraphic>();
    private readonly List<ToggleWidget> toggleWidgets = new List<ToggleWidget>();
    private readonly List<SliderWidget> sliderWidgets = new List<SliderWidget>();
    private readonly List<DropdownWidget> dropdownWidgets = new List<DropdownWidget>();
    private readonly List<ButtonStyle> styledButtons = new List<ButtonStyle>();
    private readonly List<NavButton> navButtons = new List<NavButton>();
    private readonly List<SectionInfo> sections = new List<SectionInfo>();
    private readonly List<ThemeSegment> themeSegments = new List<ThemeSegment>();

    private Slider avatarOldSlider;
    private Slider avatarNewSlider;
    private SliderWidget avatarWidget;

    private bool savePending;
    private float saveAt;
    private bool deferredSliderApply;
    private float deferredSliderApplyAt;

    private SaveLoadHandler.SettingsData Data
    {
        get { return SaveLoadHandler.Instance != null ? SaveLoadHandler.Instance.data : null; }
    }

    private static bool VerboseLog => Environment.GetEnvironmentVariable("MATE_SETTINGS_LOG") == "1";

    private static bool IsChineseNow
    {
        get { return SettingsLocalization.IsChinese; }
    }

    private Palette P
    {
        get { return lightTheme ? LightPalette : DarkPalette; }
    }

    public string CurrentSectionKey
    {
        get { return currentSection >= 0 && currentSection < sections.Count ? sections[currentSection].def.key : "-"; }
    }

    public bool IsLightTheme
    {
        get { return lightTheme; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
        {
            if (t.name != "SettingsMenuCanvas") continue;
            if (t.GetComponent<SettingsMenuLayout>() == null) t.gameObject.AddComponent<SettingsMenuLayout>();
            break;
        }
    }

    private void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
        if (!built)
        {
            built = true;
            float buildStart = Time.realtimeSinceStartup;
            Build();
            if (Environment.GetEnvironmentVariable("MATE_SETTINGS_LOG") == "1")
                Debug.Log($"[SettingsLayout] first build took {(Time.realtimeSinceStartup - buildStart) * 1000f:0.0} ms");
        }
        else
        {
            if (headerToggles != null) headerToggles.gameObject.SetActive(false);
            lightTheme = Data != null && Data.lightTheme;
            ApplyTheme();
            ApplyLocale();
            RefreshAllControls();
            dropdownsHandler?.RefreshOllamaModels();
        }
        ResetToMainPage();
    }

    private void LateUpdate()
    {
        // Footer navigation buttons toggle the legacy header icon row; keep it hidden for the
        // new page (it has no matching controls).
        if (headerToggles != null && headerToggles.gameObject.activeSelf)
            headerToggles.gameObject.SetActive(false);

        // The panel is placed, not dragged: re-dock it when the app window is resized or moved
        // (moving it can push part of the window off the screen, which changes the visible area).
        if (built && outer != null && outer.parent != null)
        {
            Vector2 size = ((RectTransform)outer.parent).rect.size;
            bool sizeChanged = size.x > 200f && size.y > 200f && size != lastBoundsSize;
            bool moved = false;
            var wm = WindowManager.Instance;
            if (wm != null && Time.unscaledTime >= nextWindowCheck)
            {
                nextWindowCheck = Time.unscaledTime + 0.5f;
                if (wm.GetWindowRect(out RectInt wr))
                {
                    if (wr.x != lastWinX || wr.y != lastWinY || wr.width != lastWinW || wr.height != lastWinH)
                    {
                        moved = lastWinW > 0;
                        lastWinX = wr.x; lastWinY = wr.y; lastWinW = wr.width; lastWinH = wr.height;
                    }
                }
            }
            if (sizeChanged || moved) PlacePanelOnOpen();
        }

        // The settings page can be opened before the VRM has finished loading; in that case the
        // panel was docked with a guess. Re-dock once the avatar can be measured.
        if (placementPending && Time.unscaledTime >= placementRetryAt)
        {
            if (Time.unscaledTime > placementDeadline)
            {
                placementPending = false;
            }
            else if (TryGetAvatarScreenX(out _))
            {
                PlacePanelOnOpen();
            }
            else
            {
                placementRetryAt = Time.unscaledTime + 0.5f;
            }
        }
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
        FlushDeferredSliderApply();
        if (savePending && SaveLoadHandler.Instance != null)
        {
            savePending = false;
            SaveLoadHandler.Instance.SaveToDisk();
        }
    }

    private void OnLocaleChanged(UnityEngine.Localization.Locale locale)
    {
        if (built) ApplyLocale();
    }

    private void Update()
    {
        if (deferredSliderApply && Time.unscaledTime >= deferredSliderApplyAt)
            FlushDeferredSliderApply();

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            // One Escape always backs out: close a subpage first, otherwise the whole panel.
            // (Previously a stale EventSystem selection of an off-screen input field swallowed
            // the first Escape, so the panel needed two presses to close.)
            if (subpage != Subpage.None)
            {
                CloseSubpage();
            }
            else
            {
                gameObject.SetActive(false);
                return;
            }
        }

        if (savePending && Time.unscaledTime >= saveAt && SaveLoadHandler.Instance != null)
        {
            savePending = false;
            SaveLoadHandler.Instance.SaveToDisk();
        }

        // The mouse wheel can resize the avatar through AvatarScaleController, which drives the
        // original slider. Mirror that into our slider so the value label stays correct.
        if (avatarOldSlider != null && avatarNewSlider != null)
        {
            float ov = avatarOldSlider.value;
            if (Mathf.Abs(avatarNewSlider.value - ov) > 0.001f)
            {
                avatarNewSlider.SetValueWithoutNotify(ov);
                if (avatarWidget != null) UpdateSliderText(avatarWidget, ov);
            }
        }
    }

    // ------------------------------------------------------------------ build

    private void Build()
    {
        SettingsLocalization.EnsureFonts();
        lightTheme = Data != null && Data.lightTheme;

        // The settings page originally used a Screen Space-Camera canvas, while the full-screen
        // window-move handle (WindowMoveHandle on DragMoveCanvas) is a Screen Space-Overlay canvas.
        // UGUI always ranks overlay raycasters above camera raycasters, so the window-move handle
        // swallowed every click and drag over the panel - dragging the panel border actually moved
        // the whole app window. Render the settings page as overlay (sortingOrder 1 > -99) so the
        // panel's buttons and drag surface get the events; the move handle still handles clicks
        // outside the panel.
        var settingsCanvas = GetComponent<Canvas>();
        if (settingsCanvas != null && settingsCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            settingsCanvas.renderMode = RenderMode.ScreenSpaceOverlay;

        outer = transform.Find("OuterMenu") as RectTransform;
        main = transform.Find("Main Menu") as RectTransform;
        if (outer == null || main == null) return;

        togglesHandler = FindFirstObjectByType<SettingsHandlerToggles>(FindObjectsInactive.Include);
        slidersHandler = FindFirstObjectByType<SettingsHandlerSliders>(FindObjectsInactive.Include);
        audioHandler = FindFirstObjectByType<SettingsHandlerAudio>(FindObjectsInactive.Include);
        accessoryHandler = FindFirstObjectByType<SettingsHandlerAccessory>(FindObjectsInactive.Include);
        bigScreenHandler = FindFirstObjectByType<SettingsHandlerBigScreen>(FindObjectsInactive.Include);
        dropdownsHandler = FindFirstObjectByType<SettingsHandlerDropdowns>(FindObjectsInactive.Include);
        systemStartHandler = FindFirstObjectByType<SystemStartHandler>(FindObjectsInactive.Include);
        dropdownsHandler?.EnsureOllamaModels();

        CapturePrototypes();

        graphicsDropdown = FindDeep<TMP_Dropdown>(main, "Graphics");
        langDropdown = FindDeep<TMP_Dropdown>(main, "Lang");
        contextDropdown = FindDeep<TMP_Dropdown>(main, "Context Length");
        ollamaDropdown = FindDeep<TMP_Dropdown>(main, "Ollama Model");
        particleDropdown = FindDeep<TMP_Dropdown>(main, "Dance Trail");
        aiPrompt = FindDeep<InputField>(main, "AiSystemPrompt");
        danceSettingsButton = FindDeep<Button>(main, "DanceSettings");
        gcCollect = FindFirstObjectByType<GCCollect>(FindObjectsInactive.Include);
        deleteHistory = FindFirstObjectByType<DeleteAIHistory>(FindObjectsInactive.Include);

        // Position the panel and its page. The settings page docks itself on open
        // (PlacePanelOnOpen: left or right of the avatar), so take every page of this canvas out
        // of the legacy SettingsMenuPosition edge-flip list: that helper rewrites anchoredPosition
        // whenever the app window sits near a screen edge and would snap the panel elsewhere.
        SetCenteredRect(outer, new Vector2(PanelX, PanelY), new Vector2(PanelW, PanelH), 1f);
        SetCenteredRect(main, new Vector2(PanelX, MainY), new Vector2(MainW, MainH), 1f);
        var legacyFlip = GetComponentInParent<SettingsMenuPosition>(true);
        if (legacyFlip != null)
            legacyFlip.DetachAllUnder(transform);

        // Single move root: the page (Main Menu) becomes a child of OuterMenu so the frame and the
        // click blocker share that root; positioning OuterMenu places the whole panel. Relative
        // offsets keep the page exactly where it was.
        main.SetParent(outer, false);
        main.anchorMin = main.anchorMax = new Vector2(0.5f, 0.5f);
        main.pivot = new Vector2(0.5f, 0.5f);
        main.sizeDelta = new Vector2(MainW, MainH);
        main.anchoredPosition = new Vector2(0f, MainY - PanelY);
        main.localScale = Vector3.one;
        main.localRotation = Quaternion.identity;

        outerImage = outer.GetComponent<Image>();
        if (outerImage != null)
        {
            outerImage.sprite = panelSprite;
            outerImage.type = panelType;
            outerImage.material = null;
            outerImage.pixelsPerUnitMultiplier = panelPpu;
            // Let clicks on empty panel areas fall through to the click blocker behind it (they
            // must not reach the window drag handle and move the app window).
            outerImage.raycastTarget = false;
        }

        headerToggles = outer.Find("HeaderToggles");
        if (headerToggles != null) headerToggles.gameObject.SetActive(false);
        var particles = outer.Find("Particles");
        if (particles != null) particles.gameObject.SetActive(false);

        foreach (var sub in new[] { "VRMMenu", "ModList", "AllowedSoundApps" })
        {
            var rt = outer.Find(sub) as RectTransform;
            if (rt == null) continue;
            if (sub == "AllowedSoundApps")
            {
                // The old running-apps dropdown page is retired; the new AllowedAppsPage is built
                // by BuildAllowedAppsPage(). Keep the scene object around (it owns callbacks and
                // serialized refs) but never show it.
                rt.gameObject.SetActive(false);
                continue;
            }
            if (sub == "VRMMenu")
            {
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(0f, 18f);
                rt.sizeDelta = new Vector2(PanelW - 24f, PanelH - 116f);
                // The avatar library cards use light text; give the list its own dark panel so
                // it stays readable in both themes. It was previously a disabled legacy image.
                var vrmBg = rt.GetComponent<Image>();
                if (vrmBg != null)
                {
                    vrmBg.enabled = true;
                    vrmBg.sprite = panelSprite;
                    vrmBg.type = panelType;
                    vrmBg.material = null;
                    vrmBg.pixelsPerUnitMultiplier = panelPpu;
                    vrmBg.color = new Color(0.055f, 0.066f, 0.085f, 1f);
                }
                // The legacy VRM Viewport rect was zero-sized (anchors and sizeDelta all zero),
                // so its Mask clipped every avatar card. Stretch it to the panel so the model
                // library is actually visible.
                var vrmViewport = rt.Find("Viewport") as RectTransform;
                if (vrmViewport != null)
                {
                    vrmViewport.anchorMin = Vector2.zero;
                    vrmViewport.anchorMax = Vector2.one;
                    vrmViewport.pivot = new Vector2(0.5f, 0.5f);
                    vrmViewport.anchoredPosition = Vector2.zero;
                    vrmViewport.offsetMin = new Vector2(10f, 10f);
                    vrmViewport.offsetMax = new Vector2(-18f, -10f);
                    var maskImg = vrmViewport.GetComponent<Image>();
                    if (maskImg != null) maskImg.enabled = false;
                    var maskComp = vrmViewport.GetComponent<Mask>();
                    if (maskComp != null) maskComp.enabled = false;
                    if (vrmViewport.GetComponent<RectMask2D>() == null)
                        vrmViewport.gameObject.AddComponent<RectMask2D>();
                }
                var vrmContent = rt.Find("Viewport/Content");
                if (vrmContent != null)
                {
                    var vlg = vrmContent.GetComponent<VerticalLayoutGroup>();
                    if (vlg != null)
                    {
                        vlg.spacing = 20f;
                        vlg.padding = new RectOffset(0, 0, 10, 16);
                        vlg.childForceExpandHeight = false;
                    }
                }
                rt.gameObject.SetActive(false);
            }
            else
            {
                rt.anchoredPosition = new Vector2(0f, 30f);
            }
        }

        // The old scroll page is retired; it remains in the scene only to feed handlers.
        var oldScroll = main.GetComponent<ScrollRect>();
        if (oldScroll != null) oldScroll.enabled = false;
        oldViewport = main.Find("Viewport");
        var oldScrollbar = main.Find("Scrollbar Vertical");
        if (oldScrollbar != null) oldScrollbar.gameObject.SetActive(false);

        SetupFooter();

        var rootGo = new GameObject("SettingsV2Root", typeof(RectTransform));
        rootGo.layer = 5;
        root = rootGo.GetComponent<RectTransform>();
        root.SetParent(main, false);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;
        root.localScale = Vector3.one;
        root.localRotation = Quaternion.identity;

        BuildHeader();
        BuildSidebar();
        BuildContent();
        BuildAllowedAppsPage();
        BuildClickBlocker();
        BuildPanelFrame();

        if (oldViewport != null) oldViewport.gameObject.SetActive(false);

        ApplyTheme();
        SelectSection(0);
        ApplyLocale();
        RefreshAllControls();
        ResetToMainPage();
    }

    private void CapturePrototypes()
    {
        if (outer != null)
        {
            var img = outer.GetComponent<Image>();
            if (img != null)
            {
                panelSprite = img.sprite;
                panelType = img.type;
                panelPpu = img.pixelsPerUnitMultiplier;
            }
        }
        var footer = outer != null ? outer.Find("FooterToggles") : null;
        // Use the plain white rounded Background_UI sprite (the reset button's sprite) for
        // every surface. OuterMenu's original sprite is a dark gradient highlight, and the old
        // materials multiply image colours by a dark material colour; both break flat palettes.
        Sprite flatSprite = null;
        var footerT = outer != null ? outer.Find("FooterToggles") : null;
        var resetT = footerT != null ? footerT.Find("ResetButton") : null;
        if (resetT != null)
        {
            var resetImg = resetT.GetComponent<Image>();
            if (resetImg != null) flatSprite = resetImg.sprite;
        }
        if (flatSprite != null) panelSprite = flatSprite;
        buttonSprite = panelSprite;
        buttonType = Image.Type.Sliced;
        buttonPpu = 2f;
        panelType = Image.Type.Sliced;
        panelPpu = 1f;
        var fps = slidersHandler != null ? slidersHandler.fpsLimitSlider : FindDeep<Slider>(main, "FPSLimit");
        if (fps != null)
        {
            var handle = fps.transform.Find("Handle Slide Area/Handle");
            if (handle != null)
            {
                var hi = handle.GetComponent<Image>();
                if (hi != null) sliderHandleSprite = hi.sprite;
            }
        }
        var oldTitle = FindDeep<TMP_Text>(main, "TitleText");
        // Use the dynamic Noto Sans SC asset as the primary font for the new page. Relying on the
        // Latin font plus a dynamic fallback caused some brand-new CJK strings to produce no mesh.
        baseFont = SettingsLocalization.ChineseTmpFont;
        if (baseFont == null)
            baseFont = oldTitle != null ? oldTitle.font : TMP_Settings.defaultFontAsset;
    }

    private static void SetCenteredRect(RectTransform rt, Vector2 position, Vector2 size, float scale)
    {
        if (rt == null) return;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
        rt.localScale = Vector3.one * scale;
        rt.localRotation = Quaternion.identity;
    }

    private void SetupFooter()
    {
        // FooterToggles is a plain Transform (not a RectTransform) in the scene; its buttons are
        // RectTransforms resolved against the panel, so keep it and position the buttons directly.
        Transform footer = outer.Find("FooterToggles");
        if (footer == null) return;

        var instances = footer.Find("Show Instances");
        if (instances != null) instances.gameObject.SetActive(false);

        modelsButton = FindChildButton(footer, "Models");
        loadModelButton = FindChildButton(footer, "LoadModel");
        resetButton = FindChildButton(footer, "ResetButton");
        modelsBackButton = FindChildButton(footer, "Models_Go_Back");

        PositionFooterButton(modelsButton, -188f, 176f);
        PositionFooterButton(loadModelButton, 0f, 176f);
        PositionFooterButton(resetButton, 188f, 176f);
        PositionFooterButton(modelsBackButton, 0f, 176f);

        RegisterExistingButton(modelsButton, "模型", "Models", false);
        RegisterExistingButton(loadModelButton, "VRM/ME", "VRM/ME", false);
        RegisterExistingButton(resetButton, "重置", "Reset", false);
        RegisterExistingButton(modelsBackButton, "返回", "Back", false);

        if (resetButton != null) resetButton.onClick.AddListener(OnResetClicked);

        // The model library gets its own back button in the footer row. The legacy file button
        // ("Models") opens it instead of letting its scene listeners toggle half the hierarchy.
        if (modelsButton != null)
        {
            // The scene serialized listeners toggle the legacy hierarchy (hiding this panel and
            // the button itself). Drop them and keep only our subpage entry.
            modelsButton.onClick.RemoveAllListeners();
            modelsButton.onClick.AddListener(OpenModelsPage);
        }
        if (modelsBackButton != null)
        {
            var linker = modelsBackButton.GetComponent<ButtonLinker>();
            if (linker != null) linker.enabled = false;
            modelsBackButton.transform.SetParent(outer, false);
            PositionFooterButton(modelsBackButton, 0f, 196f);
            modelsBackButton.onClick.RemoveAllListeners();
            modelsBackButton.onClick.AddListener(CloseSubpage);
            modelsBackButton.gameObject.SetActive(false);
        }
        if (VerboseLog)
            Debug.Log($"[SettingsV2] footer={(footer != null)} models={(modelsButton != null)} load={(loadModelButton != null)} reset={(resetButton != null)} back={(modelsBackButton != null)}");
    }

    private static void PositionFooterButton(Button button, float x, float width)
    {
        if (button == null) return;
        var rt = button.transform as RectTransform;
        if (rt == null) return;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(x, -(PanelH * 0.5f - 44f));
        rt.sizeDelta = new Vector2(width, 44f);
        rt.localScale = Vector3.one;
    }

    private Button FindChildButton(Transform parent, string name)
    {
        var t = parent.Find(name);
        if (t == null) return null;
        return t.GetComponent<Button>() ?? t.GetComponentInChildren<Button>(true);
    }

    private void BuildHeader()
    {
        // Dragging is handled by the full-panel transparent drag surface built below (behind
        // every control), so the title bar, the footer margin and the empty panel background can
        // all be used to move the panel like a normal window. The border frame can be dragged too.
        // The old "MATE ENGINE" eyebrow was removed to make the compact header cleaner.
        MakeText(root, "Title", "设置", "Settings", 34f, Role.TextPrimary,
            TextAlignmentOptions.MidlineLeft, 24f, 9f, 240f, 42f, true);

        // Segmented light/dark switch.
        var wrap = new GameObject("ThemeSwitch", typeof(RectTransform), typeof(Image));
        wrap.layer = 5;
        var wrapRt = wrap.GetComponent<RectTransform>();
        wrapRt.SetParent(root, false);
        SetTopLeft(wrapRt, PanelW - 20f - 128f, 14f, 128f, 32f);
        var wrapImg = wrap.GetComponent<Image>();
        wrapImg.sprite = buttonSprite;
        wrapImg.type = buttonSprite != null ? buttonType : Image.Type.Simple;
        wrapImg.pixelsPerUnitMultiplier = buttonPpu;
        wrapImg.raycastTarget = false;
        Register(wrapImg, Role.Surface);

        AddThemeSegment("Light", "浅色", "Light", true, wrapRt, 2f);
        AddThemeSegment("Dark", "深色", "Dark", false, wrapRt, 66f);

        var divider = MakeImage(root, "HeaderDivider", null, Image.Type.Simple, Role.Divider, 24f, HeaderH, PanelW - 48f, 1f);
        divider.raycastTarget = false;
    }

    private void AddThemeSegment(string name, string zh, string en, bool light, RectTransform parent, float x)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.layer = 5;
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        SetTopLeft(rt, x, 2f, 60f, 28f);
        var img = go.GetComponent<Image>();
        img.sprite = buttonSprite;
        img.type = buttonSprite != null ? buttonType : Image.Type.Simple;
        img.pixelsPerUnitMultiplier = buttonPpu;
        img.raycastTarget = true;
        var btn = go.GetComponent<Button>();
        btn.targetGraphic = img;
        btn.transition = Selectable.Transition.None;
        btn.navigation = new Navigation { mode = Navigation.Mode.None };
        btn.onClick.AddListener(() => SetLightTheme(light, true));

        var label = MakeText(rt, "Label", zh, en, 15.5f, Role.TextSecondary,
            TextAlignmentOptions.Center, 0f, 0f, 60f, 28f);
        // Remove the static theme binding added by MakeText: segments get state-aware colors.
        themed.RemoveAll(t => t.graphic == label);

        themeSegments.Add(new ThemeSegment { background = img, label = label, light = light, button = btn });
    }

    private void BuildSidebar()
    {
        var sidebar = new GameObject("Sidebar", typeof(RectTransform));
        sidebar.layer = 5;
        var sbRt = sidebar.GetComponent<RectTransform>();
        sbRt.SetParent(root, false);
        SetTopLeft(sbRt, SidebarX, SidebarY, SidebarW, SidebarH);

        for (int i = 0; i < Defs.Length; i++)
        {
            int index = i;
            var def = Defs[i];
            var go = new GameObject("Nav_" + def.key, typeof(RectTransform), typeof(Image), typeof(Button));
            go.layer = 5;
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(sbRt, false);
            SetTopLeft(rt, 0f, i * 30f, SidebarW, 28f);

            var bg = go.GetComponent<Image>();
            bg.sprite = buttonSprite;
            bg.type = buttonSprite != null ? buttonType : Image.Type.Simple;
            bg.pixelsPerUnitMultiplier = buttonPpu;
            bg.raycastTarget = true;
            bg.color = Color.clear;

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = bg;
            btn.transition = Selectable.Transition.None;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            btn.onClick.AddListener(() => SelectSection(index));

            var label = MakeText(rt, "Label", def.navZh, def.navEn, 20f, Role.TextSecondary,
                TextAlignmentOptions.MidlineLeft, 14f, 0f, SidebarW - 18f, 28f);
            themed.RemoveAll(t => t.graphic == label);

            navButtons.Add(new NavButton { root = rt, background = bg, label = label, button = btn });
        }

        MakeImage(root, "SidebarDivider", null, Image.Type.Simple, Role.Divider, SidebarX + SidebarW + 8f, SidebarY, 1f, SidebarH);
    }

    private void BuildContent()
    {
        var scrollGo = new GameObject("ContentScroll", typeof(RectTransform), typeof(ScrollRect));
        scrollGo.layer = 5;
        var scrollRt = scrollGo.GetComponent<RectTransform>();
        scrollRt.SetParent(root, false);
        SetTopLeft(scrollRt, ContentX, ContentY, ContentW, ContentH);

        var viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
        viewportGo.layer = 5;
        var viewportRt = viewportGo.GetComponent<RectTransform>();
        viewportRt.SetParent(scrollRt, false);
        viewportRt.anchorMin = Vector2.zero;
        viewportRt.anchorMax = Vector2.one;
        viewportRt.offsetMin = Vector2.zero;
        viewportRt.offsetMax = Vector2.zero;
        var vpImg = viewportGo.GetComponent<Image>();
        vpImg.color = new Color(0f, 0f, 0f, 0f);
        vpImg.raycastTarget = true;

        var contentGo = new GameObject("Content", typeof(RectTransform));
        contentGo.layer = 5;
        contentRT = contentGo.GetComponent<RectTransform>();
        contentRT.SetParent(viewportRt, false);
        contentRT.anchorMin = new Vector2(0f, 1f);
        contentRT.anchorMax = new Vector2(1f, 1f);
        contentRT.pivot = new Vector2(0f, 1f);
        contentRT.anchoredPosition = Vector2.zero;
        contentRT.sizeDelta = new Vector2(0f, ContentH);

        scroll = scrollGo.GetComponent<ScrollRect>();
        scroll.viewport = viewportRt;
        scroll.content = contentRT;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.elasticity = 0.08f;
        scroll.inertia = true;
        scroll.decelerationRate = 0.12f;
        scroll.scrollSensitivity = 28f;
        scroll.verticalScrollbar = null;
        scroll.horizontalScrollbar = null;

        for (int i = 0; i < Defs.Length; i++)
        {
            var sectionGo = new GameObject("Section_" + Defs[i].key, typeof(RectTransform));
            sectionGo.layer = 5;
            var sectionRt = sectionGo.GetComponent<RectTransform>();
            sectionRt.SetParent(contentRT, false);
            SetTopLeft(sectionRt, 0f, 0f, ContentW, 100f);
            sectionGo.SetActive(false);
            sections.Add(new SectionInfo { def = Defs[i], root = sectionRt, height = 100f, built = false });
        }
    }

    // Building all ten sections eagerly took ~150 ms on first open. Create a section only when
    // it is first shown; the general page (and the sidebar/header) is ready immediately.
    private void EnsureSectionBuilt(int index)
    {
        if (index < 0 || index >= sections.Count) return;
        var info = sections[index];
        if (info.built) return;
        info.built = true;
        var ctx = new SectionCtx { root = info.root, y = 2f };
        AddHeading(ctx, info.def);
        BuildSectionContent(index, ctx);
        info.height = ctx.y + 10f;
        info.root.sizeDelta = new Vector2(ContentW, info.height);
        ApplyTheme();
        RefreshAllControls();
    }

    private void BuildSectionContent(int index, SectionCtx ctx)
    {
        switch (index)
        {
            case 0: BuildGeneral(ctx); break;
            case 1: BuildAppearance(ctx); break;
            case 2: BuildAudio(ctx); break;
            case 3: BuildMovement(ctx); break;
            case 4: BuildDancing(ctx); break;
            case 5: BuildWindow(ctx); break;
            case 6: BuildScreensaver(ctx); break;
            case 7: BuildAi(ctx); break;
            case 8: BuildSteam(ctx); break;
            case 9: BuildDebug(ctx); break;
        }
    }

    private void AddHeading(SectionCtx ctx, SectionDef def)
    {
        var bar = MakeImage(ctx.root, "AccentBar", null, Image.Type.Simple, Role.Accent, 0f, ctx.y + 8f, 3f, 18f);
        bar.raycastTarget = false;
        MakeText(ctx.root, "Heading", def.titleZh, def.titleEn, 28f, Role.TextPrimary,
            TextAlignmentOptions.MidlineLeft, 14f, ctx.y, RowW - 14f, 36f, true);
        ctx.y += 48f;
    }

    // ------------------------------------------------------------------ sections

    private void BuildGeneral(SectionCtx ctx)
    {
        AddDropdownRow(ctx, "画质", "Graphics", graphicsDropdown);
        AddDropdownRow(ctx, "语言", "Language", langDropdown);
        AddSlider(ctx, "FPS 上限", "FPS Limit", 15f, 165f, true,
            () => Data.fpsLimit,
            v => { Data.fpsLimit = Mathf.RoundToInt(v); QueueSliderApply(); RequestSave(); },
            v => Mathf.RoundToInt(v).ToString(), slidersHandler != null ? slidersHandler.fpsLimitSlider : null);
    }

    private void BuildAppearance(SectionCtx ctx)
    {
        AddSlider(ctx, "角色大小", "Avatar Size", 0.5f, 1.28f, false,
            () => Data.avatarSize,
            v => { Data.avatarSize = v; QueueSliderApply(); RequestSave(); },
            v => v.ToString("0.00") + "×", slidersHandler != null ? slidersHandler.avatarSizeSlider : null);

        AddToggle(ctx, "粒子效果", "Particles",
            () => Data.enableParticles,
            v => SetCommonToggle(x => Data.enableParticles = x, v),
            "显示角色周围的粒子特效", "Show particle effects around the avatar");

        AddDropdownRow(ctx, "粒子主题", "Particle Theme", particleDropdown);

        AddToggle(ctx, "环境光遮蔽", "Ambient Occlusion",
            () => Data.ambientOcclusion,
            v => SetCommonToggle(x => Data.ambientOcclusion = x, v),
            "增强阴影层次（性能开销较大）", "Adds contact shadows (costs performance)");
    }

    private void BuildAudio(SectionCtx ctx)
    {
        AddSlider(ctx, "宠物音量", "Pet Volume", 0f, 1f, false,
            () => Data.petVolume,
            v => { Data.petVolume = v; if (audioHandler != null) audioHandler.LoadSettings(); RequestSave(); },
            v => Mathf.RoundToInt(v * 100f) + "%", audioHandler != null ? audioHandler.petVolumeSlider : null);
        AddSlider(ctx, "效果音量", "Effects Volume", 0f, 1f, false,
            () => Data.effectsVolume,
            v => { Data.effectsVolume = v; if (audioHandler != null) audioHandler.LoadSettings(); RequestSave(); },
            v => Mathf.RoundToInt(v * 100f) + "%", audioHandler != null ? audioHandler.effectsVolumeSlider : null);
        AddSlider(ctx, "菜单音量", "Menu Volume", 0f, 1f, false,
            () => Data.menuVolume,
            v => { Data.menuVolume = v; if (audioHandler != null) audioHandler.LoadSettings(); RequestSave(); },
            v => Mathf.RoundToInt(v * 100f) + "%", audioHandler != null ? audioHandler.menuVolumeSlider : null);
    }

    private void BuildMovement(SectionCtx ctx)
    {
        AddSlider(ctx, "闲置切换时间", "Idle Change Time", 5f, 15f, false,
            () => Data.idleSwitchTime,
            v => { Data.idleSwitchTime = v; QueueSliderApply(); RequestSave(); },
            v => FormatSeconds(v), slidersHandler != null ? slidersHandler.idleSwitchTimeSlider : null);
        AddSlider(ctx, "闲置过渡时长", "Idle Transition Time", 1f, 5f, false,
            () => Data.idleTransitionTime,
            v => { Data.idleTransitionTime = v; QueueSliderApply(); RequestSave(); },
            v => FormatSeconds(v), slidersHandler != null ? slidersHandler.idleTransitionTimeSlider : null);

        AddToggle(ctx, "头部跟随鼠标", "Head Follows Mouse",
            () => Data.enableMouseTracking,
            v => SetCommonToggle(x => Data.enableMouseTracking = x, v));

        AddSlider(ctx, "头部跟随强度", "Head Tracking Strength", 0f, 1f, false,
            () => Data.headBlend,
            v => { Data.headBlend = v; QueueSliderApply(); RequestSave(); },
            v => Mathf.RoundToInt(v * 100f) + "%", slidersHandler != null ? slidersHandler.headBlendSlider : null);
        AddSlider(ctx, "脊柱跟随强度", "Spine Tracking Strength", 0f, 1f, false,
            () => Data.spineBlend,
            v => { Data.spineBlend = v; QueueSliderApply(); RequestSave(); },
            v => Mathf.RoundToInt(v * 100f) + "%", slidersHandler != null ? slidersHandler.spineBlendSlider : null);
        AddSlider(ctx, "目光跟随强度", "Eye Tracking Strength", 0f, 1f, false,
            () => Data.eyeBlend,
            v => { Data.eyeBlend = v; QueueSliderApply(); RequestSave(); },
            v => Mathf.RoundToInt(v * 100f) + "%", slidersHandler != null ? slidersHandler.eyeBlendSlider : null);

        AddToggle(ctx, "手部跟随鼠标", "Hand Holding",
            () => Data.enableHandHolding,
            v => SetCommonToggle(x => Data.enableHandHolding = x, v));
    }

    private void BuildDancing(SectionCtx ctx)
    {
        AddToggle(ctx, "允许角色跳舞", "Let Avatar Dance",
            () => Data.enableDancing,
            v => SetCommonToggle(x => Data.enableDancing = x, v));
        AddToggle(ctx, "启用舞蹈转场", "Dance Transitions",
            () => Data.enableDanceSwitch,
            v => SetCommonToggle(x => Data.enableDanceSwitch = x, v));
        AddSlider(ctx, "触发音量", "Dance Volume Threshold", 0.01f, 0.6f, false,
            () => Data.soundThreshold,
            v => { Data.soundThreshold = v; QueueSliderApply(); RequestSave(); },
            v => v.ToString("0.00"), slidersHandler != null ? slidersHandler.soundThresholdSlider : null);
        AddSlider(ctx, "切换时间", "Dance Change Time", 10f, 60f, true,
            () => Data.danceSwitchTime,
            v => { Data.danceSwitchTime = v; QueueSliderApply(); RequestSave(); },
            v => FormatSeconds(v, true), slidersHandler != null ? slidersHandler.danceSwitchTimeSlider : null);
        AddSlider(ctx, "转场时长", "Dance Transition Time", 1f, 8f, true,
            () => Data.danceTransitionTime,
            v => { Data.danceTransitionTime = v; QueueSliderApply(); RequestSave(); },
            v => FormatSeconds(v, true), slidersHandler != null ? slidersHandler.danceTransitionTimeSlider : null);
        AddButtonRow(ctx, "允许的应用", "Allowed apps", 172f,
            OpenAllowedAppsPage);
    }

    private void BuildWindow(SectionCtx ctx)
    {
        AddToggle(ctx, "随系统启动", "Start with System",
            () => Data.startWithX11,
            v =>
            {
                if (systemStartHandler != null)
                    systemStartHandler.SetStateFromCode(v);
                else { Data.startWithX11 = v; SaveLoadHandler.Instance.SaveToDisk(); }
            });
        AddToggle(ctx, "窗口置顶", "Always on Top",
            () => Data.isTopmost,
            v => SetCommonToggle(x => Data.isTopmost = x, v));
        AddToggle(ctx, "坐在窗口上", "Sit on Window",
            () => Data.enableWindowSitting,
            v =>
            {
                SetCommonToggle(x => Data.enableWindowSitting = x, v);
                if (!v) ForceExitWindowSitting();
            },
            "让角色坐在活动窗口边缘（部分游戏可能触发反作弊）", "Sit on the active window edge (may trip anti-cheat)");
        AddSlider(ctx, "坐姿高度偏移", "Sitting Height Offset", -0.25f, 0.25f, false,
            () => Data.windowSitYOffset,
            v => { Data.windowSitYOffset = v; QueueSliderApply(); RequestSave(); },
            v => (v >= 0f ? "+" : "") + v.ToString("0.00"), slidersHandler != null ? slidersHandler.windowSitYOffsetSlider : null);
    }

    private void BuildScreensaver(SectionCtx ctx)
    {
        AddToggle(ctx, "屏幕保护", "Screensaver",
            () => Data.bigScreenScreenSaverEnabled,
            v => { Data.bigScreenScreenSaverEnabled = v; if (bigScreenHandler != null && bigScreenHandler.bigScreenSaverEnableToggle != null) bigScreenHandler.bigScreenSaverEnableToggle.SetIsOnWithoutNotify(v); SaveLoadHandler.Instance.SaveToDisk(); },
            "闲置后让角色放大出现在屏幕上，点击即可退出", "After being idle, the avatar appears large on screen; click to dismiss");
        AddSlider(ctx, "等待时间", "Idle Delay", 0f, 10f, true,
            () => Data.bigScreenScreenSaverTimeoutIndex,
            v =>
            {
                int idx = Mathf.Clamp(Mathf.RoundToInt(v), 0, 10);
                Data.bigScreenScreenSaverTimeoutIndex = idx;
                if (bigScreenHandler != null && bigScreenHandler.bigScreenSaverTimeoutSlider != null)
                    bigScreenHandler.bigScreenSaverTimeoutSlider.SetValueWithoutNotify(idx);
                RequestSave();
            },
            v => SettingsLocalization.Timeout(Mathf.Clamp(Mathf.RoundToInt(v), 0, 10)),
            bigScreenHandler != null ? bigScreenHandler.bigScreenSaverTimeoutSlider : null);
    }

    private void BuildAi(SectionCtx ctx)
    {
        if (aiPrompt != null)
        {
            var row = CreateRow(ctx, 208f);
            MakeText(row, "PromptLabel", "系统提示词", "System Prompt", 22f, Role.TextPrimary,
                TextAlignmentOptions.MidlineLeft, 0f, 0f, 320f, 26f);

            var inputRt = aiPrompt.transform as RectTransform;
            if (inputRt != null)
            {
                inputRt.SetParent(row, false);
                SetTopLeft(inputRt, 0f, 26f, RowW, 154f);
                StyleAiInput();
            }
            MakeText(row, "Attribution", "聊天由 AI 网关提供（默认 Magpie）", "Chat is served through your AI gateway (Magpie by default)", 14.5f,
                Role.TextMuted, TextAlignmentOptions.MidlineLeft, 0f, 186f, RowW, 20f);
        }
        else
        {
            AddDescriptionRow(ctx, "未找到 AI 系统提示词输入框。", "AI system prompt input was not found.");
        }

        AddButtonRow(ctx, "清除聊天记录", "Delete Chat History", 200f,
            () =>
            {
                if (deleteHistory != null) deleteHistory.DeleteHistoryFiles();
                var chat = FindFirstObjectByType<ChatOllama>(FindObjectsInactive.Include);
                if (chat != null) chat.ClearChatHistory();
            });
        AddDivider(ctx);
        AddDropdownRow(ctx, "AI 模型", "AI Model", ollamaDropdown);
        AddDropdownRow(ctx, "上下文长度", "Context Length", contextDropdown);
    }

    private void StyleAiInput()
    {
        if (aiPrompt == null) return;
        aiImage = aiPrompt.GetComponent<Image>();
        if (aiImage != null)
        {
            aiImage.sprite = panelSprite;
            aiImage.type = buttonType;
            aiImage.pixelsPerUnitMultiplier = 2f;
            aiImage.material = null;
        }
        aiText = aiPrompt.textComponent;
        aiPlaceholder = aiPrompt.placeholder as Text;

        var legacyFont = SettingsLocalization.ChineseLegacyFont;
        if (aiText != null)
        {
            if (legacyFont != null) aiText.font = legacyFont;
            aiText.fontSize = 17;
            aiText.alignment = TextAnchor.UpperLeft;
            aiText.supportRichText = false;
            aiText.raycastTarget = false;
        }
        if (aiPlaceholder != null)
        {
            if (legacyFont != null) aiPlaceholder.font = legacyFont;
            aiPlaceholder.fontSize = 17;
            aiPlaceholder.fontStyle = FontStyle.Italic;
            aiPlaceholder.alignment = TextAnchor.UpperLeft;
            aiPlaceholder.raycastTarget = false;
        }
        aiPrompt.customCaretColor = true;
    }

    private void BuildSteam(SectionCtx ctx)
    {
        AddToggle(ctx, "花朵光环", "Flower Halo",
            () => GetAccessoryState("Steam Halo"),
            v => SetAccessoryState("Steam Halo", v));
        AddToggle(ctx, "樱花光环", "Sakura Halo",
            () => GetAccessoryState("Sakura Halo"),
            v => SetAccessoryState("Sakura Halo", v));
        AddToggle(ctx, "复古光环", "Retro Halo",
            () => GetAccessoryState("Retro Halo"),
            v => SetAccessoryState("Retro Halo", v));
        AddToggle(ctx, "错误面饰", "Error Face Mask",
            () => GetAccessoryState("Error"),
            v => SetAccessoryState("Error", v));
        AddToggle(ctx, "事件对话", "Event-based Messages",
            () => Data.enableRandomMessages,
            v => SetCommonToggle(x => Data.enableRandomMessages = x, v),
            "拖动或互动时触发角色台词", "Trigger avatar lines on drag and events");
        AddToggle(ctx, "启动时随机角色", "Random Avatar on Start",
            () => Data.enableRandomAvatar,
            v => SetCommonToggle(x => Data.enableRandomAvatar = x, v));
    }

    private void BuildDebug(SectionCtx ctx)
    {
        AddButtonRow(ctx, "强制回收内存", "Run Garbage Collection", 200f,
            () => { if (gcCollect != null) gcCollect.CleanMemory(); });
    }

    private void ApplyLinuxSetting(Action<SaveLoadHandler.SettingsData> apply)
    {
        if (Data == null || apply == null) return;
        apply(Data);
        if (SaveLoadHandler.Instance != null) SaveLoadHandler.Instance.SaveToDisk();
    }

    // ------------------------------------------------------------------ allowed apps page

    private void BuildAllowedAppsPage()
    {
        if (outer == null) return;
        var pgo = new GameObject("AllowedAppsPage", typeof(RectTransform), typeof(Image));
        pgo.layer = 5;
        allowedPage = pgo.GetComponent<RectTransform>();
        allowedPage.SetParent(outer, false);
        float pageW = PanelW - 24f;
        float pageH = PanelH - 56f;
        float listW = pageW - 60f;
        float listH = pageH - 156f;
        SetCenteredRect(allowedPage, new Vector2(0f, 0f), new Vector2(pageW, pageH), 1f);
        var bg = pgo.GetComponent<Image>();
        bg.sprite = panelSprite;
        bg.type = panelType;
        bg.pixelsPerUnitMultiplier = panelPpu;
        bg.material = null;
        bg.color = AllowedPageBg;
        bg.raycastTarget = true;

        var title = MakeRawText(allowedPage, "AllowedTitle", "允许的应用", "Allowed Apps", 28f,
            AllowedTextColor, TextAlignmentOptions.MidlineLeft, 24f, 10f, 320f, 36f);
        title.fontStyle = FontStyles.Bold;

        // Mode switch: every app vs. whitelist.
        var modeWrap = new GameObject("ModeSwitch", typeof(RectTransform), typeof(Image));
        modeWrap.layer = 5;
        var mwRt = modeWrap.GetComponent<RectTransform>();
        mwRt.SetParent(allowedPage, false);
        SetTopLeft(mwRt, 24f, 52f, 264f, 34f);
        var mwImg = modeWrap.GetComponent<Image>();
        mwImg.sprite = panelSprite;
        mwImg.type = panelType;
        mwImg.pixelsPerUnitMultiplier = panelPpu;
        mwImg.material = null;
        mwImg.color = AllowedSurfaceColor;
        mwImg.raycastTarget = false;
        allowedAllSeg = CreateAllowedSegment(mwRt, "AllApps", 2f, "所有应用", "All apps", false);
        allowedWhitelistSeg = CreateAllowedSegment(mwRt, "Whitelist", 134f, "仅白名单", "Whitelist only", true);

        allowedStatus = MakeFixedText(allowedPage, "AllowedStatus", "", 15.5f, AllowedSecondaryColor,
            TextAlignmentOptions.TopLeft, 300f, 48f, pageW - 324f, 44f, false, true);

        // Installed-app list (scroll).
        var scrollGo = new GameObject("AllowedScroll", typeof(RectTransform), typeof(ScrollRect));
        scrollGo.layer = 5;
        var scrollRt = scrollGo.GetComponent<RectTransform>();
        scrollRt.SetParent(allowedPage, false);
        SetTopLeft(scrollRt, 24f, 96f, listW, listH);
        var viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
        viewportGo.layer = 5;
        var viewportRt = viewportGo.GetComponent<RectTransform>();
        viewportRt.SetParent(scrollRt, false);
        viewportRt.anchorMin = Vector2.zero;
        viewportRt.anchorMax = Vector2.one;
        viewportRt.offsetMin = Vector2.zero;
        viewportRt.offsetMax = Vector2.zero;
        var vpImg = viewportGo.GetComponent<Image>();
        vpImg.color = new Color(0f, 0f, 0f, 0f);
        vpImg.raycastTarget = true;

        var contentGo = new GameObject("Content", typeof(RectTransform));
        contentGo.layer = 5;
        allowedListContent = contentGo.GetComponent<RectTransform>();
        allowedListContent.SetParent(viewportRt, false);
        allowedListContent.anchorMin = new Vector2(0f, 1f);
        allowedListContent.anchorMax = new Vector2(1f, 1f);
        allowedListContent.pivot = new Vector2(0f, 1f);
        allowedListContent.anchoredPosition = Vector2.zero;
        allowedListContent.sizeDelta = new Vector2(0f, 0f);
        var vlg = contentGo.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(0, 4, 4, 8);
        vlg.spacing = 6f;
        vlg.childAlignment = TextAnchor.UpperLeft;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        var fitter = contentGo.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

        allowedScroll = scrollGo.GetComponent<ScrollRect>();
        allowedScroll.viewport = viewportRt;
        allowedScroll.content = allowedListContent;
        allowedScroll.horizontal = false;
        allowedScroll.vertical = true;
        allowedScroll.movementType = ScrollRect.MovementType.Clamped;
        allowedScroll.elasticity = 0.08f;
        allowedScroll.inertia = true;
        allowedScroll.decelerationRate = 0.12f;
        allowedScroll.scrollSensitivity = 30f;
        allowedScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        allowedScroll.horizontalScrollbar = null;

        var sbGo = new GameObject("Scrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
        sbGo.layer = 5;
        var sbRt = sbGo.GetComponent<RectTransform>();
        sbRt.SetParent(allowedPage, false);
        SetTopLeft(sbRt, pageW - 24f - 8f, 96f, 8f, listH);
        var sbImg = sbGo.GetComponent<Image>();
        sbImg.sprite = panelSprite;
        sbImg.type = panelSprite != null ? Image.Type.Sliced : Image.Type.Simple;
        sbImg.pixelsPerUnitMultiplier = 4f;
        sbImg.color = new Color(0.10f, 0.11f, 0.14f, 1f);
        sbImg.raycastTarget = true;
        var slideGo = new GameObject("Sliding Area", typeof(RectTransform));
        slideGo.layer = 5;
        var slideRt = slideGo.GetComponent<RectTransform>();
        slideRt.SetParent(sbRt, false);
        slideRt.anchorMin = Vector2.zero;
        slideRt.anchorMax = Vector2.one;
        slideRt.offsetMin = Vector2.zero;
        slideRt.offsetMax = Vector2.zero;
        var handleGo = new GameObject("Handle", typeof(RectTransform), typeof(Image));
        handleGo.layer = 5;
        var handleRt = handleGo.GetComponent<RectTransform>();
        handleRt.SetParent(slideRt, false);
        handleRt.anchorMin = Vector2.zero;
        handleRt.anchorMax = Vector2.one;
        handleRt.offsetMin = Vector2.zero;
        handleRt.offsetMax = Vector2.zero;
        var handleImg = handleGo.GetComponent<Image>();
        handleImg.sprite = panelSprite;
        handleImg.type = panelSprite != null ? Image.Type.Sliced : Image.Type.Simple;
        handleImg.pixelsPerUnitMultiplier = 4f;
        handleImg.color = new Color(0.32f, 0.36f, 0.46f, 1f);
        handleImg.raycastTarget = false;
        var sb = sbGo.GetComponent<Scrollbar>();
        sb.handleRect = handleRt;
        sb.targetGraphic = handleImg;
        sb.direction = Scrollbar.Direction.BottomToTop;
        sb.size = 0.4f;
        sb.navigation = new Navigation { mode = Navigation.Mode.None };
        allowedScroll.verticalScrollbar = sb;

        // Back button, visually separate from the list.
        var backGo = new GameObject("AllowedBack", typeof(RectTransform), typeof(Image), typeof(Button));
        backGo.layer = 5;
        var backRt = backGo.GetComponent<RectTransform>();
        backRt.SetParent(allowedPage, false);
        SetTopLeft(backRt, (pageW - 160f) * 0.5f, pageH - 54f, 160f, 36f);
        var backImg = backGo.GetComponent<Image>();
        backImg.sprite = buttonSprite;
        backImg.type = buttonType;
        backImg.pixelsPerUnitMultiplier = buttonPpu;
        backImg.material = null;
        backImg.color = new Color(0.16f, 0.18f, 0.24f, 1f);
        backImg.raycastTarget = true;
        var backBtn = backGo.GetComponent<Button>();
        backBtn.targetGraphic = backImg;
        ConfigureButtonColors(backBtn);
        backBtn.onClick.AddListener(CloseSubpage);
        var backLabel = MakeRawText(backRt, "Label", "返回", "Back", 18f, AllowedTextColor,
            TextAlignmentOptions.Center, 0f, 0f, 160f, 36f);
        backLabel.fontStyle = FontStyles.Normal;

        allowedPage.gameObject.SetActive(false);
    }

    /// <summary>
    /// Full-panel transparent hit surface placed behind every settings control. It only swallows
    /// clicks that do not land on a button/row: without it a click on an empty part of the panel
    /// would fall through to the window drag handle and move the whole app window.
    /// </summary>
    private void BuildClickBlocker()
    {
        if (outer == null || main == null) return;
        var blockerGo = new GameObject("PanelClickBlocker", typeof(RectTransform), typeof(Image));
        blockerGo.layer = 5;
        clickBlocker = blockerGo.GetComponent<RectTransform>();
        // A child of the move root (OuterMenu) so it moves with the panel; first sibling keeps it
        // behind every control and the page.
        clickBlocker.SetParent(outer, false);
        clickBlocker.anchorMin = clickBlocker.anchorMax = new Vector2(0.5f, 0.5f);
        clickBlocker.pivot = new Vector2(0.5f, 0.5f);
        clickBlocker.sizeDelta = new Vector2(PanelW, PanelH);
        clickBlocker.anchoredPosition = Vector2.zero;
        clickBlocker.localScale = Vector3.one;
        clickBlocker.localRotation = Quaternion.identity;
        var img = blockerGo.GetComponent<Image>();
        img.color = new Color(0f, 0f, 0f, 0f);
        img.raycastTarget = true;
        clickBlocker.SetAsFirstSibling();
    }

    /// <summary>Visible outer border of the panel (purely decorative - the panel is not draggable).</summary>
    private void BuildPanelFrame()
    {
        if (outer == null || main == null) return;
        var frameGo = new GameObject("PanelFrame", typeof(RectTransform));
        frameGo.layer = 5;
        panelFrame = frameGo.GetComponent<RectTransform>();
        panelFrame.SetParent(outer, false);
        panelFrame.anchorMin = panelFrame.anchorMax = new Vector2(0.5f, 0.5f);
        panelFrame.pivot = new Vector2(0.5f, 0.5f);
        panelFrame.sizeDelta = new Vector2(PanelW, PanelH);
        panelFrame.anchoredPosition = Vector2.zero;
        panelFrame.localScale = Vector3.one;
        panelFrame.localRotation = Quaternion.identity;
        panelFrame.SetAsLastSibling();

        MakeImage(panelFrame, "BorderTop", null, Image.Type.Simple, Role.TextMuted, 0f, 0f, PanelW, 1.5f);
        MakeImage(panelFrame, "BorderBottom", null, Image.Type.Simple, Role.TextMuted, 0f, PanelH - 1.5f, PanelW, 1.5f);
        MakeImage(panelFrame, "BorderLeft", null, Image.Type.Simple, Role.TextMuted, 0f, 0f, 1.5f, PanelH);
        MakeImage(panelFrame, "BorderRight", null, Image.Type.Simple, Role.TextMuted, PanelW - 1.5f, 0f, 1.5f, PanelH);
    }

    private Image CreateAllowedSegment(Transform parent, string name, float x, string zh, string en, bool whitelist)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.layer = 5;
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        SetTopLeft(rt, x, 2f, 128f, 30f);
        var img = go.GetComponent<Image>();
        img.sprite = buttonSprite;
        img.type = buttonSprite != null ? buttonType : Image.Type.Simple;
        img.pixelsPerUnitMultiplier = buttonPpu;
        img.raycastTarget = true;
        var btn = go.GetComponent<Button>();
        btn.targetGraphic = img;
        ConfigureButtonColors(btn);
        btn.onClick.AddListener(() => SetAllowedWhitelistMode(whitelist));
        var label = MakeRawText(rt, "Label", zh, en, 15.5f, AllowedSecondaryColor,
            TextAlignmentOptions.Center, 0f, 0f, 128f, 30f);
        label.fontStyle = FontStyles.Normal;
        if (whitelist) allowedWhitelistLabel = label; else allowedAllLabel = label;
        return img;
    }

    private void OpenAllowedAppsPage()
    {
        if (main == null || allowedPage == null) return;
        subpage = Subpage.Allowed;
        main.gameObject.SetActive(false);
        var footer = outer.Find("FooterToggles");
        if (footer != null) footer.gameObject.SetActive(false);
        if (headerToggles != null) headerToggles.gameObject.SetActive(false);
        var vrm = outer.Find("VRMMenu");
        if (vrm != null) vrm.gameObject.SetActive(false);
        if (modelsBackButton != null) modelsBackButton.gameObject.SetActive(false);
        allowedPage.gameObject.SetActive(true);
        RefreshAllowedPage(true);
    }

    private void SetAllowedWhitelistMode(bool whitelist)
    {
        if (Data == null) return;
        if (Data.onlyAllowedApps == whitelist) return;
        Data.onlyAllowedApps = whitelist;
        if (SaveLoadHandler.Instance != null) SaveLoadHandler.Instance.SaveToDisk();
        SaveLoadHandler.SyncAllowedAppsToAllAvatars();
        RefreshAllowedPage(false);
    }

    private void RefreshAllowedPage(bool forceScan = false)
    {
        if (allowedPage == null || allowedListContent == null) return;
        var data = Data;
        bool whitelist = data != null && data.onlyAllowedApps;
        if (data != null && data.allowedApps == null) data.allowedApps = new List<string>();
        var list = data != null ? data.allowedApps : null;

        if (allowedAllSeg != null) allowedAllSeg.color = !whitelist ? AllowedAccentColor : Color.clear;
        if (allowedWhitelistSeg != null) allowedWhitelistSeg.color = whitelist ? AllowedAccentColor : Color.clear;
        if (allowedAllLabel != null) allowedAllLabel.color = !whitelist ? Color.white : AllowedSecondaryColor;
        if (allowedWhitelistLabel != null) allowedWhitelistLabel.color = whitelist ? Color.white : AllowedSecondaryColor;

        var apps = InstalledAppCatalog.Get(forceScan);
        var legacyKeys = new List<string>();
        if (list != null)
        {
            for (int i = 0; i < list.Count; i++)
            {
                string key = list[i];
                if (!string.IsNullOrEmpty(key) && InstalledAppCatalog.Find(key) == null) legacyKeys.Add(key);
            }
        }

        for (int i = allowedListContent.childCount - 1; i >= 0; i--)
        {
            Transform c = allowedListContent.GetChild(i);
            c.SetParent(null, false);
            Destroy(c.gameObject);
        }
        allowedRows.Clear();

        for (int i = 0; i < legacyKeys.Count; i++)
        {
            var row = CreateAllowedRow(legacyKeys[i], true, true, null);
            allowedRows.Add(row);
        }
        for (int i = 0; i < apps.Count; i++)
        {
            var app = apps[i];
            bool selected = list != null && IsAllowedKeySelected(list, app.DesktopId);
            var row = CreateAllowedRow(app.DesktopId, false, selected, app);
            allowedRows.Add(row);
        }
        if (allowedRows.Count == 0)
        {
            var empty = MakeFixedText(allowedListContent, "AllowedEmpty",
                IsChineseNow ? "未检测到已安装的应用" : "No installed applications found.",
                17f, AllowedSecondaryColor, TextAlignmentOptions.TopLeft, 4f, 8f, 460f, 34f);
            var le = empty.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 36f;
            le.minHeight = 36f;
        }

        UpdateAllowedRowVisuals();
        UpdateAllowedStatus();
        if (allowedScroll != null)
        {
            allowedScroll.StopMovement();
            allowedScroll.verticalNormalizedPosition = 1f;
        }
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(allowedListContent);
    }

    private AllowedRow CreateAllowedRow(string key, bool legacy, bool selected, InstalledAppCatalog.InstalledApp app)
    {
        var go = new GameObject("AllowedRow", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        go.layer = 5;
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(allowedListContent, false);
        SetTopLeft(rt, 0f, 0f, 520f, 46f);
        var le = go.GetComponent<LayoutElement>();
        le.preferredHeight = 46f;
        le.minHeight = 46f;
        le.flexibleHeight = 0f;

        var bg = go.GetComponent<Image>();
        bg.sprite = panelSprite;
        bg.type = panelSprite != null ? Image.Type.Sliced : Image.Type.Simple;
        bg.pixelsPerUnitMultiplier = buttonPpu;
        bg.material = null;
        bg.color = AllowedSurfaceColor;
        bg.raycastTarget = true;
        var btn = go.GetComponent<Button>();
        btn.targetGraphic = bg;
        ConfigureButtonColors(btn);

        var row = new AllowedRow { key = key, legacy = legacy, selected = selected, background = bg, button = btn };
        string label = legacy ? key : app.DisplayName(IsChineseNow);
        row.label = MakeFixedText(rt, "Label", label, 18f, AllowedTextColor,
            TextAlignmentOptions.MidlineLeft, 14f, 0f, 452f, 46f);
        row.label.overflowMode = TextOverflowModes.Ellipsis;

        row.box = MakeImage(rt, "CheckBox", panelSprite, Image.Type.Sliced, null, 486f, 11f, 24f, 24f);
        row.box.pixelsPerUnitMultiplier = 4f;
        row.box.material = null;
        row.box.color = AllowedSurfaceColor;
        row.box.raycastTarget = false;
        row.check = MakeFixedText(row.box.transform, "Tick", "\u2713", 15f, Color.white,
            TextAlignmentOptions.Center, 0f, 0f, 24f, 24f);
        row.check.fontStyle = FontStyles.Bold;
        btn.onClick.AddListener(() => ToggleAllowedRow(row));
        return row;
    }

    private void ToggleAllowedRow(AllowedRow row)
    {
        if (row == null || Data == null || !Data.onlyAllowedApps) return;
        if (Data.allowedApps == null) Data.allowedApps = new List<string>();
        bool wasSelected = row.legacy ? Data.allowedApps.Contains(row.key) : IsAllowedKeySelected(Data.allowedApps, row.key);
        if (row.legacy)
        {
            Data.allowedApps.Remove(row.key);
            row.selected = false;
            if (row.button != null) row.button.gameObject.SetActive(false);
        }
        else if (wasSelected)
        {
            RemoveAllowedKey(Data.allowedApps, row.key);
            row.selected = false;
        }
        else
        {
            RemoveAllowedKey(Data.allowedApps, row.key);
            Data.allowedApps.Add(row.key);
            row.selected = true;
        }
        if (SaveLoadHandler.Instance != null) SaveLoadHandler.Instance.SaveToDisk();
        SaveLoadHandler.SyncAllowedAppsToAllAvatars();
        UpdateAllowedRowVisuals();
        UpdateAllowedStatus();
    }

    // Whitelist keys saved by older builds may carry a ".desktop" suffix or a display name;
    // compare through the installed-app catalog so those still light up the right checkbox.
    private static bool IsAllowedKeySelected(List<string> list, string key)
    {
        if (list == null || string.IsNullOrEmpty(key)) return false;
        var app = InstalledAppCatalog.Find(key);
        for (int i = 0; i < list.Count; i++)
        {
            string k = list[i];
            if (string.IsNullOrEmpty(k)) continue;
            if (string.Equals(k, key, StringComparison.OrdinalIgnoreCase)) return true;
            if (app == null) continue;
            var other = InstalledAppCatalog.Find(k);
            if (other != null && ReferenceEquals(other, app)) return true;
            if (string.Equals(other != null ? other.DesktopId : null, app.DesktopId, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    private static void RemoveAllowedKey(List<string> list, string key)
    {
        if (list == null) return;
        var app = InstalledAppCatalog.Find(key);
        for (int i = list.Count - 1; i >= 0; i--)
        {
            string k = list[i];
            if (string.IsNullOrEmpty(k)) continue;
            bool same = string.Equals(k, key, StringComparison.OrdinalIgnoreCase);
            if (!same && app != null)
            {
                var other = InstalledAppCatalog.Find(k);
                same = other != null && ReferenceEquals(other, app);
            }
            if (same) list.RemoveAt(i);
        }
    }

    private void UpdateAllowedRowVisuals()
    {
        bool whitelist = Data != null && Data.onlyAllowedApps;
        for (int i = 0; i < allowedRows.Count; i++)
        {
            var row = allowedRows[i];
            if (row == null || row.button == null) continue;
            bool selected = row.selected;
            if (row.background != null)
                row.background.color = whitelist && selected ? AllowedRowSelectedColor : AllowedSurfaceColor;
            if (row.box != null)
                row.box.color = whitelist && selected ? AllowedAccentColor : new Color(0.22f, 0.25f, 0.32f, 1f);
            if (row.check != null) row.check.gameObject.SetActive(whitelist && selected);
            if (row.label != null) row.label.color = whitelist ? AllowedTextColor : AllowedSecondaryColor;
            row.button.interactable = whitelist;
        }
    }

    private void UpdateAllowedStatus()
    {
        if (allowedStatus == null) return;
        if (Data == null) { allowedStatus.text = ""; return; }
        if (!Data.onlyAllowedApps)
        {
            allowedStatus.text = IsChineseNow
                ? "任何正在播放音频的应用都会触发舞蹈。"
                : "Every app playing audio can trigger dancing.";
            allowedStatus.color = AllowedSecondaryColor;
            return;
        }
        int count = Data.allowedApps != null ? Data.allowedApps.Count : 0;
        if (count == 0)
        {
            allowedStatus.text = IsChineseNow
                ? "白名单为空：不会因音频触发舞蹈。请勾选下方应用。"
                : "Whitelist is empty: audio will not trigger dancing. Pick apps below.";
            allowedStatus.color = AllowedWarnColor;
            return;
        }
        allowedStatus.text = IsChineseNow
            ? "仅已勾选的应用会触发舞蹈（已选 " + count + " 个）。"
            : "Only checked apps trigger dancing (" + count + " selected).";
        allowedStatus.color = AllowedSecondaryColor;
    }

    private void OpenModelsPage()
    {
        if (main == null) return;
        subpage = Subpage.Models;
        main.gameObject.SetActive(false);
        var footer = outer.Find("FooterToggles");
        if (footer != null) footer.gameObject.SetActive(false);
        if (headerToggles != null) headerToggles.gameObject.SetActive(false);
        if (allowedPage != null) allowedPage.gameObject.SetActive(false);
        var vrm = outer.Find("VRMMenu");
        if (vrm != null) vrm.gameObject.SetActive(true);
        if (modelsBackButton != null) modelsBackButton.gameObject.SetActive(true);
    }

    private void CloseSubpage()
    {
        subpage = Subpage.None;
        if (outer == null) return;
        var vrm = outer.Find("VRMMenu");
        if (vrm != null) vrm.gameObject.SetActive(false);
        var legacyAllowed = outer.Find("AllowedSoundApps");
        if (legacyAllowed != null) legacyAllowed.gameObject.SetActive(false);
        if (allowedPage != null) allowedPage.gameObject.SetActive(false);
        if (main != null) main.gameObject.SetActive(true);
        var footer = outer.Find("FooterToggles");
        if (footer != null) footer.gameObject.SetActive(true);
        if (modelsBackButton != null) modelsBackButton.gameObject.SetActive(false);
        if (modelsButton != null) modelsButton.gameObject.SetActive(true);
        if (loadModelButton != null) loadModelButton.gameObject.SetActive(true);
        if (resetButton != null) resetButton.gameObject.SetActive(true);
        if (headerToggles != null) headerToggles.gameObject.SetActive(false);
    }

    private void ResetToMainPage()
    {
        if (outer == null || main == null) return;
        CloseSubpage();
        PlacePanelOnOpen();
    }

    // ------------------------------------------------------------------ panel placement

    /// <summary>Smallest gap kept between the panel and the window edge.</summary>
    private const float EdgePadding = 8f;

    /// <summary>
    /// The avatar has to sit at least this fraction of the window width off-centre before the
    /// panel changes sides. Inside the band both sides are "fine", so the panel stays left.
    /// </summary>
    private const float AvatarSideMargin = 0.06f;

    /// <summary>Which half of the window the panel docks into.</summary>
    private enum DockSide { Left, Right }

    private Vector2 GetPanelBoundsSize()
    {
        var b = outer != null ? outer.parent as RectTransform : null;
        if (b != null && b.rect.width > 200f && b.rect.height > 200f) return b.rect.size;
        return new Vector2(1536f, 1024f);
    }

    private Vector2 ClampPanelPosition(Vector2 pos)
    {
        // Keeps the panel fully inside the window with a small margin. The panel is placed once
        // on open (see PlacePanelOnOpen), so this is the only position rule.
        Vector2 boundsSize = GetPanelBoundsSize();
        float minX = -boundsSize.x * 0.5f + PanelW * 0.5f + EdgePadding;
        float maxX = boundsSize.x * 0.5f - PanelW * 0.5f - EdgePadding;
        float minY = -boundsSize.y * 0.5f + PanelH * 0.5f + EdgePadding;
        float maxY = boundsSize.y * 0.5f - PanelH * 0.5f - EdgePadding;
        if (minX > maxX) { minX = 0f; maxX = 0f; }
        if (minY > maxY) { minY = 0f; maxY = 0f; }
        return new Vector2(Mathf.Clamp(pos.x, minX, maxX), Mathf.Clamp(pos.y, minY, maxY));
    }

    private void ApplyPanelPosition(Vector2 pos)
    {
        if (outer == null || main == null) return;
        outer.anchoredPosition = pos;
    }

    /// <summary>Horizontal panel position for a dock side, in canvas units.</summary>
    private float GetDockX(DockSide side)
    {
        float docked = GetPanelBoundsSize().x * 0.5f - PanelW * 0.5f - DockMargin;
        return side == DockSide.Left ? -docked : docked;
    }

    private void PlacePanelOnOpen()
    {
        if (outer == null || main == null) return;
        bool hasAvatar = TryGetAvatarScreenX(out float avatarX);

        // Judge the sides against the part of the window that is actually on screen: with the app
        // window hanging off a monitor edge the visible area (and its centre) is narrower/offset.
        GetVisibleClientXRange(out float visMin, out float visMax);
        float visibleCentre = (visMin + visMax) * 0.5f;
        float margin = (visMax - visMin) * AvatarSideMargin;

        // Avatar left of the visible centre -> panel right; on the right or centred -> panel left.
        DockSide side = DockSide.Left;
        if (hasAvatar && avatarX < visibleCentre - margin)
            side = DockSide.Right;

        // Never park the panel in the part of the window that is off the screen: if the chosen
        // side would be clipped there, use the other side when that one is fully visible.
        if (!DockFitsOnScreen(side, visMin, visMax))
        {
            DockSide other = side == DockSide.Left ? DockSide.Right : DockSide.Left;
            if (DockFitsOnScreen(other, visMin, visMax)) side = other;
        }

        Vector2 pos = ClampToVisibleX(new Vector2(GetDockX(side), PanelY), visMin, visMax);
        pos = ClampPanelPosition(pos);
        ApplyPanelPosition(pos);
        lastBoundsSize = GetPanelBoundsSize();
        placementPending = !hasAvatar;
        placementRetryAt = Time.unscaledTime + 0.25f;
        placementDeadline = Time.unscaledTime + 45f;
        if (VerboseLog)
            Debug.Log("[SettingsPlace] dock=" + side + " pos=" + pos +
                  " avatarX=" + (hasAvatar ? avatarX.ToString("0") : "none") +
                  " visible=[" + visMin.ToString("0") + ".." + visMax.ToString("0") + "]" +
                  (hasAvatar ? "" : " cam=" + (Camera.main != null)));
    }

    /// <summary>Test hook: dock the panel to a fixed side without measuring the avatar.</summary>
    public void DebugDock(string side)
    {
        if (outer == null) return;
        DockSide s = side == "right" ? DockSide.Right : DockSide.Left;
        ApplyPanelPosition(ClampPanelPosition(new Vector2(GetDockX(s), PanelY)));
        placementPending = false;
        if (VerboseLog) Debug.Log("[SettingsPlace] debug-dock=" + s);
    }

    // ---- screen visibility helpers -------------------------------------------------------

    /// <summary>
    /// Horizontal client-pixel range of the window that is actually on a monitor. A window
    /// parked against the right screen edge has its right part off-screen; a panel docked there
    /// would be invisible. Falls back to the full width when the window geometry is unknown.
    /// </summary>
    private void GetVisibleClientXRange(out float minX, out float maxX)
    {
        minX = 0f;
        maxX = Screen.width;
        var wm = WindowManager.Instance;
        if (wm == null) return;
        wm.QueryMonitors();
        if (!wm.GetWindowRect(out RectInt win) || win.width <= 0 || win.height <= 0) return;

        float visMin = float.MaxValue, visMax = float.MinValue;
        foreach (var mon in wm.GetAllMonitors().Values)
        {
            float a = Mathf.Max(win.x, mon.x);
            float b = Mathf.Min(win.x + win.width, mon.x + mon.width);
            if (b > a) { visMin = Mathf.Min(visMin, a); visMax = Mathf.Max(visMax, b); }
        }
        if (visMax <= visMin) return; // window completely off-screen: keep the full range

        float scale = Screen.width / (float)win.width;
        minX = Mathf.Clamp((visMin - win.x) * scale, 0f, Screen.width);
        maxX = Mathf.Clamp((visMax - win.x) * scale, 0f, Screen.width);
    }

    /// <summary>Canvas X -> client pixel X (both X only; the overlay canvas maps 1:1 to pixels).</summary>
    private float LocalToClientX(float localX)
    {
        var boundsRt = outer != null ? outer.parent as RectTransform : null;
        if (boundsRt == null) return localX + Screen.width * 0.5f;
        Vector3 world = boundsRt.TransformPoint(new Vector3(localX, 0f, 0f));
        return RectTransformUtility.WorldToScreenPoint(null, world).x;
    }

    private bool DockFitsOnScreen(DockSide side, float visMin, float visMax)
    {
        float x = GetDockX(side);
        float pMin = LocalToClientX(x - PanelW * 0.5f);
        float pMax = LocalToClientX(x + PanelW * 0.5f);
        return pMin >= visMin - 0.5f && pMax <= visMax + 0.5f;
    }

    /// <summary>Shifts the panel horizontally so it stays inside the on-screen part of the window.</summary>
    private Vector2 ClampToVisibleX(Vector2 pos, float visMin, float visMax)
    {
        float pMin = LocalToClientX(pos.x - PanelW * 0.5f);
        float pMax = LocalToClientX(pos.x + PanelW * 0.5f);
        float avail = visMax - visMin;
        float shift = 0f;
        if (avail < pMax - pMin)
            shift = (visMin + visMax) * 0.5f - (pMin + pMax) * 0.5f;
        else if (pMin < visMin) shift = visMin - pMin;
        else if (pMax > visMax) shift = visMax - pMax;
        if (Mathf.Abs(shift) < 0.01f) return pos;
        float unitsPerPixel = (pMax - pMin) > 0.01f ? PanelW / (pMax - pMin) : 1f;
        return new Vector2(pos.x + shift * unitsPerPixel, pos.y);
    }

    // ---- avatar position -----------------------------------------------------------------

    /// <summary>
    /// Horizontal screen X of the avatar's body centre (hips), falling back to the head, the
    /// model transform and finally the mesh bounds. False when there is no avatar to measure.
    /// </summary>
    private bool TryGetAvatarScreenX(out float centerX)
    {
        centerX = Screen.width * 0.5f;
        var cam = Camera.main;
        if (cam == null) return false;

        // The live avatar animator is the most reliable handle (SwingController follows bones the
        // same way); fall back to the loader's current model, then to the generic "Model" object.
        Animator anim = null;
        var receiver = FindFirstObjectByType<AvatarAnimatorReceiver>(FindObjectsInactive.Include);
        if (receiver != null) anim = receiver.avatarAnimator;
        if (anim == null)
        {
            var loader = FindFirstObjectByType<VRMLoader>(FindObjectsInactive.Include);
            GameObject model = loader != null ? loader.GetCurrentModel() : null;
            if (model != null) anim = model.GetComponentInChildren<Animator>(true);
        }
        if (anim == null)
        {
            var model = GameObject.Find("Model");
            if (model != null) anim = model.GetComponentInChildren<Animator>(true);
        }

        if (anim != null && anim.isHuman && anim.avatar != null && anim.avatar.isValid)
        {
            HumanBodyBones[] order = { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Head };
            foreach (var bone in order)
            {
                var t = anim.GetBoneTransform(bone);
                if (t == null) continue;
                Vector3 sp = cam.WorldToScreenPoint(t.position);
                if (sp.z <= 0f) continue; // behind the camera
                centerX = ApplyAvatarShift(sp.x);
                if (System.Environment.GetEnvironmentVariable("MATE_SETTINGS_AVATAR_LOG") == "1")
                    Debug.Log("[SettingsPlace] avatar bone=" + bone + " x=" + sp.x.ToString("0") +
                              " anim=" + anim.name + " root=" + anim.transform.root.name);
                return true;
            }
        }
        if (anim != null)
        {
            Vector3 sp = cam.WorldToScreenPoint(anim.transform.position);
            if (sp.z > 0f) { centerX = ApplyAvatarShift(sp.x); return true; }
        }
        return false;
    }

    /// <summary>Test hook: pretend the avatar sits this many pixels further right.</summary>
    private static float ApplyAvatarShift(float x)
    {
        string shiftEnv = System.Environment.GetEnvironmentVariable("MATE_SETTINGS_AVATAR_SHIFT");
        return !string.IsNullOrEmpty(shiftEnv) && float.TryParse(shiftEnv, out float shift) ? x + shift : x;
    }

    // ------------------------------------------------------------------ widget builders

    private RectTransform CreateRow(SectionCtx ctx, float height)
    {
        var go = new GameObject("Row", typeof(RectTransform), typeof(Image));
        go.layer = 5;
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(ctx.root, false);
        SetTopLeft(rt, 0f, ctx.y, RowW, height);
        var img = go.GetComponent<Image>();
        img.color = new Color(1f, 1f, 1f, 0f);
        img.raycastTarget = true;
        ctx.y += height + 4f;
        return rt;
    }

    private void AddToggle(SectionCtx ctx, string zh, string en, Func<bool> get, Action<bool> set,
        string descZh = null, string descEn = null)
    {
        bool hasDesc = !string.IsNullOrEmpty(descZh);
        float h = hasDesc ? 62f : 42f;
        var row = CreateRow(ctx, h);
        var rowImg = row.GetComponent<Image>();
        var rowButton = row.gameObject.AddComponent<Button>();
        rowButton.targetGraphic = rowImg;
        rowButton.transition = Selectable.Transition.None;
        rowButton.navigation = new Navigation { mode = Navigation.Mode.None };

        float labelY = hasDesc ? 0f : 7f;
        MakeText(row, "Label", zh, en, 22f, Role.TextPrimary,
            TextAlignmentOptions.MidlineLeft, 0f, labelY, RowW - 66f, 28f);
        if (hasDesc)
        {
            MakeText(row, "Desc", descZh, descEn, 16f, Role.TextMuted,
                TextAlignmentOptions.MidlineLeft, 0f, 29f, RowW - 66f, 30f, false, true);
        }

        float swY = (h - 26f) * 0.5f;
        var track = MakeImage(row, "Switch", buttonSprite, buttonSprite != null ? buttonType : Image.Type.Simple,
            Role.SwitchOff, RowW - 48f, swY, 46f, 26f);
        track.pixelsPerUnitMultiplier = 4f;
        var knob = MakeImage(track.transform, "Knob", sliderHandleSprite, Image.Type.Simple, Role.Knob, 0f, 0f, 20f, 20f);
        themed.RemoveAll(t => t.graphic == knob);
        var knobRt = knob.rectTransform;
        knobRt.anchorMin = knobRt.anchorMax = new Vector2(0f, 0.5f);
        knobRt.pivot = new Vector2(0.5f, 0.5f);
        knobRt.sizeDelta = new Vector2(20f, 20f);
        knobRt.anchoredPosition = new Vector2(13f, 0f);

        var widget = new ToggleWidget { get = get, track = track, knob = knob };
        toggleWidgets.Add(widget);
        rowButton.onClick.AddListener(() =>
        {
            bool next = !widget.get();
            set(next);
            RefreshToggle(widget);
        });
    }

    private void AddSlider(SectionCtx ctx, string zh, string en, float min, float max, bool whole,
        Func<float> get, Action<float> set,
        Func<float, string> format, Slider mirrorOld)
    {
        var row = CreateRow(ctx, 54f);
        MakeText(row, "Label", zh, en, 22f, Role.TextPrimary,
            TextAlignmentOptions.MidlineLeft, 0f, 2f, RowW - 112f, 28f);
        var valueText = MakeText(row, "Value", "", "", 18f, Role.TextSecondary,
            TextAlignmentOptions.MidlineRight, RowW - 100f, 2f, 100f, 28f);
        localized.RemoveAll(l => l.text == valueText);

        var slider = CreateSlider(row, 0f, 30f, RowW, 22f, min, max, whole, get(),
            out var track, out var fill, out var handle);
        var sw = new SliderWidget
        {
            slider = slider, track = track, fill = fill, handle = handle, valueText = valueText,
            get = get, format = format, set = set, mirrorOld = mirrorOld
        };
        slider.onValueChanged.AddListener(v =>
        {
            if (sw.suppress) return;
            if (sw.mirrorOld != null) sw.mirrorOld.SetValueWithoutNotify(v);
            sw.set(v);
            UpdateSliderText(sw, v);
        });
        sliderWidgets.Add(sw);

        if (zh == "角色大小")
        {
            avatarOldSlider = mirrorOld;
            avatarNewSlider = slider;
            avatarWidget = sw;
        }
        UpdateSliderText(sw, get());
    }

    private Slider CreateSlider(Transform parent, float x, float y, float w, float h,
        float min, float max, bool whole, float initial, out Image track, out Image fill, out Image handle)
    {
        var go = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
        go.layer = 5;
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        SetTopLeft(rt, x, y, w, h);

        var slider = go.GetComponent<Slider>();
        var hit = go.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);
        hit.raycastTarget = true;
        slider.direction = Slider.Direction.LeftToRight;
        slider.transition = Selectable.Transition.ColorTint;
        slider.navigation = new Navigation { mode = Navigation.Mode.None };
        slider.minValue = min;
        slider.maxValue = max;
        slider.wholeNumbers = whole;
        slider.value = Mathf.Clamp(initial, min, max);

        track = MakeImage(rt, "Track", null, Image.Type.Simple, Role.Track, 0f, 0f, w, 4f);
        var trackImg = track;
        themed.RemoveAll(t => t.graphic == trackImg);
        var trackRt = track.rectTransform;
        trackRt.anchorMin = new Vector2(0f, 0.5f);
        trackRt.anchorMax = new Vector2(1f, 0.5f);
        trackRt.pivot = new Vector2(0.5f, 0.5f);
        trackRt.anchoredPosition = Vector2.zero;
        trackRt.sizeDelta = new Vector2(0f, 4f);

        var fillAreaGo = new GameObject("Fill Area", typeof(RectTransform));
        fillAreaGo.layer = 5;
        var fillAreaRt = fillAreaGo.GetComponent<RectTransform>();
        fillAreaRt.SetParent(rt, false);
        fillAreaRt.anchorMin = new Vector2(0f, 0.5f);
        fillAreaRt.anchorMax = new Vector2(1f, 0.5f);
        fillAreaRt.pivot = new Vector2(0.5f, 0.5f);
        fillAreaRt.anchoredPosition = Vector2.zero;
        fillAreaRt.sizeDelta = new Vector2(0f, 4f);

        fill = MakeImage(fillAreaRt, "Fill", null, Image.Type.Simple, Role.Accent, 0f, 0f, w, 4f);
        var fillImg = fill;
        themed.RemoveAll(t => t.graphic == fillImg);
        var fillRt = fill.rectTransform;
        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = Vector2.one;
        fillRt.pivot = new Vector2(0.5f, 0.5f);
        fillRt.anchoredPosition = Vector2.zero;
        fillRt.sizeDelta = Vector2.zero;

        var handleAreaGo = new GameObject("Handle Slide Area", typeof(RectTransform));
        handleAreaGo.layer = 5;
        var handleAreaRt = handleAreaGo.GetComponent<RectTransform>();
        handleAreaRt.SetParent(rt, false);
        handleAreaRt.anchorMin = Vector2.zero;
        handleAreaRt.anchorMax = Vector2.one;
        handleAreaRt.pivot = new Vector2(0.5f, 0.5f);
        handleAreaRt.offsetMin = new Vector2(8f, 0f);
        handleAreaRt.offsetMax = new Vector2(-8f, 0f);

        handle = MakeImage(handleAreaRt, "Handle", sliderHandleSprite, Image.Type.Simple, Role.Accent, 0f, 0f, 16f, 16f);
        var handleImg = handle;
        themed.RemoveAll(t => t.graphic == handleImg);
        var handleRt = handle.rectTransform;
        handleRt.anchorMin = handleRt.anchorMax = new Vector2(0f, 0.5f);
        handleRt.pivot = new Vector2(0.5f, 0.5f);
        // Slider.UpdateVisuals stretches the handle vertically in its parent; compensate so the
        // circle stays 16x16 instead of becoming an oval.
        handleRt.sizeDelta = new Vector2(16f, -6f);
        handleRt.anchoredPosition = Vector2.zero;

        slider.fillRect = fillRt;
        slider.handleRect = handleRt;
        slider.targetGraphic = handle;
        var cb = slider.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = Color.white;
        cb.pressedColor = new Color(0.88f, 0.88f, 0.88f, 1f);
        cb.selectedColor = Color.white;
        cb.disabledColor = new Color(1f, 1f, 1f, 0.4f);
        cb.colorMultiplier = 1f;
        cb.fadeDuration = 0.08f;
        slider.colors = cb;
        return slider;
    }

    private void AddDropdownRow(SectionCtx ctx, string zh, string en, TMP_Dropdown dropdown)
    {
        var row = CreateRow(ctx, 50f);
        MakeText(row, "Label", zh, en, 22f, Role.TextPrimary,
            TextAlignmentOptions.MidlineLeft, 0f, 11f, RowW - 236f, 28f);
        if (dropdown == null) return;
        var widget = PrepareDropdown(dropdown, row, RowW - 220f, 7f, 220f, 36f);
        if (widget != null) dropdownWidgets.Add(widget);
    }

    private DropdownWidget PrepareDropdown(TMP_Dropdown dd, RectTransform row, float x, float y, float w, float h)
    {
        if (dd == null) return null;
        var rt = dd.transform as RectTransform;
        rt.SetParent(row, false);
        SetTopLeft(rt, x, y, w, h);

        // Hide the legacy title texts shipped with the original dropdowns.
        for (int i = rt.childCount - 1; i >= 0; i--)
        {
            var child = rt.GetChild(i);
            if (child == dd.template) continue;
            if (dd.captionText != null && child == dd.captionText.transform) continue;
            if (child.name == "Arrow" || child.name == "Label") continue;
            if (child.name == "Title" || child.name == "Text")
            {
                child.gameObject.SetActive(false);
            }
        }

        var widget = new DropdownWidget { dropdown = dd };
        widget.rootImage = dd.GetComponent<Image>();
        if (widget.rootImage != null)
        {
            widget.rootImage.sprite = panelSprite;
            widget.rootImage.type = buttonType;
            widget.rootImage.pixelsPerUnitMultiplier = 2f;
            widget.rootImage.material = null;
        }
        widget.caption = dd.captionText;
        widget.arrow = FindDeep<Image>(rt, "Arrow");
        if (widget.arrow != null) widget.arrow.material = null;

        if (widget.caption != null)
        {
            var crt = widget.caption.rectTransform;
            crt.SetParent(rt, false);
            crt.anchorMin = new Vector2(0f, 0f);
            crt.anchorMax = new Vector2(1f, 1f);
            crt.pivot = new Vector2(0.5f, 0.5f);
            crt.offsetMin = new Vector2(13f, 0f);
            crt.offsetMax = new Vector2(-32f, 0f);
            widget.caption.font = baseFont != null ? baseFont : widget.caption.font;
            widget.caption.fontSize = 19f;
            widget.caption.alignment = TextAlignmentOptions.MidlineLeft;
            widget.caption.textWrappingMode = TextWrappingModes.NoWrap;
            widget.caption.overflowMode = TextOverflowModes.Ellipsis;
            widget.caption.enableAutoSizing = false;
            widget.caption.raycastTarget = false;
            // The legacy dropdown captions carried wide tracking (characterSpacing=20), which
            // made model names look like "g roup / auto-deeps...". Reset the inherited spacing.
            widget.caption.characterSpacing = 0f;
            widget.caption.wordSpacing = 0f;
            widget.caption.lineSpacing = 0f;
            widget.caption.paragraphSpacing = 0f;
        }

        if (widget.arrow != null)
        {
            var art = widget.arrow.rectTransform;
            art.anchorMin = art.anchorMax = new Vector2(1f, 0.5f);
            art.pivot = new Vector2(0.5f, 0.5f);
            art.anchoredPosition = new Vector2(-16f, 0f);
            art.sizeDelta = new Vector2(12f, 12f);
            art.localScale = Vector3.one;
            widget.arrow.raycastTarget = false;
            widget.arrow.preserveAspect = true;
        }

        var template = dd.template;
        if (template != null)
        {
            template.SetParent(rt, false);
            template.anchorMin = new Vector2(0f, 1f);
            template.anchorMax = new Vector2(1f, 1f);
            template.pivot = new Vector2(0.5f, 1f);
            template.anchoredPosition = new Vector2(0f, -40f);
            template.sizeDelta = new Vector2(0f, 196f);
            template.localScale = Vector3.one;
            widget.templateBg = template.GetComponent<Image>();
            if (widget.templateBg != null)
            {
                widget.templateBg.sprite = panelSprite;
                widget.templateBg.type = buttonType;
                widget.templateBg.pixelsPerUnitMultiplier = 2f;
                widget.templateBg.material = null;
            }

            var viewport = template.Find("Viewport") as RectTransform;
            if (viewport != null)
            {
                viewport.anchorMin = Vector2.zero;
                viewport.anchorMax = Vector2.one;
                viewport.offsetMin = Vector2.zero;
                viewport.offsetMax = new Vector2(-8f, 0f);
                widget.viewportImage = viewport.GetComponent<Image>();
                if (widget.viewportImage != null) widget.viewportImage.material = null;
            }
            var scrollbar = template.Find("Scrollbar") as RectTransform;
            if (scrollbar != null)
            {
                scrollbar.anchorMin = new Vector2(1f, 0f);
                scrollbar.anchorMax = new Vector2(1f, 1f);
                scrollbar.pivot = new Vector2(1f, 1f);
                scrollbar.anchoredPosition = Vector2.zero;
                scrollbar.sizeDelta = new Vector2(6f, 0f);
                widget.scrollBg = scrollbar.GetComponent<Image>();
                if (widget.scrollBg != null) widget.scrollBg.material = null;
                var handleT = scrollbar.Find("Sliding Area/Handle");
                if (handleT != null)
                {
                    widget.scrollHandle = handleT.GetComponent<Image>();
                    if (widget.scrollHandle != null)
                    {
                        widget.scrollHandle.sprite = panelSprite;
                        widget.scrollHandle.type = buttonType;
                        widget.scrollHandle.pixelsPerUnitMultiplier = 4f;
                        widget.scrollHandle.material = null;
                    }
                }
            }

            widget.itemText = dd.itemText;
            widget.itemBg = dd.itemImage;
            if (widget.itemBg == null && widget.itemText != null)
            {
                // These dropdowns have m_ItemImage unset, but the item template still has an
                // "Item Background" image using the legacy "Ui Buttons Off" material (flat
                // grey #606060). Pick it up so popup rows follow the light/dark palette.
                var bgGo = widget.itemText.transform.parent != null
                    ? widget.itemText.transform.parent.Find("Item Background")
                    : null;
                if (bgGo != null) widget.itemBg = bgGo.GetComponent<Image>();
            }
            if (widget.itemBg != null)
            {
                widget.itemBg.sprite = panelSprite;
                widget.itemBg.type = buttonType;
                widget.itemBg.pixelsPerUnitMultiplier = 2f;
                widget.itemBg.material = null;
            }
            if (widget.itemText != null)
            {
                var itemParent = widget.itemText.transform.parent as RectTransform;
                if (itemParent != null)
                {
                    // The legacy item template was anchored at x = 765 px (for the old wide
                    // dropdown). TMP_Dropdown.Show keeps that x position, so on our 224 px
                    // dropdown the list items were clipped outside the viewport. Stretch the
                    // item horizontally and zero its offset so every row is visible.
                    itemParent.anchorMin = new Vector2(0f, 1f);
                    itemParent.anchorMax = new Vector2(1f, 1f);
                    itemParent.pivot = new Vector2(0.5f, 1f);
                    itemParent.anchoredPosition = Vector2.zero;
                    itemParent.sizeDelta = new Vector2(0f, 34f);
                    var check = itemParent.Find("Item Checkmark");
                    if (check != null)
                    {
                        // Show the selected row with an accent checkmark instead of the legacy
                        // ColorTint (which turned the selected row muddy grey in the light theme).
                        check.gameObject.SetActive(true);
                        var crt = check as RectTransform;
                        crt.anchorMin = crt.anchorMax = new Vector2(1f, 0.5f);
                        crt.pivot = new Vector2(0.5f, 0.5f);
                        crt.anchoredPosition = new Vector2(-12f, 0f);
                        crt.sizeDelta = new Vector2(8f, 8f);
                        crt.localScale = Vector3.one;
                        var cimg = check.GetComponent<Image>();
                        if (cimg != null)
                        {
                            cimg.sprite = sliderHandleSprite;
                            cimg.type = Image.Type.Simple;
                            cimg.material = null;
                            cimg.color = P.accent;
                            cimg.preserveAspect = true;
                            cimg.raycastTarget = false;
                            widget.itemCheck = cimg;
                        }
                        var toggle = itemParent.GetComponent<Toggle>();
                        if (toggle != null)
                        {
                            toggle.transition = Selectable.Transition.None;
                        }
                    }
                }
                var contentRt = template.Find("Viewport/Content") as RectTransform;
                if (contentRt != null)
                {
                    contentRt.anchorMin = new Vector2(0f, 1f);
                    contentRt.anchorMax = new Vector2(1f, 1f);
                    contentRt.pivot = new Vector2(0.5f, 1f);
                    contentRt.anchoredPosition = Vector2.zero;
                    contentRt.sizeDelta = new Vector2(0f, 34f);
                    // The legacy template put a VerticalLayoutGroup + ContentSizeFitter on
                    // Content. Those override TMP_Dropdown.Show's own item placement and collapse
                    // the stretched item rows to zero width. TMP handles layout itself, so disable
                    // the legacy layout components.
                    var layout = contentRt.GetComponent<LayoutGroup>();
                    if (layout != null) layout.enabled = false;
                    var fitter = contentRt.GetComponent<ContentSizeFitter>();
                    if (fitter != null) fitter.enabled = false;
                }
                var itrt = widget.itemText.rectTransform;
                itrt.anchorMin = Vector2.zero;
                itrt.anchorMax = Vector2.one;
                itrt.pivot = new Vector2(0.5f, 0.5f);
                itrt.offsetMin = new Vector2(12f, 0f);
                itrt.offsetMax = new Vector2(-28f, 0f);
                widget.itemText.font = baseFont != null ? baseFont : widget.itemText.font;
                widget.itemText.fontSize = 17.5f;
                widget.itemText.alignment = TextAlignmentOptions.MidlineLeft;
                widget.itemText.textWrappingMode = TextWrappingModes.NoWrap;
                widget.itemText.overflowMode = TextOverflowModes.Ellipsis;
                widget.itemText.raycastTarget = false;
                widget.itemText.characterSpacing = 0f;
                widget.itemText.wordSpacing = 0f;
                widget.itemText.lineSpacing = 0f;
                widget.itemText.paragraphSpacing = 0f;
            }
        }
        return widget;
    }

    private void AddButtonRow(SectionCtx ctx, string zh, string en, float width, Action onClick)
    {
        var row = CreateRow(ctx, 46f);
        CreateTextButton(row, 0f, 4f, width, 36f, zh, en, onClick, false);
    }

    private void AddDivider(SectionCtx ctx)
    {
        float y = ctx.y + 6f;
        MakeImage(ctx.root, "Divider", null, Image.Type.Simple, Role.Divider, 0f, y, RowW, 1f);
        ctx.y += 14f;
    }

    private void AddDescriptionRow(SectionCtx ctx, string zh, string en)
    {
        var row = CreateRow(ctx, 54f);
        MakeText(row, "Description", zh, en, 16.5f, Role.TextSecondary,
            TextAlignmentOptions.TopLeft, 0f, 2f, RowW, 46f, false, true);
    }

    private Button CreateTextButton(Transform parent, float x, float y, float w, float h,
        string zh, string en, Action onClick, bool primary)
    {
        var go = new GameObject("Button", typeof(RectTransform), typeof(Image), typeof(Button));
        go.layer = 5;
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        SetTopLeft(rt, x, y, w, h);

        var img = go.GetComponent<Image>();
        img.sprite = buttonSprite;
        img.type = buttonSprite != null ? buttonType : Image.Type.Simple;
        img.pixelsPerUnitMultiplier = buttonPpu;
        img.raycastTarget = true;
        img.color = primary ? P.accent : P.buttonBg;

        var btn = go.GetComponent<Button>();
        btn.targetGraphic = img;
        ConfigureButtonColors(btn);
        btn.onClick.AddListener(() => { if (onClick != null) onClick(); });

        var label = MakeText(rt, "Label", zh, en, 19f, primary ? Role.AccentText : Role.ButtonText,
            TextAlignmentOptions.Center, 0f, 0f, w, h);
        themed.RemoveAll(t => t.graphic == label);
        styledButtons.Add(new ButtonStyle { image = img, label = label, primary = primary });
        return btn;
    }

    private void ConfigureButtonColors(Button btn)
    {
        if (btn == null) return;
        btn.transition = Selectable.Transition.ColorTint;
        btn.navigation = new Navigation { mode = Navigation.Mode.None };
        var cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(0.94f, 0.94f, 0.94f, 1f);
        cb.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
        cb.selectedColor = Color.white;
        cb.disabledColor = new Color(1f, 1f, 1f, 0.4f);
        cb.colorMultiplier = 1f;
        cb.fadeDuration = 0.08f;
        btn.colors = cb;
    }

    private void RegisterExistingButton(Button btn, string zh, string en, bool primary)
    {
        if (btn == null) return;
        ConfigureButtonColors(btn);
        Image img = btn.targetGraphic as Image;
        if (img == null) img = btn.GetComponent<Image>();
        if (img != null)
        {
            btn.targetGraphic = img;
            img.sprite = panelSprite;
            img.type = buttonType;
            img.pixelsPerUnitMultiplier = 2f;
            img.material = null;
        }

        var label = btn.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
        {
            foreach (var loc in label.GetComponents<LocalizeStringEvent>())
                if (loc != null) loc.enabled = false;
            foreach (var loc in label.GetComponentsInParent<LocalizeStringEvent>(true))
                if (loc != null) loc.enabled = false;

            if (baseFont != null) label.font = baseFont;
            label.fontSize = 19f;
            label.alignment = TextAlignmentOptions.Center;
            label.fontStyle = FontStyles.Normal;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.enableAutoSizing = false;
            label.raycastTarget = false;
            label.characterSpacing = 0f;
            label.wordSpacing = 0f;
            label.lineSpacing = 0f;
            label.paragraphSpacing = 0f;
            if (!string.IsNullOrEmpty(zh))
            {
                localized.Add(new LocalizedText { text = label, zh = zh, en = en });
                label.text = IsChineseNow ? zh : en;
            }
        }
        styledButtons.Add(new ButtonStyle { image = img, label = label, primary = primary });
    }

    // ------------------------------------------------------------------ helpers

    private void Register(Graphic g, Role role)
    {
        if (g != null) themed.Add(new ThemedGraphic { graphic = g, role = role });
    }

    private static Color RoleColor(Palette p, Role role)
    {
        switch (role)
        {
            case Role.Panel: return p.panel;
            case Role.Surface: return p.surface;
            case Role.Divider: return p.divider;
            case Role.TextPrimary: return p.textPrimary;
            case Role.TextSecondary: return p.textSecondary;
            case Role.TextMuted: return p.textMuted;
            case Role.Accent: return p.accent;
            case Role.AccentText: return p.accentText;
            case Role.SelectedBg: return p.selectedBg;
            case Role.Track: return p.track;
            case Role.Knob: return p.knob;
            case Role.InputBg: return p.inputBg;
            case Role.ButtonBg: return p.buttonBg;
            case Role.ButtonText: return p.buttonText;
            case Role.SwitchOff: return p.switchOff;
            default: return Color.white;
        }
    }

    private Image MakeImage(Transform parent, string name, Sprite sprite, Image.Type type, Role? role,
        float x, float y, float w, float h)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.layer = 5;
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        SetTopLeft(rt, x, y, w, h);
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.type = sprite != null ? type : Image.Type.Simple;
        img.raycastTarget = false;
        if (role.HasValue)
        {
            img.color = RoleColor(P, role.Value);
            themed.Add(new ThemedGraphic { graphic = img, role = role.Value });
        }
        return img;
    }

    private TextMeshProUGUI MakeText(Transform parent, string name, string zh, string en, float size,
        Role role, TextAlignmentOptions align, float x, float y, float w, float h,
        bool bold = false, bool wrap = false)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.layer = 5;
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        SetTopLeft(rt, x, y, w, h);

        var text = go.GetComponent<TextMeshProUGUI>();
        if (baseFont != null) text.font = baseFont;
        text.fontSize = size;
        text.color = RoleColor(P, role);
        text.alignment = align;
        text.fontStyle = FontStyles.Normal;
        text.enableAutoSizing = false;
        text.richText = false;
        text.raycastTarget = false;
        text.margin = Vector4.zero;
        text.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
        themed.Add(new ThemedGraphic { graphic = text, role = role });

        if (zh != null)
        {
            localized.Add(new LocalizedText { text = text, zh = zh, en = en });
            text.text = IsChineseNow ? zh : en;
        }
        else
        {
            text.text = en ?? "";
        }
        return text;
    }

    private TextMeshProUGUI MakeRawText(Transform parent, string name, string zh, string en, float size,
        Color color, TextAlignmentOptions align, float x, float y, float w, float h, bool wrap = false)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.layer = 5;
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        SetTopLeft(rt, x, y, w, h);
        var text = go.GetComponent<TextMeshProUGUI>();
        if (baseFont != null) text.font = baseFont;
        text.fontSize = size;
        text.color = color;
        text.alignment = align;
        text.fontStyle = FontStyles.Normal;
        text.enableAutoSizing = false;
        text.richText = false;
        text.raycastTarget = false;
        text.margin = Vector4.zero;
        text.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
        if (zh != null)
        {
            localized.Add(new LocalizedText { text = text, zh = zh, en = en });
            text.text = IsChineseNow ? zh : en;
        }
        else
        {
            text.text = en ?? "";
        }
        return text;
    }

    private TMP_Text MakeFixedText(Transform parent, string name, string text, float size, Color color,
        TextAlignmentOptions align, float x, float y, float w, float h, bool bold = false, bool wrap = false)
    {
        var t = MakeRawText(parent, name, null, text ?? "", size, color, align, x, y, w, h, wrap);
        t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        return t;
    }

    private static void SetTopLeft(RectTransform rt, float x, float y, float w, float h)
    {
        if (rt == null) return;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
        rt.localScale = Vector3.one;
        rt.localRotation = Quaternion.identity;
    }

    private static T FindDeep<T>(Transform root, string name) where T : Component
    {
        if (root == null) return null;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name != name) continue;
            var c = t.GetComponent<T>();
            if (c != null) return c;
        }
        return null;
    }

    private static string FormatSeconds(float value, bool whole = false)
    {
        string num = whole ? Mathf.RoundToInt(value).ToString() : value.ToString("0.0");
        return num + (SettingsLocalization.IsChinese ? " 秒" : " s");
    }

    // ------------------------------------------------------------------ actions

    private void SetCommonToggle(Action<bool> write, bool value)
    {
        write(value);
        if (togglesHandler != null) togglesHandler.ApplySettings();
        SaveLoadHandler.ApplyAllSettingsToAllAvatars();
        SaveLoadHandler.Instance.SaveToDisk();
    }

    private static void ForceExitWindowSitting()
    {
        foreach (var handler in FindObjectsByType<AvatarWindowHandler>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            handler.ForceExitWindowSitting();
    }

    private bool GetAccessoryState(string rule)
    {
        if (Data == null || Data.accessoryStates == null) return false;
        return Data.accessoryStates.TryGetValue(rule, out var state) && state;
    }

    private void SetAccessoryState(string rule, bool value)
    {
        if (Data == null) return;
        if (Data.accessoryStates == null) Data.accessoryStates = new Dictionary<string, bool>();
        Toggle oldToggle = null;
        if (accessoryHandler != null && accessoryHandler.accessoryToggleBindings != null)
        {
            foreach (var entry in accessoryHandler.accessoryToggleBindings)
            {
                if (entry != null && entry.ruleName == rule) { oldToggle = entry.toggle; break; }
            }
        }
        if (oldToggle != null)
        {
            if (oldToggle.isOn != value)
            {
                oldToggle.isOn = value; // the original handler updates data, objects and saves
            }
            else
            {
                Data.accessoryStates[rule] = value;
                if (accessoryHandler != null) accessoryHandler.ApplySettings();
                SaveLoadHandler.Instance.SaveToDisk();
            }
        }
        else
        {
            Data.accessoryStates[rule] = value;
            SaveLoadHandler.Instance.SaveToDisk();
        }
    }

    private void RequestSave()
    {
        savePending = true;
        saveAt = Time.unscaledTime + 0.25f;
    }

    // Dragging a slider used to run ApplySettings (scene-wide avatar scans) on every value tick.
    // Coalesce those applies to ~8 Hz and flush immediately when the panel closes.
    private void QueueSliderApply()
    {
        if (slidersHandler == null) return;
        deferredSliderApply = true;
        deferredSliderApplyAt = Time.unscaledTime + 0.12f;
    }

    private void FlushDeferredSliderApply()
    {
        if (!deferredSliderApply) return;
        deferredSliderApply = false;
        if (slidersHandler != null) slidersHandler.ApplySettings();
    }

    private void OnResetClicked()
    {
        if (isActiveAndEnabled) StartCoroutine(RefreshAfterReset());
    }

    private IEnumerator RefreshAfterReset()
    {
        yield return null;
        yield return null;
        if (systemStartHandler != null && Data != null)
            systemStartHandler.SetStateFromCode(Data.startWithX11);
        ApplyTheme();
        ApplyLocale();
        RefreshAllControls();
    }

    // ------------------------------------------------------------------ state + theme

    private void UpdateSliderText(SliderWidget sw, float value)
    {
        if (sw == null || sw.valueText == null) return;
        string txt = sw.format != null ? sw.format(value) : value.ToString("0.##");
        if (sw.valueText.text != txt) sw.valueText.text = txt;
    }

    private void RefreshToggle(ToggleWidget tw)
    {
        if (tw == null || tw.track == null) return;
        bool on = tw.get();
        tw.track.color = on ? P.accent : P.switchOff;
        if (tw.knob != null)
        {
            tw.knob.color = P.knob;
            var rt = tw.knob.rectTransform;
            rt.anchoredPosition = new Vector2(on ? 33f : 13f, 0f);
        }
    }

    private void RefreshAllControls()
    {
        foreach (var tw in toggleWidgets) RefreshToggle(tw);
        foreach (var sw in sliderWidgets)
        {
            if (sw == null || sw.slider == null) continue;
            float v = Mathf.Clamp(sw.get(), sw.slider.minValue, sw.slider.maxValue);
            sw.suppress = true;
            sw.slider.SetValueWithoutNotify(v);
            sw.suppress = false;
            if (sw.mirrorOld != null) sw.mirrorOld.SetValueWithoutNotify(v);
            UpdateSliderText(sw, v);
        }
    }

    private void ApplyLocale()
    {
        foreach (var item in localized)
        {
            if (item == null || item.text == null) continue;
            string wanted = IsChineseNow ? item.zh : item.en;
            if (item.text.text != wanted) item.text.text = wanted;
        }
        foreach (var sw in sliderWidgets)
        {
            if (sw != null && sw.slider != null) UpdateSliderText(sw, sw.slider.value);
        }
        if (allowedPage != null && allowedPage.gameObject.activeInHierarchy)
            RefreshAllowedPage(false);
    }

    private void ApplyTheme()
    {
        var p = P;
        if (outerImage != null) outerImage.color = p.panel;
        foreach (var t in themed)
        {
            if (t.graphic != null) t.graphic.color = RoleColor(p, t.role);
        }

        foreach (var tw in toggleWidgets) RefreshToggle(tw);
        foreach (var sw in sliderWidgets)
        {
            if (sw.track != null) sw.track.color = p.track;
            if (sw.fill != null) sw.fill.color = p.accent;
            if (sw.handle != null) sw.handle.color = p.accent;
        }
        foreach (var dw in dropdownWidgets) ApplyDropdownTheme(dw, p);

        foreach (var bs in styledButtons)
        {
            if (bs.image != null) bs.image.color = bs.primary ? p.accent : p.buttonBg;
            if (bs.label != null) bs.label.color = bs.primary ? p.accentText : p.buttonText;
        }
        if (VerboseLog && styledButtons.Count > 0)
        {
            var b0 = styledButtons[0];
            Debug.Log($"[SettingsV2] theme light={lightTheme} styled={styledButtons.Count} firstImg={(b0.image != null ? b0.image.color.ToString() : "null")} firstLabel={(b0.label != null ? b0.label.color.ToString() : "null")}");
        }

        if (aiImage != null) aiImage.color = p.inputBg;
        if (aiText != null) aiText.color = p.textPrimary;
        if (aiPlaceholder != null) aiPlaceholder.color = p.textMuted;
        if (aiPrompt != null)
        {
            aiPrompt.caretColor = p.textPrimary;
            aiPrompt.selectionColor = new Color(p.accent.r, p.accent.g, p.accent.b, 0.3f);
        }

        UpdateNavSelection();
        UpdateThemeSegments();
    }

    private void ApplyDropdownTheme(DropdownWidget dw, Palette p)
    {
        if (dw == null) return;
        if (dw.rootImage != null) dw.rootImage.color = p.inputBg;
        if (dw.caption != null) dw.caption.color = p.textPrimary;
        if (dw.arrow != null) dw.arrow.color = p.textSecondary;
        if (dw.templateBg != null) dw.templateBg.color = p.panel;
        if (dw.viewportImage != null) dw.viewportImage.color = p.panel;
        if (dw.itemBg != null) dw.itemBg.color = p.surface;
        if (dw.itemCheck != null) dw.itemCheck.color = p.accent;
        if (dw.itemText != null) dw.itemText.color = p.textPrimary;
        if (dw.scrollBg != null) dw.scrollBg.color = p.track;
        if (dw.scrollHandle != null) dw.scrollHandle.color = p.textMuted;
    }

    private void UpdateNavSelection()
    {
        var p = P;
        for (int i = 0; i < navButtons.Count; i++)
        {
            var n = navButtons[i];
            if (n == null) continue;
            bool selected = i == currentSection;
            if (n.background != null) n.background.color = selected ? p.selectedBg : Color.clear;
            if (n.label != null)
            {
                n.label.color = selected ? p.accent : p.textSecondary;
                n.label.fontStyle = FontStyles.Normal;
            }
        }
    }

    private void UpdateThemeSegments()
    {
        var p = P;
        foreach (var s in themeSegments)
        {
            if (s == null) continue;
            bool selected = s.light == lightTheme;
            if (s.background != null) s.background.color = selected ? p.accent : Color.clear;
            if (s.label != null) s.label.color = selected ? p.accentText : p.textSecondary;
        }
    }

    public void SetLightTheme(bool light, bool persist)
    {
        lightTheme = light;
        if (persist && SaveLoadHandler.Instance != null)
        {
            var data = SaveLoadHandler.Instance.data;
            if (data != null && data.lightTheme != light)
            {
                data.lightTheme = light;
                SaveLoadHandler.Instance.SaveToDisk();
            }
        }
        ApplyTheme();
    }

    public void SelectSection(int index)
    {
        if (index < 0 || index >= sections.Count) return;
        EnsureSectionBuilt(index);
        if (currentSection >= 0 && currentSection < sections.Count)
            sections[currentSection].root.gameObject.SetActive(false);
        currentSection = index;
        var info = sections[index];
        info.root.gameObject.SetActive(true);
        if (contentRT != null)
            contentRT.sizeDelta = new Vector2(0f, Mathf.Max(info.height, ContentH));
        if (scroll != null)
        {
            scroll.StopMovement();
            // The content is anchored at the top; resetting anchoredPosition avoids the
            // ScrollRect.verticalNormalizedPosition setter, which forced a full bounds/layout
            // pass and cost ~88 ms on the first open of the settings page.
            var scrollContent = scroll.content;
            if (scrollContent != null)
            {
                Vector2 pos = scrollContent.anchoredPosition;
                pos.y = 0f;
                scrollContent.anchoredPosition = pos;
            }
        }
        UpdateNavSelection();
    }

    public bool SelectSectionByKey(string key)
    {
        if (string.IsNullOrEmpty(key)) return false;
        for (int i = 0; i < sections.Count; i++)
        {
            if (sections[i].def.key == key)
            {
                SelectSection(i);
                return true;
            }
        }
        return false;
    }

    // Debug hooks used by SettingsDebugAutoOpen (do not persist).
    public void DebugSetTheme(bool light)
    {
        SetLightTheme(light, false);
    }

    public bool DebugSelectSection(string value)
    {
        if (int.TryParse(value, out int idx))
        {
            SelectSection(idx);
            return true;
        }
        return SelectSectionByKey(value);
    }

    public void DebugShowDropdown(string which)
    {
        TMP_Dropdown dd = null;
        switch (which)
        {
            case "graphics": dd = graphicsDropdown; break;
            case "language": dd = langDropdown; break;
            case "particle": dd = particleDropdown; break;
            case "ollama": dd = ollamaDropdown; break;
            case "context": dd = contextDropdown; break;
        }
        if (dd != null)
        {
            dd.Show();
            StartCoroutine(DebugDumpDropdown(dd));
        }
    }

    private System.Collections.IEnumerator DebugDumpDropdown(TMP_Dropdown dd)
    {
        yield return null;
        yield return null;
        yield return null;
        var list = dd.transform.Find("Dropdown List") as RectTransform;
        Debug.Log($"[SettingsV2] DDLIST found={list != null}");
        if (list == null) yield break;
        Debug.Log($"[SettingsV2] DDLIST active={list.gameObject.activeInHierarchy} pos={list.anchoredPosition} size={list.sizeDelta} rect={list.rect} scale={list.localScale} canvas={list.GetComponent<Canvas>()?.sortingOrder}");
        var viewport = list.Find("Viewport") as RectTransform;
        var content = list.Find("Viewport/Content") as RectTransform;
        if (viewport != null) Debug.Log($"[SettingsV2] DDVIEW rect={viewport.rect} pos={viewport.anchoredPosition} active={viewport.gameObject.activeInHierarchy}");
        if (content != null)
        {
            Debug.Log($"[SettingsV2] DDCONTENT rect={content.rect} pos={content.anchoredPosition} size={content.sizeDelta} children={content.childCount}");
            for (int i = 0; i < content.childCount; i++)
            {
                var item = content.GetChild(i) as RectTransform;
                if (item == null) continue;
                var img = item.GetComponent<Image>();
                var txt = item.GetComponentInChildren<TMP_Text>(true);
                Debug.Log($"[SettingsV2] DDITEM {i} active={item.gameObject.activeInHierarchy} rect={item.rect} pos={item.anchoredPosition} anchorMin={item.anchorMin} anchorMax={item.anchorMax} text='{(txt != null ? txt.text : "<none>")}' textColor={(txt != null ? txt.color.ToString() : "-")} chars={(txt != null ? txt.textInfo.characterCount : -1)} bg={(img != null ? img.color.ToString() : "-")}");
            }
        }
    }

    public void DebugClickFooter(string which)
    {
        if (which == "models" && modelsButton != null) modelsButton.onClick.Invoke();
        else if (which == "back" && modelsBackButton != null) modelsBackButton.onClick.Invoke();
        else if (which == "load" && loadModelButton != null) loadModelButton.onClick.Invoke();
        else if (which == "allowed") OpenAllowedAppsPage();
        else if (which == "menu") CloseSubpage();
        StartCoroutine(DebugDumpVrm());
    }

    private System.Collections.IEnumerator DebugDumpVrm()
    {
        yield return null; yield return null; yield return null;
        var vrm = outer != null ? outer.Find("VRMMenu") : null;
        Debug.Log($"[SettingsV2] VRM active={(vrm != null && vrm.gameObject.activeInHierarchy)} self={(vrm != null && vrm.gameObject.activeSelf)} rt={(vrm as RectTransform)?.rect} pos={(vrm as RectTransform)?.anchoredPosition} scale={(vrm != null ? vrm.localScale.ToString() : "-")}");
        var content = vrm != null ? vrm.Find("Viewport/Content") : null;
        if (content != null)
        {
            Debug.Log($"[SettingsV2] VRM content children={content.childCount} rect={(content as RectTransform)?.rect} pos={(content as RectTransform)?.anchoredPosition} active={content.gameObject.activeInHierarchy}");
            var sr = vrm.GetComponent<ScrollRect>();
            var vp = vrm.Find("Viewport") as RectTransform;
            Canvas.ForceUpdateCanvases();
            var corners = new Vector3[4];
            if (vp != null) { vp.GetWorldCorners(corners); Debug.Log($"[SettingsV2] VRM vp anchors={vp.anchorMin}/{vp.anchorMax} offMin={vp.offsetMin} offMax={vp.offsetMax} pivot={vp.pivot} scale={vp.localScale} img={(vp.GetComponent<Image>() != null ? vp.GetComponent<Image>().color.ToString() : "-")} maskEnabled={(vp.GetComponent<Mask>() != null && vp.GetComponent<Mask>().enabled)}"); }
            Debug.Log($"[SettingsV2] VRM sr={(sr != null)} enabled={(sr != null && sr.enabled)} vpRect={(vp != null ? vp.rect : default)} vpMask={(vp != null && vp.GetComponent<Mask>() != null)} norm={(sr != null ? sr.verticalNormalizedPosition : -1f)} contentPos={(content as RectTransform)?.anchoredPosition}");
            if (vp != null) { vp.GetWorldCorners(corners); Debug.Log($"[SettingsV2] VRM vpWorld BL={corners[0]} TR={corners[2]}"); }
            if (content.childCount > 0 && content.GetChild(0) is RectTransform firstItem) { firstItem.GetWorldCorners(corners); Debug.Log($"[SettingsV2] VRM item0World BL={corners[0]} TR={corners[2]} scale={firstItem.localScale} canvas={(firstItem.GetComponentInParent<Canvas>() != null ? firstItem.GetComponentInParent<Canvas>().name : "-")}"); }
            for (int i = 0; i < content.childCount && i < 2; i++)
            {
                var ch = content.GetChild(i) as RectTransform;
                Debug.Log($"[SettingsV2] VRM item {i} name={(ch != null ? ch.name : "?")} active={(ch != null && ch.gameObject.activeInHierarchy)} rect={(ch != null ? ch.rect : default)} pos={(ch != null ? ch.anchoredPosition : default)} layer={(ch != null ? ch.gameObject.layer : -1)}");
                if (ch == null) continue;
                foreach (var t in ch.GetComponentsInChildren<TMP_Text>(true))
                {
                    int charsBefore = t.textInfo.characterCount;
                    t.ForceMeshUpdate(true, true);
                    int charsAfter = t.textInfo.characterCount;
                    Debug.Log($"[SettingsV2] VRM text '{t.name}' text='{t.text}' active={t.gameObject.activeInHierarchy} enabled={t.enabled} color={t.color} size={t.fontSize} chars={charsBefore}->{charsAfter} rect={t.rectTransform.rect} cull={(t.canvasRenderer != null && t.canvasRenderer.cull)} font={(t.font != null ? t.font.name : "null")} mat={(t.fontSharedMaterial != null ? t.fontSharedMaterial.name : "null")} auto={t.enableAutoSizing} wrap={t.textWrappingMode} align={t.alignment} style={t.fontStyle}");
                }
                foreach (var im in ch.GetComponentsInChildren<Image>(true))
                {
                    Debug.Log($"[SettingsV2] VRM image '{im.name}' active={im.gameObject.activeInHierarchy} enabled={im.enabled} color={im.color} sprite={(im.sprite != null ? im.sprite.name : "-")} material={(im.material != null ? im.material.name : "-")} rect={((RectTransform)im.transform).rect} cull={(im.canvasRenderer != null && im.canvasRenderer.cull)}");
                }
            }
        }
        var library = FindFirstObjectByType<AvatarLibraryMenu>(FindObjectsInactive.Include);
        Debug.Log($"[SettingsV2] VRM library={(library != null)} contentParent={(library != null && library.contentParent != null ? library.contentParent.name : "-")} count={(library != null && library.contentParent != null ? library.contentParent.childCount : -1)} main={(main != null && main.gameObject.activeSelf)}");
    }

    public void DebugShowSubpage(string which)
    {
        if (which == "allowed")
        {
            OpenAllowedAppsPage();
            Canvas.ForceUpdateCanvases();
            Debug.Log($"[SettingsV2] Allowed active={(allowedPage != null && allowedPage.gameObject.activeInHierarchy)} rows={allowedRows.Count} mode={(Data != null && Data.onlyAllowedApps ? "whitelist" : "all")} status={(allowedStatus != null ? allowedStatus.text : "-")}");
        }
        else if (which == "models")
        {
            OpenModelsPage();
            Canvas.ForceUpdateCanvases();
            Debug.Log($"[SettingsV2] Models active={(outer != null && outer.Find("VRMMenu") != null && outer.Find("VRMMenu").gameObject.activeInHierarchy)} back={(modelsBackButton != null && modelsBackButton.gameObject.activeInHierarchy)}");
        }
        else if (which == "menu" || which == "main")
        {
            CloseSubpage();
        }
    }
}
