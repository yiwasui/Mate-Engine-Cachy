using UnityEngine;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

public class AvatarBigScreenHandler : MonoBehaviour
{
    [Header("Keybinds")]
    public List<KeyCode> ToggleKeys = new List<KeyCode> { KeyCode.B };

    [Header("Animator & Bone Selection")]
    public Animator avatarAnimator;
    public HumanBodyBones attachBone = HumanBodyBones.Head;

    [Header("Camera")]
    public Camera MainCamera;
    [Tooltip("Override for Zoom: Camera FOV (Perspective) or Size (Orthographic). 0 = auto.")]
    public float TargetZoom = 0f;
    public float ZoomMoveSpeed = 10f;
    [Tooltip("Y-Offset to bone position (meters, before scaling)")]
    public float YOffset = 0.08f;

    [Header("Fade Animation")]
    public float FadeYOffset = 0.5f;
    public float FadeInDuration = 0.5f;
    public float FadeOutDuration = 0.5f;

    [Header("Frame Rate")]
    [Tooltip("While Big Screen is active, raise the frame rate cap to at least this value so the " +
             "close-up does not judder under the normal 30 fps desktop-pet cap. 0 = leave the cap alone.")]
    public int BigScreenFps = 60;

    [Header("Canvas Blocking")]
    public GameObject moveCanvas;

    private IntPtr unityWindow = IntPtr.Zero;
    private bool isBigScreenActive = false;
    private Vector3 originalCamPos;
    private Quaternion originalCamRot;
    private float originalFOV;
    private float originalOrthoSize;
    private RectInt originalWindowRect;
    private bool originalRectSet = false;
    private bool recoveryDone = false;
    private Transform bone;
    private Transform neckBone;
    private bool originalAllowMSAA;
    private bool originalAllowHDR;
    private AvatarAnimatorController avatarAnimatorController;
    private bool moveCanvasWasActive = false;
    private Coroutine fadeCoroutine;
    private bool isFading = false;
    private bool isInDesktopTransition = false;
    private int savedTargetFrameRate = int.MinValue;

    public static List<AvatarBigScreenHandler> ActiveHandlers = new List<AvatarBigScreenHandler>();
    private static readonly int IsBigScreen = Animator.StringToHash("isBigScreen");

    public bool IsBigScreenActive => isBigScreenActive;

    void OnEnable()
    {
        if (!ActiveHandlers.Contains(this))
            ActiveHandlers.Add(this);
    }
    void OnDisable()
    {
        ActiveHandlers.Remove(this);
        if (isBigScreenActive) ApplyBigScreenFrameRate(false);
    }

    void OnApplicationQuit()
    {
        // A quit while the close-up is still on screen would otherwise leave the raised frame
        // rate in place while the engine tears down.
        if (isBigScreenActive) ApplyBigScreenFrameRate(false);
    }

    public void ToggleBigScreenFromUI()
    {
        if (!isBigScreenActive)
            ActivateBigScreen();
        else
            DeactivateBigScreen();
    }

    void Start()
    {
        if (WindowManager.Instance != null)
        {
            unityWindow = WindowManager.Instance.UnityWindow;
        }
        if (MainCamera == null) MainCamera = Camera.main;
        if (avatarAnimator == null) avatarAnimator = GetComponent<Animator>();
        if (MainCamera != null)
        {
            originalCamPos = MainCamera.transform.position;
            originalCamRot = MainCamera.transform.rotation;
            originalFOV = MainCamera.fieldOfView;
            originalOrthoSize = MainCamera.orthographicSize;
        }
        if (unityWindow != IntPtr.Zero && WindowManager.Instance.GetWindowRect(unityWindow, out RectInt r))
        {
            originalWindowRect = r;
            originalRectSet = true;
        }
        avatarAnimatorController = GetComponent<AvatarAnimatorController>();
        FixLeftoverBigScreenWindow();
    }

