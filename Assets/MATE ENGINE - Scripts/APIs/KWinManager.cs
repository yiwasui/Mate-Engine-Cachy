using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Tmds.DBus;
using UnityEngine;
using KWinUUID = System.String;

[DBusInterface("org.kde.kwin.Scripting")]
internal interface IScripting : IDBusObject
{
    Task<int> loadScriptAsync(string path, string name);
    Task unloadScriptAsync(string name);
}

[DBusInterface("org.kde.kwin.Script")]
internal interface IScriptInstance : IDBusObject
{
    Task runAsync();
}

[DBusInterface("org.kdotool.callback")]
public interface IKWinCallback : IDBusObject
{
    Task ResultAsync(string id, string message);
    Task ErrorAsync(string id, string message);
    Task FinishAsync(string id);
    Task LiveAsync(string message);
}

public class KWinCallbackReceiver : IKWinCallback
{
    public ObjectPath ObjectPath => "/";
    private readonly ConcurrentDictionary<string, TaskCompletionSource<List<string>>> _pendingTasks = new();
    private readonly ConcurrentDictionary<string, List<string>> _results = new();
    /// <summary>Continuously pushed state from the persistent KWin live script.</summary>
    public Action<string> OnLive;

    public void PrepareId(string id, TaskCompletionSource<List<string>> tcs)
    {
        _pendingTasks[id] = tcs;
        _results[id] = new List<string>();
    }

    public Task ResultAsync(string id, string message)
    {
        if (_results.TryGetValue(id, out var list))
            list.Add(message);
        return Task.CompletedTask;
    }

    public Task ErrorAsync(string id, string message)
    {
        if (_pendingTasks.TryRemove(id, out var tcs))
        {
            _results.TryRemove(id, out _);
            tcs.SetException(new Exception($"KWin Script Error: {message}"));
        }
        return Task.CompletedTask;
    }

    public Task FinishAsync(string id)
    {
        if (_pendingTasks.TryRemove(id, out var tcs))
        {
            if (_results.TryRemove(id, out var list))
                tcs.SetResult(list);
        }
        return Task.CompletedTask;
    }

    public Task LiveAsync(string message)
    {
        try { OnLive?.Invoke(message); }
        catch { /* never let a parse error kill the DBus callback */ }
        return Task.CompletedTask;
    }

    public void RemoveId(string id)
    {
        _pendingTasks.TryRemove(id, out _);
        _results.TryRemove(id, out _);
    }
}

public class KWinClient
{
    public IntPtr Hwnd;
    public KWinUUID Uuid;
    public int Pid;
    public RectInt Rect;
    public int WindowType;
    public bool Minimized;
    public int MaximizeMode;
    public bool FullScreen;
    public bool OnCurrentDesktop = true;
    public string ResourceClass = string.Empty;
}

public class KWinManager : IDisposable, IWindowManagerImplementation
{
    private enum ScriptDeletionMode
    {
        DeleteOnFinishExecution,
        DeleteOnApplicationQuit
    }
    
    private Connection _connection;
    private ConnectionInfo _connectionInfo;
    private KWinCallbackReceiver _callbackHandler;
    private string _kdeVersion;
    private KWinUUID _unityUuid;
    private string _tempPath;
    private IScripting _scripting;
    private string _template;
    private bool _dbusReady;
    private bool _initialized;
    static CancellationTokenSource _CancellationTokenSource;
    Task _LoopTask;

    // Replaced (not mutated) by the polling thread so the main thread can enumerate a stable snapshot.
    private volatile List<KWinClient> _cachedClients = new();
    // KWin's frameGeometry is in logical pixels; these rects share that coordinate space.
    private volatile List<RectInt> _cachedScreens = new();
    private volatile List<float> _cachedScreenScales = new();
    private int _screenQueryCounter;
    private readonly ConcurrentDictionary<IntPtr, KWinUUID> _ptrToUuidMap = new();
    private readonly ConcurrentDictionary<KWinUUID, IntPtr> _uuidToPtrMap = new();
    private int _ptrCounter = 1;
    private DateTime _nextErrorLogUtc = DateTime.MinValue;
    
    private Vector2Int _mousePos;

    public bool IsDragging { get; set; }
    
    private volatile bool _isProcessing;
    private volatile bool _isTopmost = true;
    private volatile bool _hasSnappedWindow;
    private volatile bool _keepAboveDesired = true;
    private volatile bool _keepAboveDirty;
    private WindowType? _lastWindowType;
    private volatile bool _noBorderDesired = true;
    private volatile bool _noBorderDirty = true;
    private volatile bool _skipTaskbarDesired = true;
    private volatile bool _skipTaskbarDirty = true;

    // Persistent KWin script state. On KWin 6 the script uses a QTimer and pushes cursor /
    // window / screen changes over DBus instead of the manager reloading a script 30x per
    // second. These fields are filled on the DBus callback thread and published on the
    // polling loop thread.
    private string _liveScriptName;
    private volatile bool _liveStarted;
    private readonly object _liveLock = new();
    private readonly Dictionary<string, KWinClient> _liveClients = new();
    private readonly List<string> _liveOrder = new();
    private bool _liveClientsDirty;
    private volatile TaskCompletionSource<bool> _firstLiveMessageTcs;
    
    public KWinManager(Connection connection, ConnectionInfo connectionInfo) 
    {
        _CancellationTokenSource = new CancellationTokenSource();
        _kdeVersion = Environment.GetEnvironmentVariable("KDE_SESSION_VERSION") ?? "6";
        _tempPath = Application.temporaryCachePath;
        _LoopTask = Task.Run(() => Update(_CancellationTokenSource.Token), _CancellationTokenSource.Token);
        _connection = connection;
        _connectionInfo = connectionInfo;
    }
    
