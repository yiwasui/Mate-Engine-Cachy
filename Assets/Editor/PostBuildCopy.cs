using UnityEditor;
using UnityEditor.Callbacks;
using System.IO;
using UnityEngine;

public abstract class PostBuildCopy
{
    [PostProcessBuild]
    public static void OnPostprocessBuild(BuildTarget target, string pathToBuiltProject)
    {
        string buildDir = Path.GetDirectoryName(pathToBuiltProject);

        string launcherScript = Path.Combine(Directory.GetCurrentDirectory(), "launch.sh");
        string installerScript = Path.Combine(Directory.GetCurrentDirectory(), "install.sh");
        
        if (buildDir != null)
        {
            string scriptDestination = Path.Combine(buildDir, "launch.sh");
            
            if (File.Exists(launcherScript))
            {
                File.Copy(launcherScript, scriptDestination, true);
                Debug.Log("Copied launch.sh to build folder.");
            }
            else
            {
                Debug.LogError("Looks like you forgot to put a extra but important script to launch the game!");
            }

            // Keep a copy inside the payload too, so `build/install.sh` works without guessing
            // where the payload directory is.
            scriptDestination = Path.Combine(buildDir, "install.sh");
            if (File.Exists(installerScript))
            {
                File.Copy(installerScript, scriptDestination, true);
                Debug.Log("Copied install.sh to build folder.");
            }

            scriptDestination = Path.Combine(buildDir, "..", "install.sh");
            
            if (File.Exists(installerScript))
            {
                File.Copy(installerScript, scriptDestination, true);
                Debug.Log("Copied install.sh outside the build folder.");
            }
            else
            {
                Debug.LogError("Looks like you forgot to put a extra but important script to install the game!");
            }

            // The GTK file picker used by the VRM/ME and mod loaders. It normally gets
            // imported and copied by Unity, but its .meta historically had no PluginImporter
            // block, so it silently stayed out of player builds. Keep a post-build copy as a
            // safety net.
            string sfbSource = Path.Combine(Directory.GetCurrentDirectory(),
                "Assets/MATE ENGINE - Packages/StandaloneFileBrowser/Plugins/Linux/x86_64/libStandaloneFileBrowser.so");
            string sfbDir = Path.Combine(buildDir, "MateEngineX_Data", "Plugins", "x86_64");
            if (File.Exists(sfbSource))
            {
                Directory.CreateDirectory(sfbDir);
                File.Copy(sfbSource, Path.Combine(sfbDir, "libStandaloneFileBrowser.so"), true);
                Debug.Log("Copied libStandaloneFileBrowser.so to build folder.");
            }
            else
            {
                Debug.LogWarning("libStandaloneFileBrowser.so was not found; file pickers may fail at runtime.");
            }
        }
    }
}