    /// <summary>
    /// If the previous session was closed while the close-up was active, Unity remembers the
    /// full-screen resolution as the mascot's window size and the pet opens covering the whole
    /// screen. Detect that leftover geometry and bring the window back to a normal pet size.
    /// </summary>
    void FixLeftoverBigScreenWindow()
    {
        var wm = WindowManager.Instance;
        if (wm == null || unityWindow == IntPtr.Zero) return;

        // Refresh the monitor list so the window and monitor rects share one coordinate space
        // (physical X11 pixels or KWin logical pixels, depending on the backend).
        wm.QueryMonitors();
        if (!wm.GetWindowRect(unityWindow, out RectInt r)) return;
        originalWindowRect = r;
        originalRectSet = true;

        var monitors = wm.GetAllMonitors();
        if (monitors == null || monitors.Count == 0) return;

        RectInt best = default;
        float bestOverlap = 0f;
        foreach (var m in monitors.Values)
        {
            float overlap = OverlapArea(r, m);
            if (overlap > bestOverlap) { bestOverlap = overlap; best = m; }
        }
        if (bestOverlap <= 0f) return;

        if (r.width < best.width * 0.95f || r.height < best.height * 0.95f) return;

        int w = Mathf.Min(1536, Mathf.RoundToInt(best.width * 0.6f));
        int h = Mathf.RoundToInt(w * 1025f / 1536f);
        var target = new RectInt(best.x + (best.width - w) / 2, best.y + (best.height - h) / 2, w, h);
        wm.SetWindowRect(target);
        originalWindowRect = target;
        Debug.Log($"[BigScreen] recovered normal window size {w}x{h} from leftover full-screen geometry");
    }

    public void SetAnimator(Animator a) => avatarAnimator = a;

    void Update()
    {
        // The window manager is not necessarily ready during Start, so the leftover close-up
        // geometry check is retried once the app has been running for a moment.
        if (!recoveryDone && !isBigScreenActive && Time.timeSinceLevelLoad > 2f)
        {
            recoveryDone = true;
            FixLeftoverBigScreenWindow();
        }

        foreach (var key in ToggleKeys)
        {
            if (Input.GetKeyDown(key))
            {
                if (!isBigScreenActive && !isFading)
                    ActivateBigScreen();
                else if (isBigScreenActive && !isFading)
                    DeactivateBigScreen();
                break;
            }
        }
    }

    void LateUpdate()
    {
        // Follow the bone in LateUpdate so we read the pose the animator applied this frame.
        // Doing it in Update produced a one-frame lag behind the already-zoomed-in camera,
        // which showed up as jitter while the avatar was animating.
        if (isBigScreenActive && MainCamera != null && bone != null && avatarAnimator != null && !isFading && !isInDesktopTransition)
            UpdateBigScreenCamera();
    }

    void UpdateBigScreenCamera()
    {
        var scale = avatarAnimator.transform.lossyScale.y;
        var headPos = bone.position;
        var neck = neckBone;
        float headHeight = Mathf.Max(0.12f, neck ? Mathf.Abs(headPos.y - neck.position.y) : 0.25f) * scale;
        float buffer = 1.4f;

        Vector3 camPos = originalCamPos;
        camPos.y = headPos.y + YOffset * scale;
        MainCamera.transform.position = camPos;
        MainCamera.transform.rotation = Quaternion.identity;

        if (TargetZoom > 0f)
        {
            if (MainCamera.orthographic) MainCamera.orthographicSize = TargetZoom * scale;
            else MainCamera.fieldOfView = TargetZoom;
        }
        else
        {
            if (MainCamera.orthographic)
                MainCamera.orthographicSize = headHeight * buffer;
            else
            {
                float dist = Mathf.Abs(MainCamera.transform.position.z - headPos.z);
                MainCamera.fieldOfView = Mathf.Clamp(
                    2f * Mathf.Atan((headHeight * buffer) / (2f * dist)) * Mathf.Rad2Deg, 10f, 60f);
            }
        }
    }

