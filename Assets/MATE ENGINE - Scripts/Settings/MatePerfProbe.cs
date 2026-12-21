using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Development-only frame-time probe for Big Screen (the "screen saver" close-up) mode.
/// Enabled with MATE_BS_PROFILE=1. It can drive the mode automatically and prints one
/// summary line per second (fps / avg / p95 / max / hitch count) to Player.log so the
/// close-up smoothness can be measured without a person sitting at the machine.
///
/// Optional env hooks:
///   MATE_BS_AUTO=<sec>       activate Big Screen this many seconds after scene load (default 8)
///   MATE_BS_AUTO_OFF=<sec>   deactivate again this many seconds after load (default auto+25)
///   MATE_QUIT_AFTER=<sec>    Application.Quit() this many seconds after load (default 0 = never)
///   MATE_BS_PROBE_TAG=<tag>  prefix for the log lines (default "BSProbe")
/// Unset in normal launches.
/// </summary>
public class MatePerfProbe : MonoBehaviour
{
    private AvatarBigScreenHandler handler;
    private float nextActivateAt = -1f;
    private float nextDeactivateAt = -1f;
    private float quitAt = -1f;

    private readonly List<float> frameTimes = new List<float>(512);
    private float windowStart;
    private int windowFrames;
    private int gcStart;
    private float lastLogAt;
    private bool wasBig;

    private static string Env(string name) => Environment.GetEnvironmentVariable(name);
    private static float EnvFloat(string name, float fallback)
    {
        string v = Env(name);
        return !string.IsNullOrEmpty(v) && float.TryParse(v, System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out float f) ? f : fallback;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (Env("MATE_BS_PROFILE") != "1") return;
        if (FindAnyObjectByType<MatePerfProbe>() != null) return;
        var go = new GameObject("MatePerfProbe");
        DontDestroyOnLoad(go);
        go.AddComponent<MatePerfProbe>();
    }

    private IEnumerator Start()
    {
        float auto = EnvFloat("MATE_BS_AUTO", 8f);
        float autoOff = EnvFloat("MATE_BS_AUTO_OFF", auto + 25f);
        float quit = EnvFloat("MATE_QUIT_AFTER", 0f);

        float now = Time.realtimeSinceStartup;
        nextActivateAt = now + auto;
        nextDeactivateAt = now + autoOff;
        quitAt = quit > 0f ? now + quit : -1f;

        // Wait for the avatar handler to exist (the model is instantiated after scene load).
        for (int i = 0; i < 600 && handler == null; i++)
        {
            var all = FindObjectsByType<AvatarBigScreenHandler>(FindObjectsSortMode.None);
            for (int k = 0; k < all.Length; k++)
            {
                if (all[k] != null && all[k].avatarAnimator != null) { handler = all[k]; break; }
            }
            if (handler == null) yield return null;
        }

        Debug.Log($"[{Tag}] probe ready handler={(handler != null)} auto={auto} autoOff={autoOff} quit={quit} " +
                  $"targetFps={Application.targetFrameRate} vsync={QualitySettings.vSyncCount} " +
                  $"screen={Screen.width}x{Screen.height} res={Screen.currentResolution.width}x{Screen.currentResolution.height}");
        ResetWindow();
    }

    private static string Tag => Env("MATE_BS_PROBE_TAG") ?? "BSProbe";

    private void ResetWindow()
    {
        frameTimes.Clear();
        windowStart = Time.realtimeSinceStartup;
        windowFrames = 0;
        gcStart = GC.CollectionCount(0);
        lastLogAt = windowStart;
    }

    private void Update()
    {
        float now = Time.realtimeSinceStartup;

        if (handler != null && nextActivateAt > 0f && now >= nextActivateAt)
        {
            nextActivateAt = -1f;
            Debug.Log($"[{Tag}] ACTIVATE big screen");
            handler.ToggleBigScreenFromUI();
        }
        if (handler != null && nextDeactivateAt > 0f && now >= nextDeactivateAt)
        {
            nextDeactivateAt = -1f;
            Debug.Log($"[{Tag}] DEACTIVATE big screen");
            handler.ToggleBigScreenFromUI();
        }
        if (quitAt > 0f && now >= quitAt)
        {
            quitAt = -1f;
            Debug.Log($"[{Tag}] QUIT");
            Application.Quit();
        }

        frameTimes.Add(Time.unscaledDeltaTime);
        windowFrames++;

        if (now - lastLogAt >= 1f)
        {
            lastLogAt = now;
            LogWindow(handler != null && handler.IsBigScreenActive);
        }

        bool big = handler != null && handler.IsBigScreenActive;
        if (big != wasBig)
        {
            wasBig = big;
            RectInt r = default;
            var wm = WindowManager.Instance;
            bool hasRect = wm != null && wm.GetWindowRect(out r);
            Debug.Log($"[{Tag}] state big={big} window={(hasRect ? r.width + "x" + r.height + "@" + r.x + "," + r.y : "?")} " +
                      $"screen={Screen.width}x{Screen.height} targetFps={Application.targetFrameRate}");
            ResetWindow();
        }
    }

    private void LogWindow(bool big)
    {
        int n = frameTimes.Count;
        if (n == 0) { ResetWindow(); return; }
        frameTimes.Sort();
        float sum = 0f;
        for (int i = 0; i < n; i++) sum += frameTimes[i];
        float avg = sum / n;
        float p50 = frameTimes[Mathf.Clamp((int)(n * 0.50f), 0, n - 1)];
        float p95 = frameTimes[Mathf.Clamp((int)(n * 0.95f), 0, n - 1)];
        float max = frameTimes[n - 1];
        float target = Application.targetFrameRate > 0 ? Application.targetFrameRate : 120f;
        float hitchMs = Mathf.Max(1.5f / target, 0.050f) * 1000f;
        int hitches = 0;
        int over33 = 0;
        for (int i = 0; i < n; i++)
        {
            if (frameTimes[i] * 1000f >= hitchMs) hitches++;
            if (frameTimes[i] >= 0.0334f) over33++;
        }
        int gc = GC.CollectionCount(0) - gcStart;
        Debug.Log($"[{Tag}] {(big ? "BIG" : "win")} fps={1f / Mathf.Max(avg, 0.0001f):F1} " +
                  $"avg={avg * 1000f:F1}ms p50={p50 * 1000f:F1} p95={p95 * 1000f:F1} max={max * 1000f:F1} " +
                  $"frames={n} hitches={hitches} over33={over33} gc={gc} target={Application.targetFrameRate} " +
                  $"screen={Screen.width}x{Screen.height}");
        ResetWindow();
    }
}
