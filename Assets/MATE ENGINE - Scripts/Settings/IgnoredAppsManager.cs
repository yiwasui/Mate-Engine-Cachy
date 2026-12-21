using System.Collections.Generic;
using UnityEngine;
using TMPro;
using UnityEngine.UI;

/// <summary>
/// Legacy scene component for the old "Allowed Sound Apps" page. The page itself has been
/// replaced by the runtime page built in SettingsMenuLayout (installed-app whitelist), so this
/// component now only keeps the serialized scene references alive and forwards refresh calls
/// to the single SaveLoadHandler sync path. It no longer polls PulseAudio or rebuilds rows.
/// </summary>
public class AllowedAppsManager : MonoBehaviour
{
    // Kept only so existing scene serialization (object GUIDs / prefab references) stays intact.
    public TMP_Dropdown runningAppsDropdown;
    public Button addToAllowedListButton;
    public Transform allowedAppsListContent;
    public GameObject allowedAppItemPrefab;

    private bool _synced;

    private void LateUpdate()
    {
        if (_synced) return;
        _synced = true;
        SaveLoadHandler.SyncAllowedAppsToAllAvatars();
    }

    private void OnEnable()
    {
        _synced = false;
    }

    // Old page callbacks. The new page rescans InstalledAppCatalog itself when opened, so these
    // only re-sync the (mode + whitelist) state to every avatar.
    public void OnDropdownOpened()
    {
    }

    public void RefreshAppListOnMenuOpen()
    {
        _synced = false;
    }

    public void RefreshUI()
    {
        _synced = false;
    }
}
