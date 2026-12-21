using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

/// <summary>
/// Scans XDG .desktop files to list installed applications and turns each entry into a set of
/// normalized matching tokens. PulseAudio stream names / process binaries are matched against
/// those tokens (and, as a fallback, the executable's install directory), which lets the dance
/// whitelist refer to installed apps instead of only currently-playing audio streams.
/// </summary>
public static class InstalledAppCatalog
{
    public sealed class InstalledApp
    {
        public string DesktopId;
        public string Name;
        public string NameZh;
        public string NameEn;
        public string ExecName;
        public string StartupWMClass;
        public string InstallDir;
        public int CategoryRank = 3;
        public readonly List<string> Tokens = new List<string>();

        public string DisplayName(bool chinese)
        {
            if (chinese && !string.IsNullOrEmpty(NameZh)) return NameZh;
            if (!chinese && !string.IsNullOrEmpty(NameEn)) return NameEn;
            if (!string.IsNullOrEmpty(Name)) return Name;
            return DesktopId;
        }
    }

    private static readonly object Gate = new object();
    private static List<InstalledApp> cached;
    private static Dictionary<string, InstalledApp> byKey;
    private static readonly HashSet<string> Generic = new HashSet<string>(StringComparer.Ordinal)
    {
        "env", "sh", "bash", "dash", "zsh", "fish", "python", "python3", "python2", "java", "node",
        "nodejs", "electron", "wine", "wine64", "wineserver", "flatpak", "snap", "pkexec", "systemctl",
        "systemd", "launcher", "start", "client", "app", "bin", "usr", "opt", "lib", "lib64", "sbin",
        "xdgopen", "gio", "kdeopen", "exoopen", "xdgsettings", "run", "bashscript", "startsh",
        "bwrap", "proot", "distrobox", "exec", "startup", "shstem", "steamlaunch"
    };
    private static readonly HashSet<string> GenericDirs = new HashSet<string>(StringComparer.Ordinal)
    {
        "/", "/usr", "/usr/bin", "/usr/local", "/usr/local/bin", "/usr/lib", "/usr/lib64", "/usr/share",
        "/bin", "/sbin", "/lib", "/lib64", "/opt", "/home", "/snap", "/var", "/tmp", "/etc"
    };

    private static readonly string[] DesktopDirs =
    {
        "applications",
        "applications", // placeholder for XDG_DATA_DIRS entries
    };

    public static List<InstalledApp> Get(bool forceRefresh = false)
    {
        lock (Gate)
        {
            if (cached == null || forceRefresh) ScanLocked();
            return cached;
        }
    }

    /// <summary>Find the catalog entry that a stored whitelist key refers to (desktop ID first).</summary>
    public static InstalledApp Find(string key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        lock (Gate)
        {
            if (cached == null) ScanLocked();
            if (byKey.TryGetValue(key, out var app)) return app;
            // Stored whitelist entries may still carry the ".desktop" suffix; catalog IDs do not.
            if (key.EndsWith(".desktop", StringComparison.OrdinalIgnoreCase))
            {
                string bare = key.Substring(0, key.Length - 8);
                if (byKey.TryGetValue(bare, out app)) return app;
            }
            return null;
        }
    }

    public static string Normalize(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return "";
        var sb = new StringBuilder(raw.Length);
        foreach (char ch in raw)
        {
            if (char.IsLetterOrDigit(ch)) sb.Append(char.ToLowerInvariant(ch));
        }
        return sb.ToString();
    }

    public static bool IsGenericToken(string token)
    {
        return string.IsNullOrEmpty(token) || token.Length <= 1 || Generic.Contains(token);
    }

    public static void AddToken(HashSet<string> set, string raw)
    {
        if (string.IsNullOrEmpty(raw)) return;
        string n = Normalize(raw);
        AddNormalized(set, n);
        // PulseAudio application names sometimes carry a role suffix ("Microsoft Edge input").
        if (n.Length > 5)
        {
            if (n.EndsWith("input", StringComparison.Ordinal)) AddNormalized(set, n.Substring(0, n.Length - 5));
            if (n.EndsWith("output", StringComparison.Ordinal)) AddNormalized(set, n.Substring(0, n.Length - 6));
        }
    }

    private static void AddNormalized(HashSet<string> set, string n)
    {
        if (string.IsNullOrEmpty(n) || IsGenericToken(n)) return;
        set.Add(n);
    }