    void ActivateBigScreen()
    {
        if (isBigScreenActive) return;
        SaveCameraState();
        neckBone = avatarAnimator ? avatarAnimator.GetBoneTransform(HumanBodyBones.Neck) : null;

        if (moveCanvas != null)
            moveCanvasWasActive = moveCanvas.activeSelf;

        isBigScreenActive = true;
        ApplyBigScreenRendering(true);
        ApplyBigScreenFrameRate(true);
        if (avatarAnimator != null) avatarAnimator.SetBool(IsBigScreen, true);
        if (avatarAnimatorController != null) avatarAnimatorController.BlockDraggingOverride = true;
        if (moveCanvas != null && moveCanvas.activeSelf) moveCanvas.SetActive(false);

        bone = avatarAnimator ? avatarAnimator.GetBoneTransform(attachBone) : null;
        if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
        fadeCoroutine = StartCoroutine(BigScreenEnterSequence());
    }

    void DeactivateBigScreen()
    {
        if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
        fadeCoroutine = StartCoroutine(BigScreenExitSequence());
    }

    void SaveCameraState()
    {
        if (MainCamera != null)
        {
            originalCamPos = MainCamera.transform.position;
            originalCamRot = MainCamera.transform.rotation;
            originalFOV = MainCamera.fieldOfView;
            originalOrthoSize = MainCamera.orthographicSize;
            originalAllowMSAA = MainCamera.allowMSAA;
            originalAllowHDR = MainCamera.allowHDR;
        }
    }

    void ApplyBigScreenRendering(bool bigScreen)
    {
        if (MainCamera == null) return;
        if (bigScreen)
        {
            // Ultra quality uses 8x MSAA. At Big Screen resolution (2561x1601) that is a lot
            // of extra GPU work, and the default setup renders no post effects while zoomed in.
            bool needsPost = SaveLoadHandler.Instance != null &&
                             (SaveLoadHandler.Instance.data.bloom || SaveLoadHandler.Instance.data.ambientOcclusion);
            MainCamera.allowMSAA = false;
            MainCamera.allowHDR = needsPost;
        }
        else
        {
            MainCamera.allowMSAA = originalAllowMSAA;
            MainCamera.allowHDR = originalAllowHDR;
        }
    }

    /// <summary>
    /// The desktop-pet window is normally capped at the user's FPS limit (often 30), which makes
    /// the zoomed-in close-up look steppy on high refresh displays. Raise the cap while Big Screen
    /// is active and put the user's own limit back on the way out (re-applied through FPSLimiter so
    /// a limit the user changed meanwhile wins).
    /// </summary>
    void ApplyBigScreenFrameRate(bool big)
    {
        if (!Application.isPlaying) return;
        int desired = BigScreenFps;
        string env = Environment.GetEnvironmentVariable("MATE_BS_FPS");
        if (!string.IsNullOrEmpty(env) && int.TryParse(env, out int parsed)) desired = parsed;

        if (big)
        {
            if (desired <= 0) return;
            int current = Application.targetFrameRate;
            if (current <= 0 || current >= desired) return; // uncapped or already faster
            savedTargetFrameRate = current;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = desired;
            Debug.Log($"[BigScreen] frame rate boost {current} -> {desired}");
        }
        else
        {
            if (savedTargetFrameRate == int.MinValue) return;
            int restore = savedTargetFrameRate;
            savedTargetFrameRate = int.MinValue;

            var limiters = FindObjectsByType<FPSLimiter>(FindObjectsSortMode.None);
            if (limiters != null && limiters.Length > 0)
            {
                for (int i = 0; i < limiters.Length; i++)
                    if (limiters[i] != null) limiters[i].ApplyFPSLimit();
            }
            else Application.targetFrameRate = restore;
            Debug.Log($"[BigScreen] frame rate restored -> {Application.targetFrameRate}");
        }
    }