    public async Task SetupDBus()
    {
        if (_initialized) return;
        _template = $@"
            function send(msg) {{
                callDBus('{_connectionInfo.LocalName}', '/', 'org.kdotool.callback', 'Result', 'placeholder', msg);
            }}
            function err(msg) {{
                callDBus('{_connectionInfo.LocalName}', '/', 'org.kdotool.callback', 'Error', 'placeholder', msg);
            }}
            function done() {{
                callDBus('{_connectionInfo.LocalName}', '/', 'org.kdotool.callback', 'Finish', 'placeholder');
            }}";

        _callbackHandler = new KWinCallbackReceiver();
        _scripting = _connection.CreateProxy<IScripting>("org.kde.KWin", "/Scripting");

        // A previous process may have been killed while a KWin script was still loaded.
        // KWin keeps those scripts in its process, and loadScript() then fails with -1 for
        // the same plugin name. Drop any leftovers before the first real script runs.
        await UnloadStaleKWinScripts();

        await _connection.RegisterObjectAsync(_callbackHandler);
        await _connection.RegisterServiceAsync("org.kdotool.callback");
        _dbusReady = true;

        // KWin 6.8 supports QTimer inside scripts. Keep one live script loaded that pushes
        // changes instead of doing a load/run/unload round trip every 33 ms. If the live
        // script does not answer (older KWin, scripting disabled), fall back to polling.
        if (!_kdeVersion.StartsWith("5"))
        {
            try
            {
                await StartLiveScript();
            }
            catch (Exception e)
            {
                _liveStarted = false;
                UnityEngine.Debug.LogWarning("[KWinManager] live script unavailable, using polling fallback: " + e.Message);
            }
        }
    }

    private async Task UnloadStaleKWinScripts()
    {
        var names = new HashSet<string>(StringComparer.Ordinal)
        {
            "KWin_GetAll", "KWin_MoveWin", "KWin_ResizeWin",
            "KWin_GetWorkspaceSize", "KWin_SetWindowRect", "KWin_SetKeepAbove",
            "KWin_SetNoBorder", "KWin_SetSkipTaskbar"
        };

        try
        {
            if (Directory.Exists(_tempPath))
            {
                foreach (var path in Directory.GetFiles(_tempPath, "KWin_*.js"))
                    names.Add(Path.GetFileNameWithoutExtension(path));
            }
        }
        catch (Exception e)
        {
            UnityEngine.Debug.LogWarning("[KWinManager] failed to enumerate stale scripts: " + e.Message);
        }

        foreach (var name in names)
        {
            try { await _scripting.unloadScriptAsync(name); }
            catch (Exception) { }
        }

        try
        {
            if (Directory.Exists(_tempPath))
            {
                foreach (var path in Directory.GetFiles(_tempPath, "KWin_*.js"))
                {
                    try { File.Delete(path); } catch (IOException) { }
                }
            }
        }
        catch (Exception e)
        {
            UnityEngine.Debug.LogWarning("[KWinManager] failed to clear stale script files: " + e.Message);
        }
    }

    private async Task StartLiveScript()
    {
        if (_liveStarted) return;
        if (_kdeVersion.StartsWith("5"))
            throw new NotSupportedException("QTimer scripting requires KWin 6");

        string scriptBaseName = $"KWin_MateLive_{Process.GetCurrentProcess().Id}";
        string scriptPath = Path.Combine(_tempPath, scriptBaseName + ".js");
        File.WriteAllText(scriptPath, BuildLiveScript());

        int scriptId = await _scripting.loadScriptAsync(scriptPath, scriptBaseName);
        if (scriptId == -1)
        {
            try { File.Delete(scriptPath); } catch { }
            throw new Exception($"Script {scriptBaseName}.js failed to load.");
        }

        var instance = _connection.CreateProxy<IScriptInstance>("org.kde.KWin", $"/Scripting/Script{scriptId}");
        _firstLiveMessageTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _callbackHandler.OnLive = OnLiveMessage;
        try
        {
            await instance.runAsync();
            var first = await Task.WhenAny(_firstLiveMessageTcs.Task, Task.Delay(800));
            if (first != _firstLiveMessageTcs.Task)
                throw new TimeoutException("KWin live script did not respond");
        }
        catch
        {
            _callbackHandler.OnLive = null;
            try { await _scripting.unloadScriptAsync(scriptBaseName); } catch { }
            try { File.Delete(scriptPath); } catch { }
            throw;
        }
        finally
        {
            _firstLiveMessageTcs = null;
        }

        _liveScriptName = scriptBaseName;
        _liveStarted = true;
        UnityEngine.Debug.Log("[KWinManager] live window stream started");
    }