    public static bool IsSafeInstallDir(string dir)
    {
        if (string.IsNullOrEmpty(dir)) return false;
        dir = dir.TrimEnd('/');
        if (GenericDirs.Contains(dir)) return false;
        if (dir == "/opt/QQ" || dir == "/opt" || dir == "/usr" || dir == "/home" || dir == "/") return false;
        // Require at least two path segments and not a user's home directory itself.
        string t = dir.Trim('/');
        if (t.IndexOf('/') < 0) return false;
        if (dir.StartsWith("/home/", StringComparison.Ordinal) && dir.Split('/').Length <= 4) return false;
        return true;
    }

    public static bool IsUnder(string path, string dir)
    {
        if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(dir)) return false;
        string d = dir.TrimEnd('/');
        return path.Length > d.Length && path.StartsWith(d, StringComparison.Ordinal) && path[d.Length] == '/';
    }

    private static void ScanLocked()
    {
        cached = new List<InstalledApp>();
        byKey = new Dictionary<string, InstalledApp>(StringComparer.Ordinal);
        var added = new HashSet<string>(StringComparer.Ordinal);
        var suppressed = new HashSet<string>(StringComparer.Ordinal);

        foreach (string root in GetApplicationRoots())
        {
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(root, "*.desktop", SearchOption.AllDirectories);
            }
            catch
            {
                continue;
            }
            foreach (string file in files)
            {
                try
                {
                    string id = DesktopIdFor(root, file);
                    if (string.IsNullOrEmpty(id)) continue;
                    if (suppressed.Contains(id)) continue;
                    var app = ParseDesktop(file, id, out bool hidden);
                    if (hidden) { suppressed.Add(id); continue; }
                    if (app == null) continue;
                    if (id.IndexOf("mateengine", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        id.IndexOf("dsh.desktop", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    if (added.Contains(id)) continue;
                    added.Add(id);
                    cached.Add(app);
                    byKey[id] = app;
                }
                catch
                {
                    // A malformed desktop file must never break the list.
                }
            }
        }

        cached.Sort((a, b) =>
        {
            int c = a.CategoryRank.CompareTo(b.CategoryRank);
            if (c != 0) return c;
            return string.Compare(a.DisplayName(true), b.DisplayName(true), StringComparison.CurrentCultureIgnoreCase);
        });
        foreach (var app in cached)
        {
            if (!byKey.ContainsKey(app.DesktopId)) byKey[app.DesktopId] = app;
        }
    }

    private static IEnumerable<string> GetApplicationRoots()
    {
        var roots = new List<string>();
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string dataHome = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        if (string.IsNullOrEmpty(dataHome) && !string.IsNullOrEmpty(home))
            dataHome = Path.Combine(home, ".local/share");
        if (!string.IsNullOrEmpty(dataHome))
            roots.Add(Path.Combine(dataHome, "applications"));

        string dataDirs = Environment.GetEnvironmentVariable("XDG_DATA_DIRS");
        if (string.IsNullOrEmpty(dataDirs)) dataDirs = "/usr/local/share:/usr/share";
        foreach (string d in dataDirs.Split(':'))
        {
            if (string.IsNullOrWhiteSpace(d)) continue;
            string p = Path.Combine(d.Trim(), "applications");
            if (!roots.Contains(p)) roots.Add(p);
        }
        // Flatpak / Snap exported desktop entries when present.
        if (!string.IsNullOrEmpty(home))
        {
            AddIfMissing(roots, Path.Combine(home, ".local/share/flatpak/exports/share/applications"));
        }
        AddIfMissing(roots, "/var/lib/flatpak/exports/share/applications");
        AddIfMissing(roots, "/var/lib/snapd/desktop/applications");
        return roots;
    }

    private static void AddIfMissing(List<string> list, string p)
    {
        if (!list.Contains(p)) list.Add(p);
    }

    private static string DesktopIdFor(string root, string file)
    {
        string rel = file.Substring(root.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (rel.EndsWith(".desktop", StringComparison.OrdinalIgnoreCase)) rel = rel.Substring(0, rel.Length - 8);
        return rel.Replace(Path.DirectorySeparatorChar, '-').Replace(Path.AltDirectorySeparatorChar, '-');
    }

    private static InstalledApp ParseDesktop(string file, string id, out bool hidden)
    {
        hidden = false;
        string text;
        try { text = File.ReadAllText(file, Encoding.UTF8); }
        catch { return null; }
        if (text.Length > 262144) text = text.Substring(0, 262144);

        var kv = new Dictionary<string, string>(StringComparer.Ordinal);
        bool inEntry = false, sawEntry = false;
        foreach (string rawLine in text.Split('\n'))
        {
            string line = rawLine.TrimEnd('\r');
            if (line.Length == 0 || line[0] == '#') continue;
            if (line[0] == '[')
            {
                if (sawEntry) break;
                inEntry = line == "[Desktop Entry]";
                sawEntry |= inEntry;
                continue;
            }
            if (!inEntry) continue;
            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            string key = line.Substring(0, eq).Trim();
            string val = line.Substring(eq + 1).Trim();
            if (!kv.ContainsKey(key)) kv[key] = val;
        }
        if (!sawEntry) return null;
        if (Get(kv, "Type", "Application") != "Application") return null;
        if (Bool(kv, "Hidden")) { hidden = true; return null; }
        if (Bool(kv, "NoDisplay") || Bool(kv, "Terminal")) return null;
        string exec = Get(kv, "Exec", null);
        if (string.IsNullOrEmpty(exec)) return null;

        var app = new InstalledApp
        {
            DesktopId = id,
            Name = Get(kv, "Name", null),
            NameZh = FirstNonEmpty(Get(kv, "Name[zh_CN]", null), Get(kv, "Name[zh]", null), Get(kv, "Name[zh_TW]", null)),
            NameEn = FirstNonEmpty(Get(kv, "Name[en]", null), Get(kv, "Name[en_US]", null)),
            StartupWMClass = Get(kv, "StartupWMClass", null)
        };
        if (string.IsNullOrEmpty(app.Name)) app.Name = app.NameZh ?? app.NameEn ?? id;
        if (string.IsNullOrEmpty(app.NameEn)) app.NameEn = app.Name;

        string tryExec = Get(kv, "TryExec", null);
        if (!string.IsNullOrEmpty(tryExec) && !CommandExists(tryExec))
            return null;

        var tokenSet = new HashSet<string>(StringComparer.Ordinal);
        AddToken(tokenSet, id);
        int dot = id.LastIndexOf('.');
        if (dot >= 0 && dot + 1 < id.Length) AddToken(tokenSet, id.Substring(dot + 1));
        else AddToken(tokenSet, id);
        AddToken(tokenSet, app.Name);
        AddToken(tokenSet, app.NameZh);
        AddToken(tokenSet, app.NameEn);
        AddToken(tokenSet, app.StartupWMClass);

        bool genericLauncher = false;
        var execTokens = TokenizeExec(exec);
        string command = FirstCommand(execTokens);
        string cmdBase = BaseName(command);
        if (IsGenericLauncherCommand(cmdBase)) genericLauncher = true;
        else
        {
            app.ExecName = cmdBase;
            AddToken(tokenSet, cmdBase);
            ResolveCommand(command, cmdBase, app, tokenSet, 0, new HashSet<string>(StringComparer.Ordinal));
        }
        if (genericLauncher || tokenSet.Count == 0) return null;

        // Category ranking puts audio/video/browser/chat/games first in the list.
        string cats = Get(kv, "Categories", "");
        if (cats.IndexOf("AudioVideo", StringComparison.OrdinalIgnoreCase) >= 0 ||
            cats.IndexOf("Audio", StringComparison.OrdinalIgnoreCase) >= 0 ||
            cats.IndexOf("Video", StringComparison.OrdinalIgnoreCase) >= 0)
            app.CategoryRank = 0;
        else if (cats.IndexOf("Network", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 cats.IndexOf("Chat", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 cats.IndexOf("WebBrowser", StringComparison.OrdinalIgnoreCase) >= 0)
            app.CategoryRank = 1;
        else if (cats.IndexOf("Game", StringComparison.OrdinalIgnoreCase) >= 0)
            app.CategoryRank = 2;

        foreach (string t in tokenSet)
        {
            if (!app.Tokens.Contains(t)) app.Tokens.Add(t);
        }
        return app;
    }

    private static string Get(Dictionary<string, string> kv, string key, string fallback)
    {
        return kv.TryGetValue(key, out string v) ? v : fallback;
    }

    private static string FirstNonEmpty(params string[] values)
    {
        foreach (string v in values)
            if (!string.IsNullOrEmpty(v)) return v;
        return null;
    }

    private static bool Bool(Dictionary<string, string> kv, string key)
    {
        return kv.TryGetValue(key, out string v) && v.Equals("true", StringComparison.OrdinalIgnoreCase);
    }

    private static string BaseName(string path)
    {
        if (string.IsNullOrEmpty(path)) return "";
        int slash = path.LastIndexOf('/');
        return slash >= 0 ? path.Substring(slash + 1) : path;
    }

    private static string DirName(string path)
    {
        if (string.IsNullOrEmpty(path)) return "";
        int slash = path.LastIndexOf('/');
        return slash > 0 ? path.Substring(0, slash) : "";
    }

    private static bool IsGenericLauncherCommand(string baseName)
    {
        switch (baseName)
        {
            case "exo-open":
            case "xdg-open":
            case "gio":
            case "kde-open":
            case "kde-open5":
            case "pkexec":
            case "systemctl":
            case "xdg-settings":
            case "sh":
            case "bash":
            case "dash":
            case "zsh":
            case "env":
                return true;
        }
        return string.IsNullOrEmpty(baseName);
    }

    private static List<string> TokenizeExec(string exec)
    {
        var list = new List<string>();
        var sb = new StringBuilder();
        bool single = false, dbl = false;
        for (int i = 0; i < exec.Length; i++)
        {
            char c = exec[i];
            if (single) { if (c == '\'') single = false; else sb.Append(c); continue; }
            if (dbl) { if (c == '"') dbl = false; else sb.Append(c); continue; }
            if (c == '\'') { single = true; continue; }
            if (c == '"') { dbl = true; continue; }
            if (c == '%' && i + 1 < exec.Length)
            {
                if (exec[i + 1] == '%') sb.Append('%');
                i++;
                continue;
            }
            if (char.IsWhiteSpace(c)) { if (sb.Length > 0) { list.Add(sb.ToString()); sb.Clear(); } continue; }
            if (c == '\\' && i + 1 < exec.Length) { sb.Append(exec[++i]); continue; }
            sb.Append(c);
        }
        if (sb.Length > 0) list.Add(sb.ToString());
        return list;
    }

    private static string FirstCommand(List<string> tokens)
    {
        int i = 0;
        while (i < tokens.Count)
        {
            string t = tokens[i];
            if (BaseName(t) == "env")
            {
                i++;
                while (i < tokens.Count)
                {
                    string e = tokens[i];
                    if (e.StartsWith("-", StringComparison.Ordinal))
                    {
                        if ((e == "-u" || e == "-C" || e == "--unset" || e == "--chdir") && i + 1 < tokens.Count) i += 2;
                        else i++;
                        continue;
                    }
                    if (e.IndexOf('=') > 0) { i++; continue; }
                    break;
                }
                continue;
            }
            break;
        }
        if (i >= tokens.Count) return "";
        string cmd = tokens[i];
        string baseName = BaseName(cmd);
        if (baseName == "flatpak")
        {
            for (int j = i + 1; j < tokens.Count; j++)
                if (!tokens[j].StartsWith("-", StringComparison.Ordinal)) return tokens[j];
        }
        if (baseName == "snap")
        {
            for (int j = i + 1; j < tokens.Count; j++)
                if (!tokens[j].StartsWith("-", StringComparison.Ordinal)) return tokens[j];
        }
        if (baseName == "wine" || baseName == "wine64")
        {
            for (int j = i + 1; j < tokens.Count; j++)
                if (!tokens[j].StartsWith("-", StringComparison.Ordinal)) return tokens[j];
        }
        return cmd;
    }

    private static void ResolveCommand(string command, string baseName, InstalledApp app, HashSet<string> tokens, int depth, HashSet<string> visited)
    {
        if (depth > 3 || string.IsNullOrEmpty(command)) return;
        if (visited.Contains(command)) return;
        visited.Add(command);

        if (baseName == "flatpak" || baseName == "snap")
        {
            AddToken(tokens, baseName);
            // The app id / snap name was already selected as the command by FirstCommand.
            return;
        }
        if (baseName == "wine" || baseName == "wine64" || baseName == "env" || baseName == "sh" || baseName == "bash")
            return;
        if (IsGenericLauncherCommand(baseName)) return;

        string path = FindExecutable(command);
        if (string.IsNullOrEmpty(path)) return;

        // Shell scripts (Chrome/Edge/Steam/QQ/WeChat wrappers) usually exec the real binary;
        // follow the first exec line and also harvest absolute executable paths from the script.
        string text = TryReadScript(path);
        if (text == null) return;
        try
        {
            foreach (Match m in Regex.Matches(text, @"(?:^|[;\n])\s*exec\s+([^\n;]+)"))
            {
                var parts = TokenizeExec(m.Groups[1].Value);
                string nextRaw = FirstCommand(parts);
                string nextBase = BaseName(nextRaw);
                if (string.IsNullOrEmpty(nextBase)) continue;
                AddToken(tokens, nextBase);
                string nextPath = FindExecutable(nextRaw);
                if (!string.IsNullOrEmpty(nextPath))
                {
                    string dir = DirName(nextPath);
                    if (IsSafeInstallDir(dir))
                    {
                        if (string.IsNullOrEmpty(app.InstallDir)) app.InstallDir = dir;
                        AddDirectoryNames(tokens, dir);
                    }
                }
                ResolveCommand(nextRaw, nextBase, app, tokens, depth + 1, visited);
            }
            int found = 0;
            foreach (Match m in Regex.Matches(text, @"(?<![A-Za-z0-9_])(/(?:opt|usr|home|var|snap|lib)/[^\s""'<>;|&$()`]+)"))
            {
                if (found++ > 8) break;
                string p = m.Groups[1].Value.TrimEnd('\\');
                string bn = BaseName(p);
                if (string.IsNullOrEmpty(bn) || bn == "." || bn == "..") continue;
                AddToken(tokens, bn);
                string dir = DirName(p);
                if (IsSafeInstallDir(dir))
                {
                    if (string.IsNullOrEmpty(app.InstallDir)) app.InstallDir = dir;
                    AddDirectoryNames(tokens, dir);
                }
            }
        }
        catch { }
    }

    private static void AddDirectoryNames(HashSet<string> tokens, string dir)
    {
        try
        {
            if (!Directory.Exists(dir)) return;
            int n = 0;
            foreach (string f in Directory.EnumerateFiles(dir))
            {
                if (n++ > 120) break;
                string bn = Path.GetFileName(f);
                if (string.IsNullOrEmpty(bn) || bn.EndsWith(".so", StringComparison.OrdinalIgnoreCase)) continue;
                AddToken(tokens, bn);
            }
        }
        catch { }
    }

    private static string TryReadScript(string path)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists || info.Length < 2 || info.Length > 1048576) return null;
            byte[] buf = new byte[Math.Min(65536, (int)info.Length)];
            using (var fs = File.OpenRead(path)) { int read = fs.Read(buf, 0, buf.Length); if (read < 2) return null; }
            if (buf[0] != (byte)'#' || buf[1] != (byte)'!') return null;
            return Encoding.UTF8.GetString(buf);
        }
        catch { return null; }
    }

    private static string FindExecutable(string command)
    {
        if (string.IsNullOrEmpty(command)) return null;
        try
        {
            if (command.IndexOf('/') >= 0)
                return File.Exists(command) ? command : null;
            string pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "/usr/local/bin:/usr/bin:/bin";
            foreach (string d in pathEnv.Split(':'))
            {
                if (string.IsNullOrEmpty(d)) continue;
                string p = Path.Combine(d, command);
                if (File.Exists(p)) return p;
            }
        }
        catch { }
        return null;
    }

    private static bool CommandExists(string command)
    {
        return !string.IsNullOrEmpty(FindExecutable(command));
    }

    /// <summary>
    /// Build the token set for a whitelist. Values that look like catalog desktop IDs expand to
    /// all tokens of that app; anything else is treated as a legacy binary/name and normalized.
    /// </summary>
    public static HashSet<string> BuildWhitelistTokens(IEnumerable<string> keys, List<string> installDirs)
    {
        var tokens = new HashSet<string>(StringComparer.Ordinal);
        if (keys == null) return tokens;
        if (installDirs == null) installDirs = new List<string>();
        foreach (string key in keys)
        {
            if (string.IsNullOrEmpty(key)) continue;
            var app = Find(key);
            if (app != null)
            {
                foreach (string t in app.Tokens) tokens.Add(t);
                if (!string.IsNullOrEmpty(app.InstallDir) && !installDirs.Contains(app.InstallDir))
                    installDirs.Add(app.InstallDir);
            }
            else
            {
                AddToken(tokens, key);
            }
        }
        return tokens;
    }
}