    IEnumerator FadeCameraY(bool fadeIn)
    {
        isFading = true;
        if (avatarAnimator == null || bone == null || MainCamera == null)
        { isFading = false; yield break; }

        var scale = avatarAnimator.transform.lossyScale.y;
        var headPos = bone.position;
        float baseY = headPos.y + YOffset * scale;
        float fadeY = baseY + FadeYOffset;

        Vector3 camPos = MainCamera.transform.position;
        float fromY = fadeIn ? fadeY : baseY;
        float toY = fadeIn ? baseY : fadeY;
        float duration = fadeIn ? FadeInDuration : FadeOutDuration;
        float time = 0f;

        var neck = neckBone;
        float headHeight = Mathf.Max(0.12f, neck ? Mathf.Abs(headPos.y - neck.position.y) : 0.25f) * scale;
        float buffer = 1.4f;

        while (time < duration)
        {
            float curve = Mathf.SmoothStep(0, 1, time / duration);
            camPos.y = Mathf.Lerp(fromY, toY, curve);
            MainCamera.transform.position = camPos;
            MainCamera.transform.rotation = Quaternion.identity;
            if (TargetZoom > 0f)
            {
                if (MainCamera.orthographic) MainCamera.orthographicSize = TargetZoom * scale;
                else MainCamera.fieldOfView = TargetZoom;
            }
            else
            {
                if (MainCamera.orthographic)
                    MainCamera.orthographicSize = headHeight * buffer;
                else
                {
                    float dist = Mathf.Abs(MainCamera.transform.position.z - headPos.z);
                    MainCamera.fieldOfView = Mathf.Clamp(
                        2f * Mathf.Atan((headHeight * buffer) / (2f * dist)) * Mathf.Rad2Deg, 10f, 60f);
                }
            }
            time += Time.deltaTime;
            yield return null;
        }

        camPos.y = toY;
        MainCamera.transform.position = camPos;
        MainCamera.transform.rotation = Quaternion.identity;
        if (TargetZoom > 0f)
        {
            if (MainCamera.orthographic) MainCamera.orthographicSize = TargetZoom * scale;
            else MainCamera.fieldOfView = TargetZoom;
        }
        else
        {
            if (MainCamera.orthographic)
                MainCamera.orthographicSize = headHeight * buffer;
            else
            {
                float dist = Mathf.Abs(MainCamera.transform.position.z - headPos.z);
                MainCamera.fieldOfView = Mathf.Clamp(
                    2f * Mathf.Atan((headHeight * buffer) / (2f * dist)) * Mathf.Rad2Deg, 10f, 60f);
            }
        }
        if (!fadeIn)
        {
            isBigScreenActive = false;
            if (avatarAnimator != null) avatarAnimator.SetBool(IsBigScreen, false);
            if (avatarAnimatorController != null) avatarAnimatorController.BlockDraggingOverride = false;
            if (moveCanvas != null && moveCanvasWasActive) moveCanvas.SetActive(true);
            if (unityWindow != IntPtr.Zero && originalRectSet)
            {
                yield return StartCoroutine(ResizeWindowHidden(originalWindowRect));
            }
            if (MainCamera != null)
            {
                MainCamera.transform.position = originalCamPos;
                MainCamera.transform.rotation = originalCamRot;
                MainCamera.fieldOfView = originalFOV;
                MainCamera.orthographicSize = originalOrthoSize;
            }
            ApplyBigScreenRendering(false);
            ApplyBigScreenFrameRate(false);
        }
        isFading = false;
    }
    
    private RectInt FindBestMonitorRect(RectInt windowRect)
    {
        if (WindowManager.Instance == null)
            return new RectInt(0, 0, Screen.currentResolution.width, Screen.currentResolution.height);

        // QueryMonitors() may switch between physical X11 pixels and KWin's logical pixels.
        // Refresh it so the window rect and the monitor rects share one coordinate space.
        WindowManager.Instance.QueryMonitors();
        
        List<RectInt> monitorRects = WindowManager.Instance.GetAllMonitors().Values.ToList();
        if (monitorRects.Count == 0)
            return new RectInt(0, 0, Screen.currentResolution.width, Screen.currentResolution.height);

        int idx = -1;
        float maxArea = 0;
        for (int i = 0; i < monitorRects.Count; i++)
        {
            float overlap = OverlapArea(windowRect, monitorRects[i]);
            if (overlap > maxArea) { idx = i; maxArea = overlap; }
        }

        // The window may be completely off-screen (or the monitor list may have just changed).
        // Fall back to the monitor under the window center, then to the first monitor.
        if (idx < 0)
        {
            float cx = windowRect.x + windowRect.width * 0.5f;
            float cy = windowRect.y + windowRect.height * 0.5f;
            for (int i = 0; i < monitorRects.Count; i++)
            {
                var m = monitorRects[i];
                if (cx >= m.x && cx < m.x + m.width && cy >= m.y && cy < m.y + m.height)
                {
                    idx = i;
                    break;
                }
            }
        }
        if (idx < 0) idx = 0;

        // Big Screen must fill the whole monitor, so return the monitor rect itself rather
        // than a rect centered around the current (small) window.
        return monitorRects[idx];
    }