    private string BuildLiveScript()
    {
        string listExpr = _kdeVersion.StartsWith("5") ? "workspace.clientList()" : "workspace.windowList()";
        string onCurrentExpr = _kdeVersion.StartsWith("5")
            ? "(win.onAllDesktops || win.desktop === workspace.currentDesktop || (win.desktops && win.desktops.indexOf(workspace.currentDesktop) >= 0))"
            : "(win.onAllDesktops || (workspace.currentDesktop && win.desktops && win.desktops.some(function (d) { return d.id === workspace.currentDesktop.id; })))";
        return $@"
var mateLastWins = {{}};
var mateOrder = '';
var mateScreens = '';
var mateMouse = '';
function mateSend(msg) {{
    callDBus('{_connectionInfo.LocalName}', '/', 'org.kdotool.callback', 'Live', msg);
}}
function mateWinRecord(win) {{
    let g = win.frameGeometry || {{ x: 0, y: 0, width: 0, height: 0 }};
    let onCur = {onCurrentExpr};
    return 'W|' + win.internalId + '|' + win.pid + '|' + g.x + ',' + g.y + ',' + Math.round(g.width) + ',' + Math.round(g.height)
        + '|' + win.windowType + '|' + (win.minimized ? 1 : 0) + '|' + win.maximizeMode + '|' + (win.fullScreen ? 1 : 0)
        + '|' + (onCur ? 1 : 0) + '|' + (win.resourceClass || '');
}}
function mateScreensRecord() {{
    let parts = [];
    if (workspace.screens) {{
        for (let i = 0; i < workspace.screens.length; i++) {{
            let s = workspace.screens[i];
            parts.push([Math.round(s.geometry.x), Math.round(s.geometry.y), Math.round(s.geometry.width), Math.round(s.geometry.height), (s.devicePixelRatio || s.scale || 1)].join(','));
        }}
    }}
    return 'S|' + parts.join(';');
}}
function mateTick() {{
    let wins = workspace.stackingOrder;
    if (!wins) wins = {listExpr};
    let seen = {{}};
    let order = [];
    for (let i = 0; i < wins.length; i++) {{
        let win = wins[i];
        let id = String(win.internalId);
        if (seen[id]) continue;
        seen[id] = 1;
        order.push(id);
        let rec = mateWinRecord(win);
        if (mateLastWins[id] !== rec) {{
            mateLastWins[id] = rec;
            mateSend(rec);
        }}
    }}
    for (let id in mateLastWins) {{
        if (!seen[id]) {{
            delete mateLastWins[id];
            mateSend('R|' + id);
        }}
    }}
    let orderStr = order.join(',');
    if (orderStr !== mateOrder) {{
        mateOrder = orderStr;
        mateSend('O|' + orderStr);
    }}
    let sc = mateScreensRecord();
    if (sc !== mateScreens) {{
        mateScreens = sc;
        mateSend(sc);
    }}
    let mouse = workspace.cursorPos.x + ',' + workspace.cursorPos.y;
    if (mouse !== mateMouse) {{
        mateMouse = mouse;
        mateSend('Mouse:' + mouse);
    }}
}}
var mateTimer = new QTimer();
mateTimer.interval = 33;
mateTimer.timeout.connect(mateTick);
mateTimer.start();
mateTick();
";
    }

