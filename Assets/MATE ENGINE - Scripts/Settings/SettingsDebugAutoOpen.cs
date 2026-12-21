using System.Collections;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

/// <summary>
/// Debug/test helper. MATE_AUTO_OPEN_SETTINGS=1 opens the settings menu after the scene loads.
/// Optional env hooks:
///   MATE_SETTINGS_THEME=light|dark   switch the new settings page theme (not persisted)
///   MATE_SETTINGS_SECTION=key|index  open a specific sidebar section (e.g. appearance / 3)
///   MATE_SETTINGS_LOCALE=zh-Hans     switch locale for localization checks
///   MATE_AUTO_OPEN_PAGE=vrm|models|instances|dance|alarm|chatbot|clothes|welcome
///   MATE_DRAG_TEST=1                 (retired: the settings panel is no longer draggable)
///   MATE_SETTINGS_DOCK=left|right    force a dock side (layout check, not persisted)
///   MATE_SETTINGS_AVATAR_LOG=1       log every humanoid bone screen X used for docking
///   MATE_SETTINGS_AVATAR_SHIFT=<px>  pretend the avatar sits that many px further right
///   MATE_SETTINGS_WINDOW_X=<px>      move the app window to this desktop X before opening
///   MATE_AI_PROBE=<message>          activate the chat, send one message and log the reply; then quit
/// Unset in normal launches.
/// </summary>
public class SettingsDebugAutoOpen : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        bool autoOpen = System.Environment.GetEnvironmentVariable("MATE_AUTO_OPEN_SETTINGS") == "1";
        bool aiProbe = !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("MATE_AI_PROBE"));
        if (!autoOpen && !aiProbe) return;
        var go = new GameObject("SettingsDebugAutoOpen");
        DontDestroyOnLoad(go);
        go.AddComponent<SettingsDebugAutoOpen>();
    }

    private IEnumerator Start()
    {
        string aiProbe = System.Environment.GetEnvironmentVariable("MATE_AI_PROBE");
        if (!string.IsNullOrEmpty(aiProbe))
        {
            yield return StartCoroutine(RunAiProbe(aiProbe));
            yield break;
        }

        string winX = System.Environment.GetEnvironmentVariable("MATE_SETTINGS_WINDOW_X");
        if (!string.IsNullOrEmpty(winX) && int.TryParse(winX, out int wx))
        {
            var wm = WindowManager.Instance;
            if (wm != null)
            {
                wm.SetWindowPosition(wx, 265);
                Debug.Log("[SettingsDebug] window moved to x=" + wx);
            }
            yield return null;
            yield return null;
        }

        string page = System.Environment.GetEnvironmentVariable("MATE_AUTO_OPEN_PAGE");
        if (!string.IsNullOrEmpty(page) && page != "main" && page != "vrm" && page != "models" && page != "instances")
        {
            OpenOtherPage(page);
            yield return null;
            yield return null;
            yield break;
        }

        Transform settings = null;
        foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
        {
            if (t.name != "SettingsMenuCanvas") continue;
            settings = t;
            t.gameObject.SetActive(true);
            Debug.Log("[SettingsDebug] auto-opened SettingsMenuCanvas");
            break;
        }

        yield return null;
        yield return null;

        if (!string.IsNullOrEmpty(page) && page != "main")
        {
            OpenSettingsSubpage(settings, page);
            yield return null;
            yield return null;
        }

        var layout = settings != null ? settings.GetComponent<SettingsMenuLayout>() : null;

        string localeCode = System.Environment.GetEnvironmentVariable("MATE_SETTINGS_LOCALE");
        if (!string.IsNullOrEmpty(localeCode) && LocalizationSettings.AvailableLocales != null)
        {
            foreach (var locale in LocalizationSettings.AvailableLocales.Locales)
            {
                if (locale != null && locale.Identifier.Code == localeCode)
                {
                    LocalizationSettings.SelectedLocale = locale;
                    Debug.Log("[SettingsDebug] locale set to " + localeCode);
                    break;
                }
            }
            yield return null;
            yield return null;
        }

        if (layout != null)
        {
            string theme = System.Environment.GetEnvironmentVariable("MATE_SETTINGS_THEME");
            if (!string.IsNullOrEmpty(theme))
            {
                layout.DebugSetTheme(theme.ToLowerInvariant() == "light");
                Debug.Log("[SettingsDebug] theme=" + theme + " light=" + layout.IsLightTheme);
                yield return null;
            }

            string section = System.Environment.GetEnvironmentVariable("MATE_SETTINGS_SECTION");
            if (!string.IsNullOrEmpty(section))
            {
                bool ok = layout.DebugSelectSection(section);
                Debug.Log("[SettingsDebug] section=" + section + " ok=" + ok + " current=" + layout.CurrentSectionKey);
                yield return null;
                yield return null;
            }
        }

        if (layout != null)
        {
            Debug.Log("[SettingsDebug] layout ready section=" + layout.CurrentSectionKey + " light=" + layout.IsLightTheme);
            if (layout.CurrentSectionKey == "ai")
            {
                foreach (var tx in layout.GetComponentsInChildren<TMPro.TMP_Text>(true))
                {
                    if (tx == null || tx.transform.parent == null || tx.transform.parent.name != "Row") continue;
                    if (tx.name != "PromptLabel" && tx.name != "Attribution") continue;
                    var prt = tx.rectTransform;
                    var parentRt = tx.transform.parent as RectTransform;
                    var cr = tx.GetComponent<CanvasRenderer>();
                    var wc = new Vector3[4];
                    prt.GetWorldCorners(wc);
                    int cc0 = tx.textInfo != null ? tx.textInfo.characterCount : -1;
                    tx.ForceMeshUpdate(true, true);
                    int cc1 = tx.textInfo != null ? tx.textInfo.characterCount : -1;
                    Debug.Log("[SettingsDebug] AI text name=" + tx.name + " text='" + tx.text + "' active=" + tx.gameObject.activeInHierarchy +
                              " enabled=" + tx.enabled + " color=" + tx.color + " crColor=" + (cr != null ? cr.GetColor().ToString() : "null") +
                              " crAlpha=" + (cr != null ? cr.GetAlpha().ToString() : "null") +
                              " chars=" + cc0 + "->" + cc1 +
                              " pos=" + prt.anchoredPosition + " size=" + prt.sizeDelta +
                              " lossy=" + prt.lossyScale + " world0=" + wc[0] + " world2=" + wc[2] +
                              " parentSize=" + (parentRt != null ? parentRt.sizeDelta.ToString() : "-") +
                              " parentPos=" + (parentRt != null ? parentRt.anchoredPosition.ToString() : "-") +
                              " parentAnchor=" + (parentRt != null ? parentRt.anchorMin + "/" + parentRt.anchorMax : "-"));
                }
                foreach (var child in layout.GetComponentsInChildren<Transform>(true))
                {
                    if (child.parent == null || child.parent.name != "Row") continue;
                    string t = "";
                    var tt = child.GetComponent<TMPro.TMP_Text>();
                    if (tt != null) t = " text='" + tt.text + "'";
                    else if (child.name == "AiSystemPrompt") t = " (input)";
                    Debug.Log("[SettingsDebug] AI rowChild " + child.name + " active=" + child.gameObject.activeInHierarchy + t +
                              " pos=" + ((RectTransform)child).anchoredPosition + " size=" + ((RectTransform)child).sizeDelta);
                }
            }
            if (layout.CurrentSectionKey == "ai")
            {
                foreach (var tx in layout.GetComponentsInChildren<TMPro.TMP_Text>(true))
                {
                    if (tx == null) continue;
                    bool interesting = tx.name == "Heading" || tx.name == "PromptLabel" || tx.name == "Attribution" ||
                                       (tx.name == "Label" && tx.text != null && tx.text.Contains("AI 模型"));
                    if (!interesting) continue;
                    if (!tx.gameObject.activeInHierarchy) continue;
                    Debug.Log("[SettingsDebug] TMPCHECK name=" + tx.name + " text='" + tx.text + "' chars=" + tx.textInfo.characterCount +
                              " font=" + (tx.font != null ? tx.font.name : "NULL") + " material=" + (tx.fontSharedMaterial != null ? tx.fontSharedMaterial.name : "NULL") +
                              " crMats=" + tx.canvasRenderer.materialCount + " fontSize=" + tx.fontSize + " alignment=" + tx.alignment +
                              " wrap=" + tx.textWrappingMode + " overflow=" + tx.overflowMode + " maskable=" + tx.maskable +
                              " sibling=" + tx.transform.GetSiblingIndex() + " parent=" + tx.transform.parent.name);
                    tx.SetAllDirty();
                    tx.ForceMeshUpdate(true, true);
                    Debug.Log("[SettingsDebug] TMPCHECK2 name=" + tx.name + " chars=" + tx.textInfo.characterCount + " crMats=" + tx.canvasRenderer.materialCount);
                    string orig = tx.text;
                    tx.text = "Ab";
                    tx.SetAllDirty();
                    tx.ForceMeshUpdate(true, true);
                    Debug.Log("[SettingsDebug] TMPCHECK3 name=" + tx.name + " afterAbChars=" + tx.textInfo.characterCount + " fontSize=" + tx.fontSize + " font=" + (tx.font != null ? tx.font.name : "NULL") +
                              " comps=" + string.Join(",", System.Array.ConvertAll(tx.GetComponents<Component>(), c => c.GetType().Name)));
                    tx.text = orig;
                    tx.SetAllDirty();
                    tx.ForceMeshUpdate(true, true);
                    Debug.Log("[SettingsDebug] TMPCHECK4 name=" + tx.name + " restoredChars=" + tx.textInfo.characterCount);
                    if (tx.name == "PromptLabel" || tx.name == "Attribution")
                    {
                        var sb = new System.Text.StringBuilder();
                        foreach (char c in orig)
                        {
                            bool has = tx.font != null && tx.font.HasCharacter(c, true, true);
                            tx.text = c.ToString();
                            tx.SetAllDirty();
                            tx.ForceMeshUpdate(true, true);
                            sb.Append("[").Append(c).Append(" U+").Append(((int)c).ToString("X4")).Append(" has=").Append(has)
                              .Append(" chars=").Append(tx.textInfo.characterCount).Append("] ");
                        }
                        Debug.Log("[SettingsDebug] CHARSCAN " + tx.name + ": " + sb);
                        tx.text = orig;
                        tx.SetAllDirty();
                        tx.ForceMeshUpdate(true, true);
                    }
                }
                yield return null;
                yield return null;
            }
            var descCount = 0;
            foreach (var txt in layout.GetComponentsInChildren<TMPro.TMP_Text>(true))
            {
                if (txt == null || txt.name != "Desc") continue;
                if (descCount++ >= 6) break;
                var rt = txt.rectTransform;
                Debug.Log("[SettingsDebug] Desc text='" + txt.text + "' color=" + txt.color + " active=" + txt.gameObject.activeInHierarchy +
                          " pos=" + rt.anchoredPosition + " size=" + rt.rect.size + " parent=" + txt.transform.parent.name);
            }
        }

        if (layout != null && System.Environment.GetEnvironmentVariable("MATE_SETTINGS_HIDE_INPUT") == "1")
        {
            foreach (var tt in layout.GetComponentsInChildren<Transform>(true))
            {
                if (tt.name != "AiSystemPrompt") continue;
                tt.gameObject.SetActive(false);
                Debug.Log("[SettingsDebug] hid AiSystemPrompt");
                break;
            }
            yield return null;
            yield return null;
        }

        string showDd = System.Environment.GetEnvironmentVariable("MATE_SETTINGS_DROPDOWN");
        if (!string.IsNullOrEmpty(showDd) && layout != null)
        {
            yield return null;
            layout.DebugShowDropdown(showDd);
            Debug.Log("[SettingsDebug] opened dropdown " + showDd);
            yield return null;
            yield return null;
        }

        string clickFooter = System.Environment.GetEnvironmentVariable("MATE_SETTINGS_CLICK");
        if (!string.IsNullOrEmpty(clickFooter) && layout != null)
        {
            yield return null;
            layout.DebugClickFooter(clickFooter);
            Debug.Log("[SettingsDebug] clicked footer " + clickFooter);
            yield return null;
            yield return null;
        }
        string subpage = System.Environment.GetEnvironmentVariable("MATE_SETTINGS_SUBPAGE");
        if (!string.IsNullOrEmpty(subpage) && layout != null)
        {
            yield return null;
            layout.DebugShowSubpage(subpage);
            Debug.Log("[SettingsDebug] opened subpage " + subpage);
            yield return null;
            yield return null;
        }

        string dockSide = System.Environment.GetEnvironmentVariable("MATE_SETTINGS_DOCK");
        if (layout != null && !string.IsNullOrEmpty(dockSide))
        {
            yield return null;
            layout.DebugDock(dockSide);
        }

    }

    private static void OpenOtherPage(string page)
    {
        string targetName;
        switch (page)
        {
            case "blendshape": targetName = "BlendshapeMenuCanvas"; break;
            case "dance": targetName = "DancePlayerMenuCanvas"; break;
            case "alarm": targetName = "AlarmMenuCanvas"; break;
            case "chatbot": targetName = "ChatBot AI"; break;
            case "clothes": targetName = "Clothes"; break;
            case "welcome": targetName = "Welcome Window"; break;
            default: return;
        }

        Transform settings = null;
        foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
        {
            if (t.name == "SettingsMenuCanvas") { settings = t; break; }
        }
        if (settings != null) settings.gameObject.SetActive(false);

        foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
        {
            if (t.name != targetName) continue;
            if (t.parent == null || t.parent.name != "Settings") continue;
            t.gameObject.SetActive(true);
            Debug.Log("[SettingsDebug] auto-opened page " + targetName);
            return;
        }
    }

    private static void OpenSettingsSubpage(Transform settings, string page)
    {
        if (settings == null) return;
        var layout = settings.GetComponent<SettingsMenuLayout>();
        if (layout != null)
        {
            // Let the runtime layout finish its build before hiding the main page.
        }
        // Main Menu is a child of OuterMenu so the whole settings panel has one drag root.
        var outer = settings.Find("OuterMenu");
        var main = outer != null ? outer.Find("Main Menu") : settings.Find("Main Menu");
        if (main != null) main.gameObject.SetActive(false);
        if (outer == null) return;
        string panelName = page == "vrm" ? "VRMMenu" : page == "models" ? "ModList" : "Show Instances";
        Transform panel = outer.Find(panelName);
        if (panel == null && page == "instances")
        {
            var footer = outer.Find("FooterToggles");
            if (footer != null) panel = footer.Find("Show Instances");
        }
        if (panel != null)
        {
            panel.gameObject.SetActive(true);
            Debug.Log("[SettingsDebug] auto-opened subpage " + panelName);
        }
    }

    private IEnumerator RunAiProbe(string message)
    {
        ChatOllama chat = null;
        foreach (var c in Resources.FindObjectsOfTypeAll<ChatOllama>())
        {
            if (c == null) continue;
            chat = c;
            break;
        }
        if (chat == null)
        {
            Debug.LogError("[AiProbe] ChatOllama not found");
            yield break;
        }

        const System.Reflection.BindingFlags flags =
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var inputField = typeof(ChatOllama).GetField("inputBubble", flags);
        var blockField = typeof(ChatOllama).GetField("blockInput", flags);
        var bubbleField = typeof(ChatOllama).GetField("aiBubbleText", flags);
        var submitMethod = typeof(ChatOllama).GetMethod("onInputFieldSubmit", flags);

        // The chat lives under a panel that is itself inactive until the radial menu's
        // chat action is used, so reactivate the whole chain for the probe.
        Transform chain = chat.transform;
        while (chain != null)
        {
            if (!chain.gameObject.activeSelf) chain.gameObject.SetActive(true);
            chain = chain.parent;
        }
        chat.gameObject.SetActive(true);
        Debug.Log("[AiProbe] activated ChatOllama, waiting for input");

        object input = null;
        for (int i = 0; i < 240; i++)
        {
            input = inputField != null ? inputField.GetValue(chat) : null;
            if (input != null && blockField != null && !(bool)blockField.GetValue(chat)) break;
            yield return null;
        }
        if (input == null)
        {
            Debug.LogError("[AiProbe] inputBubble was not created");
            yield break;
        }
        var tmpField = input.GetType().GetField("inputField", flags);
        var tmpInput = tmpField != null ? tmpField.GetValue(input) as TMPro.TMP_InputField : null;
        Debug.Log("[AiProbe] input interactable=" + (tmpInput != null ? tmpInput.interactable.ToString() : "?") +
                  " focused=" + (tmpInput != null ? tmpInput.isFocused.ToString() : "?"));
        Debug.Log("[AiProbe] input ready, sending: " + message);
        input.GetType().GetMethod("SetText", new[] { typeof(string) }).Invoke(input, new object[] { message });
        submitMethod.Invoke(chat, new object[] { message });

        // ChatOllama's Update() consumes its requestFinished flag and re-enables the input
        // (blockInput=false) when the turn is done, so wait for that instead.
        bool finished = false;
        for (int i = 0; i < 1800; i++)
        {
            bool blocked = blockField != null && (bool)blockField.GetValue(chat);
            if (!blocked)
            {
                finished = true;
                break;
            }
            yield return null;
        }
        yield return null;

        TMPro.TMP_Text bubble = bubbleField != null ? bubbleField.GetValue(chat) as TMPro.TMP_Text : null;
        Debug.Log("[AiProbe] finished=" + finished + " reply=\"" + (bubble != null ? bubble.text : "<null>") + "\"");
        string quitAfter = System.Environment.GetEnvironmentVariable("MATE_QUIT_AFTER");
        if (int.TryParse(quitAfter, out int seconds) && seconds >= 0)
        {
            yield return new WaitForSeconds(seconds);
        }
        Application.Quit(0);
    }
}