    float OverlapArea(RectInt a, RectInt b)
    {
        float x1 = Mathf.Max(a.x, b.x), x2 = Mathf.Min(a.x + a.width, b.x + b.width);
        float y1 = Mathf.Max(a.y, b.y), y2 = Mathf.Min(a.y + a.height, b.y + b.height);
        float w = x2 - x1, h = y2 - y1;
        return (w > 0 && h > 0) ? w * h : 0;
    }

    IEnumerator GlideAvatarDesktop(float duration, bool toFadeY)
    {
        isInDesktopTransition = true;
        if (avatarAnimator == null || bone == null || MainCamera == null)
        { isInDesktopTransition = false; yield break; }

        var scale = avatarAnimator.transform.lossyScale.y;
        var headPos = bone.position;
        float baseY = headPos.y + YOffset * scale;
        float fadeY = baseY + FadeYOffset;

        Vector3 camPos = MainCamera.transform.position;
        float fromY = toFadeY ? baseY : fadeY;
        float toY = toFadeY ? fadeY : baseY;
        float time = 0f;

        while (time < duration)
        {
            camPos.y = Mathf.Lerp(fromY, toY, Mathf.SmoothStep(0, 1, time / duration));
            MainCamera.transform.position = camPos;
            time += Time.deltaTime;
            yield return null;
        }
        camPos.y = toY;
        MainCamera.transform.position = camPos;

        if (toFadeY && unityWindow != IntPtr.Zero)
        {
            if (WindowManager.Instance.GetWindowRect(unityWindow, out RectInt windowRect))
            {
                RectInt targetScreen = FindBestMonitorRect(windowRect);
                originalWindowRect = windowRect;
                originalRectSet = true;
                yield return StartCoroutine(ResizeWindowHidden(targetScreen));
            }
        }
        if (!toFadeY && MainCamera != null)
        {
            MainCamera.transform.position = originalCamPos;
            MainCamera.transform.rotation = originalCamRot;
            MainCamera.fieldOfView = originalFOV;
            MainCamera.orthographicSize = originalOrthoSize;
        }
        isInDesktopTransition = false;
    }

    IEnumerator ResizeWindowHidden(RectInt targetRect)
    {
        var wm = WindowManager.Instance;
        if (wm == null || unityWindow == IntPtr.Zero) yield break;

        // The camera has already glided off-screen / the view has faded out here (transparent
        // content). Hide the window from the compositor while the geometry changes so newly
        // exposed areas never flash black, then wait until Unity has presented a frame at
        // the new size before showing it again.
        wm.SetWindowOpacity(0f);
        yield return null;

        wm.SetWindowRect(targetRect);

        float deadline = Time.unscaledTime + 1f;
        while (Time.unscaledTime < deadline)
        {
            if (wm.GetWindowRect(unityWindow, out RectInt current) &&
                current.x == targetRect.x && current.y == targetRect.y &&
                current.width == targetRect.width && current.height == targetRect.height)
                break;
            yield return null;
        }

        // ConfigureNotify needs to be processed and the swap chain rebuilt at the new size
        // before the window content is visible again.
        yield return null;
        yield return null;
        wm.SetWindowOpacity(1f);
    }

    IEnumerator BigScreenEnterSequence()
    {
        yield return StartCoroutine(GlideAvatarDesktop(0.4f, true));
        yield return StartCoroutine(FadeCameraY(true));
    }
    IEnumerator BigScreenExitSequence()
    {
        yield return StartCoroutine(FadeCameraY(false));
        yield return StartCoroutine(GlideAvatarDesktop(0.4f, false));
    }
}