    private void OnLiveMessage(string message)
    {
        if (string.IsNullOrEmpty(message)) return;
        _firstLiveMessageTcs?.TrySetResult(true);

        if (message.StartsWith("Mouse:"))
        {
            var mouse = message.Substring("Mouse:".Length).Split(',');
            if (mouse.Length >= 2 &&
                int.TryParse(mouse[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var x) &&
                int.TryParse(mouse[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var y))
                _mousePos = new Vector2Int(x, y);
            return;
        }

        if (message.StartsWith("S|"))
        {
            var screens = new List<RectInt>();
            var scales = new List<float>();
            string payload = message.Substring(2);
            if (!string.IsNullOrEmpty(payload))
            {
                foreach (string part in payload.Split(';'))
                {
                    var fields = part.Split(',');
                    if (fields.Length < 4) continue;
                    if (!int.TryParse(fields[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var sx) ||
                        !int.TryParse(fields[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var sy) ||
                        !int.TryParse(fields[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var sw) ||
                        !int.TryParse(fields[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out var sh))
                        continue;
                    screens.Add(new RectInt(sx, sy, sw, sh));
                    float dpr = 1f;
                    if (fields.Length >= 5 &&
                        float.TryParse(fields[4], NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedDpr) &&
                        parsedDpr > 0.01f)
                        dpr = parsedDpr;
                    scales.Add(dpr);
                }
            }
            if (screens.Count > 0)
            {
                _cachedScreens = screens;
                _cachedScreenScales = scales;
            }
            return;
        }

        lock (_liveLock)
        {
            if (message.StartsWith("O|"))
            {
                _liveOrder.Clear();
                string payload = message.Substring(2);
                if (!string.IsNullOrEmpty(payload))
                _liveOrder.AddRange(payload.Split(','));
                _liveClientsDirty = true;
                PublishLiveClients();
                return;
            }

            if (message.StartsWith("R|"))
            {
                string uuid = message.Substring(2);
                _liveClients.Remove(uuid);
                _liveOrder.Remove(uuid);
                if (_uuidToPtrMap.TryRemove(uuid, out var ptr))
                    _ptrToUuidMap.TryRemove(ptr, out _);
                _liveClientsDirty = true;
                PublishLiveClients();
                return;
            }

            if (message.StartsWith("W|"))
            {
                var parts = message.Split('|');
                if (parts.Length < 10) return;
                var uuid = parts[1];
                if (string.IsNullOrEmpty(uuid)) return;
                int.TryParse(parts[2], out var pid);
                var geo = parts[3].Split(',');
                if (geo.Length < 4 ||
                    !float.TryParse(geo[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var rx) ||
                    !float.TryParse(geo[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var ry) ||
                    !float.TryParse(geo[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var rw) ||
                    !float.TryParse(geo[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var rh))
                    return;
                int.TryParse(parts[4], out var windowType);
                bool minimized = parts[5] == "1";
                int.TryParse(parts[6], out var maximizeMode);
                bool fullScreen = parts[7] == "1";
                bool onCurrent = parts[8] != "0";
                string resourceClass = parts.Length > 9 ? string.Join("|", parts, 9, parts.Length - 9) : string.Empty;
                _liveClients[uuid] = new KWinClient
                {
                    Hwnd = GetPtrFromUuid(uuid), Pid = pid, Uuid = uuid,
                    Rect = new RectInt(Mathf.RoundToInt(rx), Mathf.RoundToInt(ry), Mathf.RoundToInt(rw), Mathf.RoundToInt(rh)),
                    WindowType = windowType, Minimized = minimized, MaximizeMode = maximizeMode,
                    FullScreen = fullScreen, OnCurrentDesktop = onCurrent, ResourceClass = resourceClass
                };
                if (!_liveOrder.Contains(uuid)) _liveOrder.Add(uuid);
                _liveClientsDirty = true;
                PublishLiveClients();
            }
        }
    }

    private void PublishLiveClients()
    {
        List<KWinClient> snapshot;
        lock (_liveLock)
        {
            snapshot = new List<KWinClient>(_liveOrder.Count);
            for (int i = 0; i < _liveOrder.Count; i++)
            {
                if (_liveClients.TryGetValue(_liveOrder[i], out var client))
                    snapshot.Add(client);
            }
            _liveClientsDirty = false;
        }
        _cachedClients = snapshot;
    }

    private async Task Update(CancellationToken cancellationToken)
    {
        
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                if (_dbusReady)
                {
                    if (_liveStarted)
                    {
                        bool dirty;
                        lock (_liveLock) dirty = _liveClientsDirty;
                        if (dirty) PublishLiveClients();
                    }
                    else
                    {
                        await UpdateWindows();
                    }
                }
            }
            catch (Exception e)
            {
                // A transient DBus/KWin failure must not terminate the polling loop: window
                // snapping/dragging depend on _cachedClients being refreshed for the whole session.
                _isProcessing = false;
                if (DateTime.UtcNow >= _nextErrorLogUtc)
                {
                    _nextErrorLogUtc = DateTime.UtcNow.AddSeconds(5);
                    UnityEngine.Debug.LogWarning("[KWinManager] update failed, retrying: " + e.Message);
                }
            }

            if (!_initialized)
            {
                _unityUuid = GetSelfWindowUuid();
                if (_unityUuid != string.Empty)
                {
                    _initialized = true;
                    // Apply the real topmost state now that the window can be addressed in KWin.
                    _keepAboveDirty = true;
                }
            }

            if (_initialized && _dbusReady && _keepAboveDirty)
            {
                _keepAboveDirty = false;
                try
                {
                    await ApplyKeepAboveAsync(_isTopmost || _hasSnappedWindow);
                }
                catch (Exception e)
                {
                    _keepAboveDirty = true;
                    if (DateTime.UtcNow >= _nextErrorLogUtc)
                    {
                        _nextErrorLogUtc = DateTime.UtcNow.AddSeconds(5);
                        UnityEngine.Debug.LogWarning("[KWinManager] keepAbove update failed, retrying: " + e.Message);
                    }
                }
            }

            if (_initialized && _dbusReady && _noBorderDirty)
            {
                _noBorderDirty = false;
                try
                {
                    await ApplyWindowPropertyAsync("KWin_SetNoBorder", "noBorder", _noBorderDesired);
                }
                catch (Exception e)
                {
                    _noBorderDirty = true;
                    if (DateTime.UtcNow >= _nextErrorLogUtc)
                    {
                        _nextErrorLogUtc = DateTime.UtcNow.AddSeconds(5);
                        UnityEngine.Debug.LogWarning("[KWinManager] noBorder update failed, retrying: " + e.Message);
                    }
                }
            }

            if (_initialized && _dbusReady && _skipTaskbarDirty)
            {
                _skipTaskbarDirty = false;
                try
                {
                    await ApplyWindowPropertyAsync("KWin_SetSkipTaskbar", "skipTaskbar", _skipTaskbarDesired);
                }
                catch (Exception e)
                {
                    _skipTaskbarDirty = true;
                    if (DateTime.UtcNow >= _nextErrorLogUtc)
                    {
                        _nextErrorLogUtc = DateTime.UtcNow.AddSeconds(5);
                        UnityEngine.Debug.LogWarning("[KWinManager] skipTaskbar update failed, retrying: " + e.Message);
                    }
                }
            }
            
            try
            {
                // Live mode is event-driven: geometry is published directly from the DBus
                // callback, so this loop only needs to run housekeeping at a low rate.
                int delayMs = _liveStarted ? (_initialized ? 250 : 50) : 33;
                await Task.Delay(delayMs, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task UpdateWindows()
    {
        var cachedClients = new List<KWinClient>();
        var cachedScreens = new List<RectInt>();
        var cachedScreenScales = new List<float>();
        var activeUuids = new HashSet<KWinUUID>();
        var resultLines = await GetAllInOne();
        foreach (var line in resultLines)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            if (line.StartsWith("Mouse:"))
            {
                var mouse = line.Substring("Mouse:".Length).Split(',');
                if (mouse.Length >= 2 &&
                    int.TryParse(mouse[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var x) &&
                    int.TryParse(mouse[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var y))
                    _mousePos = new Vector2Int(x, y);
            }
            else if (line.StartsWith("Screen:"))
            {
                var parts = line.Substring("Screen:".Length).Split(',');
                if (parts.Length >= 4 &&
                    int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var sx) &&
                    int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var sy) &&
                    int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var sw) &&
                    int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out var sh))
                {
                    cachedScreens.Add(new RectInt(sx, sy, sw, sh));
                    float dpr = 1f;
                    if (parts.Length >= 5 &&
                        float.TryParse(parts[4], NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedDpr) &&
                        parsedDpr > 0.01f)
                        dpr = parsedDpr;
                    cachedScreenScales.Add(dpr);
                }
            }
            else if (line.StartsWith("W|"))
            {
                // Extended record: W|uuid|pid|x,y,w,h|windowType|minimized|maximizeMode|fullScreen|onCurrentDesktop|resourceClass
                var parts = line.Split('|');
                if (parts.Length < 10) continue;
                var uuid = parts[1];
                if (string.IsNullOrEmpty(uuid)) continue;
                int.TryParse(parts[2], out var pid);
                var geo = parts[3].Split(',');
                if (geo.Length < 4) continue;
                if (!float.TryParse(geo[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var rx) ||
                    !float.TryParse(geo[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var ry) ||
                    !float.TryParse(geo[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var rw) ||
                    !float.TryParse(geo[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var rh))
                    continue;
                activeUuids.Add(uuid);
                int.TryParse(parts[4], out var windowType);
                bool minimized = parts[5] == "1";
                int.TryParse(parts[6], out var maximizeMode);
                bool fullScreen = parts[7] == "1";
                bool onCurrent = parts[8] != "0";
                string resourceClass = parts.Length > 9 ? string.Join("|", parts, 9, parts.Length - 9) : string.Empty;
                cachedClients.Add(new KWinClient
                {
                    Hwnd = GetPtrFromUuid(uuid), Pid = pid, Uuid = uuid,
                    Rect = new RectInt(Mathf.RoundToInt(rx), Mathf.RoundToInt(ry), Mathf.RoundToInt(rw), Mathf.RoundToInt(rh)),
                    WindowType = windowType, Minimized = minimized, MaximizeMode = maximizeMode,
                    FullScreen = fullScreen, OnCurrentDesktop = onCurrent, ResourceClass = resourceClass
                });
            }
            else
            {
                var prop = line.Split(':');
                if (prop.Length < 3) continue;
                var uuid = prop[0];
                if (string.IsNullOrEmpty(uuid)) continue;
                int.TryParse(prop[1], out var pid);
                var parts = prop[2].Split(',');
                if (parts.Length < 4) continue;
                // KWin 6 may report fractional geometry; parse with the invariant culture so a
                // comma-decimal locale cannot corrupt the value.
                if (!float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var rx) ||
                    !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var ry) ||
                    !float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var rw) ||
                    !float.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var rh))
                    continue;
                activeUuids.Add(uuid);
                cachedClients.Add(new KWinClient
                {
                    Hwnd = GetPtrFromUuid(uuid), Pid = pid, Uuid = uuid,
                    Rect = new RectInt(Mathf.RoundToInt(rx), Mathf.RoundToInt(ry), Mathf.RoundToInt(rw), Mathf.RoundToInt(rh))
                }); // KWin 6 sometimes returns float coordinates, hence the float parse above.
            }
        }
        var deadUuids = _uuidToPtrMap.Keys.Where(u => !activeUuids.Contains(u)).ToList();
        foreach (var uuid in deadUuids)
        {
            if (_uuidToPtrMap.TryRemove(uuid, out var ptr))
                _ptrToUuidMap.TryRemove(ptr, out _);
        }
        
        _cachedClients = cachedClients;
        // Keep the on-demand fallback result when an older cached KWin_GetAll.js (written by a
        // previous run) has no Screen: lines yet.
        if (cachedScreens.Count > 0)
        {
            _cachedScreens = cachedScreens;
            _cachedScreenScales = cachedScreenScales;
        }
    }

    private IntPtr GetPtrFromUuid(string uuid)
    {
        if (string.IsNullOrEmpty(uuid)) return IntPtr.Zero;
    
        if (_uuidToPtrMap.TryGetValue(uuid, out var existingPtr))
            return existingPtr;
    
        var newPtr = new IntPtr(Interlocked.Increment(ref _ptrCounter));
        _ptrToUuidMap[newPtr] = uuid;
        _uuidToPtrMap[uuid] = newPtr;
        return newPtr;
    }

    private KWinUUID GetUuidFromPtr(IntPtr ptr)
    {
        return _ptrToUuidMap.TryGetValue(ptr, out string uuid) ? uuid : _unityUuid;
    }
    
    public void SetWindowPosition(Vector2Int position)
    {
        Task.Run(() => MoveWindow(new Vector2Int(position.x, position.y))).GetAwaiter().GetResult();
    }

    public void SetWindowSize(Vector2Int size)
    {
        string scriptName = "KWin_ResizeWin.js";
        string jsScript = _template.Replace("placeholder", "KWin_ResizeWin") + $@"
            for (let w of workspace.{(_kdeVersion.StartsWith("5") ? "clientList" : "windowList")}()) {{
                if (w.internalId.toString() == ""{_unityUuid}"") {{
                    w.frameGeometry = {{ x: w.frameGeometry.x, y: w.frameGeometry.y, width: {size.x}, height: {size.y} }};
                    break;
                }}
            }}
            done();";
        
        File.WriteAllText(Path.Combine(_tempPath, scriptName), jsScript);
        try
        {
            Task.Run(() => ExecuteKWinScript(scriptName, ScriptDeletionMode.DeleteOnFinishExecution).GetAwaiter().GetResult());
        }
        catch (Exception e)
        {
            UnityEngine.Debug.LogWarning("[KWinManager] SetWindowRect failed: " + e.Message);
        }
    }

    public Vector2Int GetWindowPosition()
    {
        RectInt rect = GetWindowGeometry(_unityUuid);
        return new Vector2Int(rect.x, rect.y);
    }

    public int GetWindowPid(IntPtr window)
    {
        var client = FindClient(window);
        return client?.Pid ?? -1;
    }

    public Vector2Int GetMousePosition()
    {
        return _mousePos;
    }

    public List<IntPtr> FindWindowsByPid(int targetPid)
    {
        var clients = _cachedClients;
        var result = new List<IntPtr>();
        for (int i = 0; i < clients.Count; i++)
        {
            if (clients[i].Pid == targetPid)
                result.Add(clients[i].Hwnd);
        }
        return result;
    }

    public List<IntPtr> GetAllWindows()
    {
        var clients = _cachedClients;
        var result = new List<IntPtr>(clients.Count);
        for (int i = 0; i < clients.Count; i++)
            result.Add(clients[i].Hwnd);
        return result;
    }

    public Vector2Int GetWindowSize(IntPtr window)
    {
        RectInt rect = GetWindowGeometry(GetUuidFromPtr(window));
        return new Vector2Int(rect.width, rect.height);
    }

    public bool GetWindowRect(IntPtr window, out RectInt rectInt)
    {
        rectInt = GetWindowGeometry(GetUuidFromPtr(window));
        return rectInt != RectInt.zero;
    }

    public Vector2Int GetTotalDisplaySize()
    {
        var screens = _cachedScreens;
        if (screens != null && screens.Count > 0)
        {
            int minX = screens[0].x, minY = screens[0].y;
            int maxX = screens[0].x + screens[0].width, maxY = screens[0].y + screens[0].height;
            for (int i = 1; i < screens.Count; i++)
            {
                minX = Mathf.Min(minX, screens[i].x);
                minY = Mathf.Min(minY, screens[i].y);
                maxX = Mathf.Max(maxX, screens[i].x + screens[i].width);
                maxY = Mathf.Max(maxY, screens[i].y + screens[i].height);
            }
            return new Vector2Int(maxX - minX, maxY - minY);
        }
        // Fall back to the engine-reported display size before the first screen record arrives.
        return new Vector2Int(UnityEngine.Display.main.systemWidth, UnityEngine.Display.main.systemHeight);
    }

    public Vector2Int PhysicalToLogicalSize(Vector2Int size)
    {
        float dpr = GetWindowDevicePixelRatio();
        if (dpr <= 0.01f) dpr = 1f;
        return new Vector2Int(
            Mathf.Max(1, Mathf.RoundToInt(size.x / dpr)),
            Mathf.Max(1, Mathf.RoundToInt(size.y / dpr)));
    }

    public bool TryGetScaleFactor(out float dpr)
    {
        var screens = _cachedScreens;
        var scales = _cachedScreenScales;
        if (screens.Count != scales.Count || screens.Count == 0)
        {
            dpr = 1f;
            return false;
        }

        RectInt self = GetWindowGeometry(_unityUuid);
        var center = new Vector2Int(self.x + self.width / 2, self.y + self.height / 2);
        for (int i = 0; i < screens.Count; i++)
        {
            if (screens[i].Contains(center))
            {
                dpr = scales[i];
                return true;
            }
        }
        dpr = scales[0];
        return true;
    }

    private float GetWindowDevicePixelRatio() => TryGetScaleFactor(out var dpr) ? dpr : 1f;
    
    public bool IsWindowVisible(IntPtr window)
    {
        var client = FindClient(window);
        return client != null && !client.Minimized && client.OnCurrentDesktop;
    }
    public bool IsWindowFullscreen(IntPtr window)
    {
        var client = FindClient(window);
        return client != null && client.FullScreen;
    }
    public bool IsWindowMaximized(IntPtr window)
    {
        var client = FindClient(window);
        return client != null && client.MaximizeMode == 3;
    }
    public List<IntPtr> GetClientStackingList() => GetAllWindows();
    public List<(IntPtr Id, RectInt Rect)> GetAllMonitors()
    {
        var screens = _cachedScreens;
        if (screens.Count == 0)
        {
            RefreshScreens();
            screens = _cachedScreens;
        }

        var monitors = new List<(IntPtr Id, RectInt Rect)>(screens.Count);
        for (int i = 0; i < screens.Count; i++)
            monitors.Add((new IntPtr(i + 1), screens[i]));
        return monitors;
    }
    public bool IsDesktop(IntPtr window) => FindClient(window)?.WindowType == 1;
    public bool IsDock(IntPtr window) => FindClient(window)?.WindowType == 2;
    public string GetClassName(IntPtr window)
    {
        var client = FindClient(window);
        return client != null && !string.IsNullOrEmpty(client.ResourceClass) ? client.ResourceClass : "KWinWindow";
    }
    public void SetTopmost(bool topmost) { _isTopmost = topmost; RecomputeKeepAbove(); }
    public void HideFromTaskbar(bool reallyHide)
    {
        _skipTaskbarDesired = reallyHide;
        _skipTaskbarDirty = true;
    }
    public void SetWindowBorderless(bool value)
    {
        _noBorderDesired = value;
        _noBorderDirty = true;
    }
    public void SetWindowType(WindowType type)
    {
        // ApplySettings() calls this on every settings toggle. Only act when the configured
        // type changes, so a manual tray border toggle is not undone by an unrelated toggle.
        if (_lastWindowType == type) return;
        _lastWindowType = type;
        SetWindowBorderless(type != WindowType.ShowBorder);
    }
    public void SetXUnityWindow(IntPtr unityWindow) { }
    public void SetSnapedWindow(IntPtr window) { _hasSnappedWindow = window != IntPtr.Zero; RecomputeKeepAbove(); }

    private void RecomputeKeepAbove()
    {
        bool desired = _isTopmost || _hasSnappedWindow;
        if (desired != _keepAboveDesired)
        {
            _keepAboveDesired = desired;
            _keepAboveDirty = true;
        }
    }

    private KWinClient FindClient(IntPtr window)
    {
        var clients = _cachedClients;
        for (int i = 0; i < clients.Count; i++)
        {
            if (clients[i].Hwnd == window)
                return clients[i];
        }
        return null;
    }

    private async Task ApplyKeepAboveAsync(bool keepAbove)
    {
        string scriptBaseName = "KWin_SetKeepAbove";
        string scriptName = scriptBaseName + ".js";
        string jsScript = _template.Replace("placeholder", scriptBaseName) + $@"
            for (let w of workspace.{(_kdeVersion.StartsWith("5") ? "clientList" : "windowList")}()) {{
                if (w.internalId.toString() == ""{_unityUuid}"") {{
                    w.keepAbove = {(keepAbove ? "true" : "false")};
                    break;
                }}
            }}
            done();";
        await File.WriteAllTextAsync(Path.Combine(_tempPath, scriptName), jsScript);
        await ExecuteKWinScript(scriptName, ScriptDeletionMode.DeleteOnFinishExecution);
    }

    private async Task ApplyWindowPropertyAsync(string scriptBaseName, string propertyName, bool value)
    {
        string scriptName = scriptBaseName + ".js";
        string jsScript = _template.Replace("placeholder", scriptBaseName) + $@"
            for (let w of workspace.{(_kdeVersion.StartsWith("5") ? "clientList" : "windowList")}()) {{
                if (w.internalId.toString() == ""{_unityUuid}"") {{
                    w.{propertyName} = {(value ? "true" : "false")};
                    break;
                }}
            }}
            done();";
        await File.WriteAllTextAsync(Path.Combine(_tempPath, scriptName), jsScript);
        await ExecuteKWinScript(scriptName, ScriptDeletionMode.DeleteOnFinishExecution);
    }

    private KWinUUID GetSelfWindowUuid()
    {
        if (_cachedClients.Count == 0)
            return string.Empty;
        var self = _cachedClients.Find(client => client.Pid == Process.GetCurrentProcess().Id);
        return self?.Uuid ?? string.Empty;
    }

    private async Task<List<string>> GetAllInOne()
    {
        if (!_dbusReady) return new List<string>();
        // The script embeds this process's DBus unique name, but a file from a previous run
        // can still be on disk. Use a per-process plugin name and always rewrite the file.
        string scriptBaseName = $"KWin_GetAll_{Process.GetCurrentProcess().Id}";
        string scriptName = scriptBaseName + ".js";
        string listExpr = _kdeVersion.StartsWith("5") ? "workspace.clientList()" : "workspace.windowList()";
        string onCurrentExpr = _kdeVersion.StartsWith("5")
            ? "(win.onAllDesktops || win.desktop === workspace.currentDesktop || (win.desktops && win.desktops.indexOf(workspace.currentDesktop) >= 0))"
            : "(win.onAllDesktops || (workspace.currentDesktop && win.desktops && win.desktops.some(function (d) { return d.id === workspace.currentDesktop.id; })))";
        string jsScript = _template.Replace("placeholder", scriptBaseName) + $@"
            let wins = workspace.stackingOrder;
            if (!wins) wins = {listExpr};
            for (let win of wins) {{
                let g = win.frameGeometry || {{ x: 0, y: 0, width: 0, height: 0 }};
                let onCur = {onCurrentExpr};
                send('W|' + win.internalId + '|' + win.pid + '|' + g.x + ',' + g.y + ',' + Math.round(g.width) + ',' + Math.round(g.height)
                    + '|' + win.windowType + '|' + (win.minimized ? 1 : 0) + '|' + win.maximizeMode + '|' + (win.fullScreen ? 1 : 0)
                    + '|' + (onCur ? 1 : 0) + '|' + (win.resourceClass || ''));
            }}
            if (workspace.screens) {{
                for (let screen of workspace.screens) {{
                send('Screen:' + Math.round(screen.geometry.x) + ',' + Math.round(screen.geometry.y) + ',' + Math.round(screen.geometry.width) + ',' + Math.round(screen.geometry.height) + ',' + (screen.devicePixelRatio || screen.scale || 1));
                }}
            }}
            send('Mouse:' + workspace.cursorPos.x + ',' + workspace.cursorPos.y);
            done();";

        await File.WriteAllTextAsync(Path.Combine(_tempPath, scriptName), jsScript);
        return await ExecuteKWinScript(scriptName, ScriptDeletionMode.DeleteOnApplicationQuit);
    }

    private void RefreshScreens()
    {
        if (!_dbusReady) return;
        try
        {
            int queryId = Interlocked.Increment(ref _screenQueryCounter);
            string scriptBaseName = $"KWin_GetScreens_{queryId}";
            string scriptName = scriptBaseName + ".js";
            string jsScript = _template.Replace("placeholder", scriptBaseName) + $@"
                if (workspace.screens) {{
                    for (let screen of workspace.screens) {{
                        send('Screen:' + Math.round(screen.geometry.x) + ',' + Math.round(screen.geometry.y) + ',' + Math.round(screen.geometry.width) + ',' + Math.round(screen.geometry.height) + ',' + (screen.devicePixelRatio || screen.scale || 1));
                    }}
                }}
                done();";

            File.WriteAllText(Path.Combine(_tempPath, scriptName), jsScript);
            var lines = Task.Run(() => ExecuteKWinScript(scriptName, ScriptDeletionMode.DeleteOnFinishExecution)).GetAwaiter().GetResult();
            var screens = new List<RectInt>();
            var scales = new List<float>();
            foreach (var line in lines)
            {
                if (!line.StartsWith("Screen:")) continue;
                var parts = line.Substring("Screen:".Length).Split(',');
                if (parts.Length >= 4 &&
                    int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var sx) &&
                    int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var sy) &&
                    int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var sw) &&
                    int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out var sh))
                {
                    screens.Add(new RectInt(sx, sy, sw, sh));
                    float dpr = 1f;
                    if (parts.Length >= 5 &&
                        float.TryParse(parts[4], NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedDpr) &&
                        parsedDpr > 0.01f)
                        dpr = parsedDpr;
                    scales.Add(dpr);
                }
            }
            if (screens.Count > 0)
            {
                _cachedScreens = screens;
                _cachedScreenScales = scales;
            }
        }
        catch (Exception e)
        {
            UnityEngine.Debug.LogWarning("[KWinManager] screen query failed: " + e.Message);
        }
    }

    public void SetWindowRect(RectInt rect)
    {
        if (!_initialized || !_dbusReady) return;

        string scriptBaseName = "KWin_SetWindowRect";
        string scriptName = scriptBaseName + ".js";
        string jsScript = _template.Replace("placeholder", scriptBaseName) + $@"
            for (let w of workspace.{(_kdeVersion.StartsWith("5") ? "clientList" : "windowList")}()) {{
                if (w.internalId.toString() == ""{_unityUuid}"") {{
                    w.frameGeometry = {{ x: {rect.x}, y: {rect.y}, width: {rect.width}, height: {rect.height} }};
                    break;
                }}
            }}
            done();";

        File.WriteAllText(Path.Combine(_tempPath, scriptName), jsScript);
        Task.Run(() => ExecuteKWinScript(scriptName, ScriptDeletionMode.DeleteOnFinishExecution).GetAwaiter().GetResult());
    }

    private RectInt GetWindowGeometry(string uuid)
    {
        if (!_initialized || string.IsNullOrEmpty(uuid)) return RectInt.zero;

        var clients = _cachedClients;
        for (int i = 0; i < clients.Count; i++)
        {
            if (clients[i].Uuid == uuid)
                return clients[i].Rect;
        }
    
        return RectInt.zero;
    }

    private async Task MoveWindow(Vector2Int pos)
    {
        if (!_initialized || _isProcessing) return;
        _isProcessing = true;
        try
        {
            string scriptName = $"KWin_MoveWin.js";
            string jsScript = _template.Replace("placeholder", "KWin_MoveWin") + $@"
            for (let w of workspace.{(_kdeVersion.StartsWith("5") ? "clientList" : "windowList")}()) {{
                if (w.internalId.toString() == ""{_unityUuid}"") {{
                    w.frameGeometry = {{ x: {pos.x}, y: {pos.y}, width: w.frameGeometry.width, height: w.frameGeometry.height }};
                    break;
                }}
            }}
            done();";

            await File.WriteAllTextAsync(Path.Combine(_tempPath, scriptName), jsScript);
            await ExecuteKWinScript(scriptName, ScriptDeletionMode.DeleteOnFinishExecution);
        }
        finally
        {
            // Must always be released: a single timeout/exception otherwise disables dragging
            // for the rest of the session (MoveWindow early-returns while this is set).
            _isProcessing = false;
        }
    }
    
    private async Task<List<string>> ExecuteKWinScript(string scriptFileName, ScriptDeletionMode deletionMode)
    {
        if (!_dbusReady) return new List<string>();
        
        string callbackId = Path.GetFileNameWithoutExtension(scriptFileName);
        var tcs = new TaskCompletionSource<List<string>>();
        _callbackHandler.PrepareId(callbackId, tcs);
        
        string scriptPath = Path.Combine(_tempPath, scriptFileName);
        
        int scriptId = await _scripting.loadScriptAsync(scriptPath, Path.GetFileNameWithoutExtension(scriptFileName));

        if (scriptId == -1)
        {
            throw new Exception($"Script {scriptFileName} failed to load.");
        }
        
        var instance = _kdeVersion.StartsWith("5")
            ? _connection.CreateProxy<IScriptInstance>("org.kde.KWin", $"/{scriptId}") 
            : _connection.CreateProxy<IScriptInstance>("org.kde.KWin", $"/Scripting/Script{scriptId}");

        try
        {
            await instance.runAsync();
            using (var timeoutCts = new CancellationTokenSource())
            {
                var timeout = Task.Delay(2000, timeoutCts.Token);
                var completedTask = await Task.WhenAny(tcs.Task, timeout);
                if (completedTask != tcs.Task)
                    throw new TimeoutException($"Script {scriptFileName} timed out.");
                timeoutCts.Cancel();
                return await tcs.Task;
            }
        }
        finally
        {
            _callbackHandler.RemoveId(callbackId);
            await _scripting.unloadScriptAsync(Path.GetFileNameWithoutExtension(scriptFileName));
            if (deletionMode == ScriptDeletionMode.DeleteOnFinishExecution && File.Exists(scriptPath)) File.Delete(scriptPath);
            if (deletionMode == ScriptDeletionMode.DeleteOnApplicationQuit && !_pendingDeletions.Contains(scriptPath)) _pendingDeletions.Add(scriptPath);
        }
    }

    private readonly ConcurrentBag<string> _pendingDeletions = new();

    public void Dispose()
    {
        _dbusReady = false;
        _CancellationTokenSource.Cancel();

        // Stop the persistent live script so it does not keep a QTimer running in KWin after
        // the app has exited. This is one quick DBus call; wait briefly so cleanup completes.
        if (_liveStarted && _scripting != null && !string.IsNullOrEmpty(_liveScriptName))
        {
            try
            {
                var unload = _scripting.unloadScriptAsync(_liveScriptName);
                unload.Wait(300);
                if (unload.IsCompleted && !unload.IsFaulted)
                {
                    string path = Path.Combine(_tempPath, _liveScriptName + ".js");
                    if (File.Exists(path)) File.Delete(path);
                }
            }
            catch (Exception) { }
            _liveStarted = false;
        }

        // Don't block the main thread waiting for the polling loop or KWin script unloads on
        // quit: that added up to ~2 seconds to closing. Leftover scripts and their .js files
        // are cleaned by SetupDBus on the next start (and the DBus connection is going away).
        // Keep the temp script files so the next start can discover their plugin names.

        try
        {
            if (_callbackHandler != null) _connection?.UnregisterObject(_callbackHandler);
        }
        catch (Exception e)
        {
            UnityEngine.Debug.LogWarning("[KWinManager] failed to unregister callback: " + e.Message);
        }
    }
}
