using UnityEngine;
using System.Collections.Generic;
using System;
#if UNITY_EDITOR
using UnityEditor;
#endif

[Serializable]
public class BigScreenToggleSetting
{
    public string componentTypeName;
    public bool disableInBigScreen = false;
}

public class AvatarBigScreenToggleHandler : MonoBehaviour
{
    public List<BigScreenToggleSetting> settings = new List<BigScreenToggleSetting>();

    private AvatarBigScreenHandler bigScreenHandler;
    private Behaviour[] behaviours;
    private bool[] disableInBigScreen;
    private bool[] wasEnabledBefore;
    private bool hasWasEnabled;

    void Awake()
    {
        bigScreenHandler = GetComponent<AvatarBigScreenHandler>();
        // Component list and per-component flags never change at runtime; resolve them once
        // instead of calling GetComponents + GetType + string compares every frame.
        var all = GetComponents<Behaviour>();
        var list = new List<Behaviour>(all.Length);
        var flags = new List<bool>(all.Length);
        foreach (var b in all)
        {
            if (b == this || b == bigScreenHandler) continue;
            list.Add(b);
            flags.Add(settings.Exists(s => s.componentTypeName == b.GetType().FullName && s.disableInBigScreen));
        }
        behaviours = list.ToArray();
        disableInBigScreen = flags.ToArray();
        wasEnabledBefore = new bool[behaviours.Length];
    }

    void Update()
    {
        if (bigScreenHandler == null) return;

        if (bigScreenHandler.IsBigScreenActive)
        {
            if (!hasWasEnabled)
            {
                for (int i = 0; i < behaviours.Length; i++)
                {
                    if (!disableInBigScreen[i]) continue;
                    var b = behaviours[i];
                    wasEnabledBefore[i] = b != null && b.enabled;
                    if (b != null) b.enabled = false;
                }
                hasWasEnabled = true;
            }
        }
        else if (hasWasEnabled)
        {
            for (int i = 0; i < behaviours.Length; i++)
            {
                if (!disableInBigScreen[i]) continue;
                var b = behaviours[i];
                if (b != null) b.enabled = wasEnabledBefore[i];
            }
            hasWasEnabled = false;
        }
    }
}

#if UNITY_EDITOR
[CustomEditor(typeof(AvatarBigScreenToggleHandler))]
public class AvatarBigScreenToggleHandlerEditor : Editor
{
    public override void OnInspectorGUI()
    {
        var tgt = (AvatarBigScreenToggleHandler)target;

        var behaviours = tgt.GetComponents<Behaviour>();
        var already = new HashSet<string>();
        foreach (var b in behaviours)
        {
            if (b == tgt || b == tgt.GetComponent<AvatarBigScreenHandler>()) continue;
            already.Add(b.GetType().FullName);
            var entry = tgt.settings.Find(e => e.componentTypeName == b.GetType().FullName);
            if (entry == null)
            {
                entry = new BigScreenToggleSetting() { componentTypeName = b.GetType().FullName, disableInBigScreen = false };
                tgt.settings.Add(entry);
            }
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(b.GetType().Name, GUILayout.Width(200));
            entry.disableInBigScreen = EditorGUILayout.ToggleLeft("disable in BigScreen", entry.disableInBigScreen, GUILayout.Width(180));
            EditorGUILayout.EndHorizontal();
        }

        tgt.settings.RemoveAll(e => !already.Contains(e.componentTypeName));

        if (GUI.changed)
            EditorUtility.SetDirty(tgt);
    }
}
#endif
