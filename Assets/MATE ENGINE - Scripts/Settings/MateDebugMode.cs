using System;
using UnityEngine;
using Kirurobo;

/// <summary>
/// Debug mode used for automated screenshots and UI checks.
/// MATE_DEBUG=1 (or the --debug / --debug-backdrop argument) forces an opaque backdrop
/// behind the avatar, so the transparent desktop window neither shows the desktop nor
/// overlaps other windows in a capture. MATE_AUTO_OPEN_SETTINGS=1, the existing
/// screenshot helper, implies the same debug mode.
/// </summary>
public static class MateDebugMode
{
    // Neutral dark gray, distinct from the near-black settings panel so card edges remain visible.
    public static readonly Color BackgroundColor = new Color(0.16f, 0.18f, 0.21f, 1f);

    private static int _state; // 0 = not evaluated, 1 = enabled, 2 = disabled

    public static bool Enabled
    {
        get
        {
            if (_state != 0) return _state == 1;

            bool enabled = IsOn("MATE_DEBUG") || IsOn("MATE_AUTO_OPEN_SETTINGS");
            if (!enabled)
            {
                foreach (var arg in Environment.GetCommandLineArgs())
                {
                    if (string.Equals(arg, "--debug", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(arg, "--debug-backdrop", StringComparison.OrdinalIgnoreCase))
                    {
                        enabled = true;
                        break;
                    }
                }
            }

            _state = enabled ? 1 : 2;
            return enabled;
        }
    }

    private static bool IsOn(string name) =>
        string.Equals(Environment.GetEnvironmentVariable(name), "1", StringComparison.Ordinal);
}

/// <summary>
/// Keeps every active camera on an opaque solid-color background while debug mode is on.
/// The engine normally clears the camera to Color.clear (alpha 0) so the ARGB window is
/// see-through; a solid alpha-1 clear is what makes it opaque for clean screenshots.
/// </summary>
[DefaultExecutionOrder(10000)]
public class MateDebugBackdrop : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (!MateDebugMode.Enabled) return;
        if (FindAnyObjectByType<MateDebugBackdrop>() != null) return;

        var go = new GameObject("MateDebugBackdrop");
        DontDestroyOnLoad(go);
        go.AddComponent<MateDebugBackdrop>();
        Debug.Log("[MateDebugMode] Opaque debug backdrop enabled");
    }

    private void LateUpdate()
    {
        ApplyBackdrop();
    }

    private static void ApplyBackdrop()
    {
        // Turn off the legacy controller's transparency first: SetTransparent(false) restores
        // its saved camera background, which would otherwise overwrite the opaque color below.
        var controller = FindAnyObjectByType<UniWindowController>();
        if (controller != null && controller.isTransparent)
        {
            controller.isTransparent = false;
        }

        var cameras = Camera.allCameras;
        for (int i = 0; i < cameras.Length; i++)
        {
            var cam = cameras[i];
            if (cam == null) continue;
            if (cam.clearFlags != CameraClearFlags.SolidColor || cam.backgroundColor != MateDebugMode.BackgroundColor)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = MateDebugMode.BackgroundColor;
            }
        }
    }
}
