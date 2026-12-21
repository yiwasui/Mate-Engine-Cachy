using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

public class SystemTray : MonoBehaviour
{
    private const string LocalizationTable = "Languages (UI)";

    private static readonly Dictionary<string, string> LabelKeys = new()
    {
        { "Take Screenshot", "TRAY_TAKE_SCREENSHOT" },
        { "Trim Now (Debug)", "TRAY_TRIM_NOW" },
        { "Resize Window", "TRAY_RESIZE_WINDOW" },
        { "Raise Window", "TRAY_RAISE_WINDOW" },
        { "Move To Main Monitor", "TRAY_MOVE_TO_MAIN_MONITOR" },
        { "Force Stop Dance Player", "TRAY_FORCE_STOP_DANCE_PLAYER" },
        { "Enable Dancing", "TRAY_ENABLE_DANCING" },
        { "Enable Hand Holding", "TRAY_ENABLE_HAND_HOLDING" },
        { "Enable Mouse Tracking", "TRAY_ENABLE_MOUSE_TRACKING" },
        { "Enable Top Most", "TRAY_ENABLE_TOP_MOST" },
        { "Enable Particles", "TRAY_ENABLE_PARTICLES" },
        { "Enable Ambient Occlusion", "TRAY_ENABLE_AMBIENT_OCCLUSION" },
        { "Enable Window Sitting", "TRAY_ENABLE_WINDOW_SITTING" },
        { "Hide App from Dock", "TRAY_HIDE_APP_FROM_DOCK" },
        { "Quit MateEngine", "TRAY_QUIT" },
    };

    [Serializable]
    public class TrayAction
    {
        public string label;
        public TrayActionType type;
        public GameObject handlerObject;
        public string toggleField;
        public string className;
        public string methodName;
    }
    public enum TrayActionType { Toggle, Button, Method }
    
    [SerializeField] private string iconName;
    [SerializeField] public List<TrayAction> actions = new();

    private bool trayBuilt;

    private void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
    }

    private void OnLocaleChanged(Locale locale)
    {
        if (trayBuilt && TrayIndicator.Instance != null)
            TrayIndicator.Instance.RefreshMenu();
    }

    private void LateUpdate()
    {
        if (trayBuilt)
            return;
        TrayIndicator.Instance.OnBuildMenu = BuildMenu;
        TrayIndicator.Instance.InitializeTrayIcon(iconName);
        TrayIndicator.Instance.AddMenuItem(BuildMenu());
        trayBuilt = true;
    }

    private List<TrayMenuEntry> BuildMenu()
    {
        List<TrayMenuEntry> context = new();
        foreach (var action in actions)
        {
            string label = LocalizeLabel(action.label);
            if (action.type == TrayActionType.Toggle)
            {
                bool state = GetToggleState(action);
                context.Add(new (label, () => ToggleAction(action), true, state));
            }
            else if (action.type == TrayActionType.Button || action.type == TrayActionType.Method)
            {
                context.Add(new (label, () => ButtonAction(action)));
            }
        }
        
        var app = FindFirstObjectByType<RemoveTaskbarApp>();
        bool hidden = app != null && app.IsHidden;
        string toggleLabel = LocalizeLabel("Hide App from Dock");
        context.Add(new (toggleLabel, () =>
            {
                if (app != null)
                {
                    app.ToggleAppMode();
                }
            }, true, hidden
        ));
        
        context.Add(new (LocalizeLabel("Quit MateEngine"), QuitApp));
        return context;
    }

    private string LocalizeLabel(string label)
    {
        if (string.IsNullOrEmpty(label) || !LabelKeys.TryGetValue(label, out string key))
            return label;

        try
        {
            string localized = LocalizationSettings.StringDatabase.GetLocalizedString(LocalizationTable, key);
            if (!string.IsNullOrEmpty(localized))
                return localized;
        }
        catch { }
        return label;
    }

    private bool GetToggleState(TrayAction action)
    {
        if (action.handlerObject == null || string.IsNullOrEmpty(action.toggleField)) return false;

        var monos = action.handlerObject.GetComponents<MonoBehaviour>();
        foreach (var mono in monos)
        {
            if (mono == null) continue;
            var type = mono.GetType();
            if (type.Name != action.className) continue;
            var field = type.GetField(action.toggleField, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (field != null && field.FieldType == typeof(Toggle))
            {
                var toggle = field.GetValue(mono) as Toggle;
                if (toggle != null)
                    return toggle.isOn;
            }
        }
        return false;
    }

    private void ToggleAction(TrayAction action)
    {
        if (action.handlerObject == null || string.IsNullOrEmpty(action.toggleField)) return;
        var monos = action.handlerObject.GetComponents<MonoBehaviour>();
        foreach (var mono in monos)
        {
            if (mono == null) continue;
            var type = mono.GetType();
            if (type.Name != action.className) continue;
            var field = type.GetField(action.toggleField, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (field != null && field.FieldType == typeof(Toggle))
            {
                var toggle = field.GetValue(mono) as Toggle;
                if (toggle != null)
                {
                    toggle.isOn = !toggle.isOn;
                    return;
                }
            }
        }
    }

    private void ButtonAction(TrayAction action)
    {
        if (action.handlerObject == null || string.IsNullOrEmpty(action.methodName)) return;
        var monoBehaviours = action.handlerObject.GetComponents<MonoBehaviour>();
        if (monoBehaviours == null) return;
        foreach (var mono in monoBehaviours)
        {
            var type = mono.GetType();
            if (type.Name != action.className) continue;
            var method = type.GetMethod(action.methodName);
            method?.Invoke(mono, null);
        }
    }

    private void QuitApp()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
