using UnityEngine;
using System.Collections;
using System.Runtime.InteropServices;
using System;
using System.Runtime;

public class MemoryTrim : MonoBehaviour
{
    public bool enableAutoTrim = false;
    
    [DllImport("libc.so.6", EntryPoint = "malloc_trim")]
    private static extern int malloc_trim(int pad);

    private static MemoryTrim _instance;
    public static MemoryTrim Instance => _instance ??= FindFirstObjectByType<MemoryTrim>();

    public void SetAutoTrimEnabled(bool enabled)
    {
        enableAutoTrim = enabled;
        CancelInvoke(nameof(StartupTrim));
        CancelInvoke(nameof(PeriodicTrim));
        if (enableAutoTrim)
        {
            // Never run the aggressive trim synchronously: it collects the GC, unloads assets
            // and returns heap pages, which takes tens of milliseconds. Let the avatar settle first.
            Invoke(nameof(StartupTrim), 30f);
            InvokeRepeating(nameof(PeriodicTrim), 600f, 600f); 
        }
    }
    
    void Awake()
    {
        _instance = this;
        if (enableAutoTrim)
        {
             Invoke(nameof(StartupTrim), 30f);
             InvokeRepeating(nameof(PeriodicTrim), 600f, 600f);
        }
    }

    void OnDisable()
    {
        CancelInvoke(nameof(StartupTrim));
        CancelInvoke(nameof(PeriodicTrim));
    }

    public void TrimNow()
    {
        #if UNITY_EDITOR
        return;
        #endif
        StartCoroutine(TrimRoutine());
    }

    private IEnumerator TrimRoutine()
    {
        GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, true, true);
        AsyncOperation op = Resources.UnloadUnusedAssets();
        while (!op.isDone) yield return null;
        
        malloc_trim(0);
        // Do not madvise(MADV_PAGEOUT) every anonymous mapping: that swapped out the Mono GC
        // heap and JIT code, so the next interaction paged everything back in (visible stalls).
        // GC.Collect + UnloadUnusedAssets + malloc_trim already returns released pages to the OS.
        Debug.Log("[MemoryTrim] Trim complete");
    }

    void StartupTrim() => TrimNow();
    void PeriodicTrim() => TrimNow();
}
