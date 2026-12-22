using UnityEngine;
using System;
using System.Collections.Generic;
using System.Linq;


public class SettingsMenuPosition : MonoBehaviour
{
    [Serializable]
    public class MenuEntry
    {
        public RectTransform settingsMenu;
        [HideInInspector] public float originalX;
        [HideInInspector] public float originalY;
        [HideInInspector] public Vector2 lastApplied;
    }

    [Header("Menus to track")]
    public List<MenuEntry> menus = new();

    [Header("Edge margin in Pixels")]
    public float edgeMargin = 50f;

    [Header("Checks per second")]
    public float checkFPS = 20f;

    [Header("Monitor refresh (sec)")]
    public float monitorRefreshInterval = 2f;

    private List<RectInt> monitorRects = new();
    private float checkTimer;
    private float monitorTimer;
    private bool lastAtRightEdge;
    private bool initedEdge;

    /// <summary>
    /// Overrides the remembered "normal" position for one menu. Runtime layout scripts (the
    /// settings page) move their menus after Start; without this the cached scene Y would be
    /// restored the next time the menu flips sides.
    /// </summary>
    public void SetMenuOrigin(RectTransform menu, Vector2 origin)
    {
        if (menu == null) return;
        for (int i = 0; i < menus.Count; i++)
        {
            var m = menus[i];
            if (m.settingsMenu != menu) continue;
            m.originalX = origin.x;
            m.originalY = origin.y;
            m.lastApplied = origin;
            if (initedEdge) ApplyMenu(m, lastAtRightEdge);
            return;
        }
    }

    /// <summary>
    /// Stops the edge-flip logic from touching a menu. The settings page docks itself on open
    /// instead (see SettingsMenuLayout.PlacePanelOnOpen).
    /// </summary>
    public void Detach(RectTransform menu)
    {
        if (menu == null) return;
        menus.RemoveAll(m => m == null || m.settingsMenu == null || m.settingsMenu == menu);
    }

    /// <summary>
    /// Detaches every tracked menu that lives under <paramref name="root"/> (a canvas that manages
    /// its own position). The scene lists several pages of the settings canvas here, so removing
    /// just the outer transform left the rest of them flipping on their own.
    /// </summary>
    public void DetachAllUnder(Transform root)
    {
        if (root == null) return;
        menus.RemoveAll(m => m == null || m.settingsMenu == null ||
                             m.settingsMenu == root || m.settingsMenu.IsChildOf(root));
    }

    private static void ApplyMenu(MenuEntry m, bool atRightEdge)
    {
        if (m == null || m.settingsMenu == null) return;
        Vector2 target = new Vector2(atRightEdge ? -m.originalX : m.originalX, m.originalY);
        m.settingsMenu.anchoredPosition = target;
        m.lastApplied = target;
    }

    void Start()
    {
        if (WindowManager.Instance == null)
        {
            Debug.LogError("WindowManager.Instance is null. SettingsMenuPosition requires WindowManager to be present.");
            enabled = false;
            return;
        }

        // Canvases that manage their own position (the settings page, see SettingsMenuLayout)
        // must never be flipped by this legacy helper. Filter them here as well
        // as in SettingsMenuLayout.Build: the scene lists the settings pages by hand, so either
        // entry point is enough to bring them back if the scene is edited.
        menus.RemoveAll(m => m == null || m.settingsMenu == null ||
                             m.settingsMenu.GetComponentInParent<SettingsMenuLayout>(true) != null);

        foreach (var menu in menus)
        {
            if (!menu.settingsMenu) continue;
            menu.originalX = menu.settingsMenu.anchoredPosition.x;
            menu.originalY = menu.settingsMenu.anchoredPosition.y;
            menu.lastApplied = menu.settingsMenu.anchoredPosition;
        }
        initedEdge = false;
        // monitorRects is filled lazily on the first frame in which a tracked menu is visible.
    }

    void Update()
    {
        if (WindowManager.Instance == null || WindowManager.Instance.Display == IntPtr.Zero) return;

        // Only menus that are actually on screen need flipping. The scene tracks the dormant page
        // canvases too, so without this check every frame paid for X11 window/monitor queries even
        // when nothing tracked was visible (for example while only the settings page is open).
        bool anyVisible = false;
        for (int i = 0; i < menus.Count; i++)
        {
            var m = menus[i];
            if (m != null && m.settingsMenu != null && m.settingsMenu.gameObject.activeInHierarchy)
            {
                anyVisible = true;
                break;
            }
        }
        if (!anyVisible) return;

        if (monitorRects.Count == 0) RefreshMonitors();

        monitorTimer += Time.unscaledDeltaTime;
        if (monitorTimer >= Mathf.Max(0.1f, monitorRefreshInterval))
        {
            monitorTimer = 0f;
            RefreshMonitors();
        }

        checkTimer += Time.unscaledDeltaTime;
        float step = 1f / Mathf.Max(1f, checkFPS);
        if (checkTimer < step) return;
        checkTimer = 0f;

        if (!WindowManager.Instance.GetWindowRect(WindowManager.Instance.UnityWindow, out var winRect)) return;

        RectInt screen = monitorRects.Count > 0 ? GetBestMonitor(winRect) : new RectInt(0, 0, Screen.currentResolution.width, Screen.currentResolution.height);

        bool atRightEdge = winRect.x + winRect.width >= (screen.x + screen.width - edgeMargin);
        if (!initedEdge) { lastAtRightEdge = atRightEdge; initedEdge = true; }

        lastAtRightEdge = atRightEdge;
        for (int i = 0; i < menus.Count; i++)
        {
            var m = menus[i];
            if (!m.settingsMenu) continue;
            Vector2 target = new Vector2(lastAtRightEdge ? -m.originalX : m.originalX, m.originalY);
            if (m.lastApplied != target)
            {
                m.settingsMenu.anchoredPosition = target;
                m.lastApplied = target;
            }
        }
    }

    void RefreshMonitors()
    {
        WindowManager.Instance.QueryMonitors();
        monitorRects = WindowManager.Instance.GetAllMonitors().Values.ToList();
    }

    RectInt GetBestMonitor(RectInt win)
    {
        int idx = 0;
        float maxArea = 0;
        for (int i = 0; i < monitorRects.Count; i++)
        {
            float a = OverlapArea(win, monitorRects[i]);
            if (a > maxArea) { maxArea = a; idx = i; }
        }
        return monitorRects[idx];
    }

    int OverlapArea(RectInt a, RectInt b)
    {
        int x1 = Mathf.Max(a.x, b.x);
        int x2 = Mathf.Min(a.x + a.width, b.x + b.width);
        int y1 = Mathf.Max(a.y, b.y);
        int y2 = Mathf.Min(a.y + a.height, b.y + b.height);
        int w = x2 - x1;
        int h = y2 - y1;
        return (w > 0 && h > 0) ? w * h : 0;
    }
}
