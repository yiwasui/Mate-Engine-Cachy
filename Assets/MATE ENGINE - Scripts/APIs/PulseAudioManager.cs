#pragma warning disable CS0168

using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using AOT;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace PulseAudio
{
    public class AudioProgram
    {
        public string Name { get; set; }
        public uint NodeId { get; set; }
        public string ProcessName { get; set; }
        public int ProcessId { get; set; }
        public bool IsMuted { get; set; }
        public bool IsCorked { get; set; }
        public string MediaClass { get; set; }
        public double Volume { get; set; }
        public string CommandName { get; set; }
        public string[] CmdLineArgs { get; set; }
        public string Comm { get; set; }
        public string[] AncestorNames { get; set; }
    }

    /// <summary>
    /// PulseAudio / PipeWire-Pulse bridge for the "dance to music" feature.
    ///
    /// All libpulse context and stream calls are executed on one dedicated
    /// mainloop thread (public methods enqueue work for that thread). Unity
    /// coroutines only ever read a lock protected snapshot, which keeps the
    /// non-thread-safe libpulse API away from the Unity main thread.
    ///
    /// Every audio stream that is not the pet itself (or a desktop sound
    /// server client) is monitored with a real-time monitor stream; the peak
    /// level is smoothed and exposed through <see cref="IsAnyAppAudioActive"/>.
    /// </summary>
    public class PulseAudioManager : MonoBehaviour
    {
        public static PulseAudioManager Instance;

        #region API

        private const string LibraryName = "libpulse.so.0";

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr pa_mainloop_new();

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        private static extern void pa_mainloop_free(IntPtr mainloop);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr pa_mainloop_get_api(IntPtr mainloop);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        private static extern int pa_mainloop_iterate(IntPtr mainloop, int blocking, out int retval);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        private static extern void pa_mainloop_prepare(IntPtr mainloop, int timeout);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        private static extern void pa_mainloop_poll(IntPtr mainloop);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        private static extern int pa_mainloop_dispatch(IntPtr mainloop);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        private static extern void pa_mainloop_wakeup(IntPtr mainloop);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr pa_context_new(IntPtr mainloopAPI, [MarshalAs(UnmanagedType.LPStr)] string name);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        private static extern void pa_context_unref(IntPtr context);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        private static extern int pa_context_connect(IntPtr context, [MarshalAs(UnmanagedType.LPStr)] string server, int flags, IntPtr api);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        private static extern void pa_context_disconnect(IntPtr context);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        private static extern uint pa_context_get_state(IntPtr context);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        private static extern void pa_context_set_state_callback(IntPtr context, PaContextNotifyCbT cb, IntPtr userdata);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr pa_context_get_sink_input_info_list(IntPtr context, PaSinkInputInfoCbT cb, IntPtr userdata);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr pa_proplist_gets(IntPtr proplist, [MarshalAs(UnmanagedType.LPStr)] string key);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        private static extern void pa_operation_unref(IntPtr operation);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr pa_stream_new(IntPtr context, [MarshalAs(UnmanagedType.LPStr)] string name, ref PaSampleSpec ss, IntPtr map);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        private static extern int pa_stream_connect_record(IntPtr s, [MarshalAs(UnmanagedType.LPStr)] string dev, ref PaBufferAttr attr, int flags);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        private static extern void pa_stream_set_read_callback(IntPtr s, PaStreamRequestCbT cb, IntPtr userdata);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        private static extern int pa_stream_peek(IntPtr s, out IntPtr data, out UIntPtr nbytes);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        private static extern int pa_stream_drop(IntPtr s);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        private static extern void pa_stream_disconnect(IntPtr s);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        private static extern void pa_stream_unref(IntPtr s);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr pa_context_subscribe(IntPtr context, PaSubscriptionMask mask, PaContextSuccessCbT cb, IntPtr userdata);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        private static extern void pa_context_set_subscribe_callback(IntPtr context, PaSubscribeCbT cb, IntPtr userdata);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        private static extern int pa_stream_set_monitor_stream(IntPtr s, uint idx);

        private enum PaSubscriptionMask { SinkInput = 0x0004 }

        private enum PaSubscriptionEventType
        {
            TypeMask = 0x0030,
            FacilityMask = 0x000F,
            New = 0x0000,
            Change = 0x0010,
            Remove = 0x0020
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void PaContextSuccessCbT(IntPtr c, int success, IntPtr userdata);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void PaSubscribeCbT(IntPtr c, int t, uint index, IntPtr userdata);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void PaContextNotifyCbT(IntPtr c, IntPtr userdata);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void PaStreamRequestCbT(IntPtr s, UIntPtr nbytes, IntPtr userdata);

        private const int PA_STREAM_DONT_MOVE = 0x0200;
        private const int PA_STREAM_ADJUST_LATENCY = 0x2000;

        private enum PaContextState
        {
            Unconnected = 0,
            Connecting = 1,
            Authorizing = 2,
            SettingName = 3,
            Ready = 4,
            Failed = 5,
            Terminated = 6
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void PaSinkInputInfoCbT(IntPtr context, IntPtr info, int eol, IntPtr userdata);

        private const int PaChannelsMax = 32;

        [StructLayout(LayoutKind.Sequential)]
        private struct PaSampleSpec
        {
            public int format; // pa_sample_format_t
            public uint rate;
            public byte channels;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PaBufferAttr
        {
            public uint maxlength;
            public uint tlength;
            public uint prebuf;
            public uint minreq;
            public uint fragsize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PaChannelMap
        {
            public byte channels;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = PaChannelsMax)]
            public int[] map; // pa_channel_position_t
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PaCVolume
        {
            public byte channels;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = PaChannelsMax)]
            public uint[] values; // pa_volume_t
        }

        // Layout verified against pulse/volume.h and libpulse 17 (sizeof 376).
        [StructLayout(LayoutKind.Sequential)]
        private struct PaSinkInputInfo
        {
            public uint index;
            public IntPtr name;
            public uint owner_module;
            public uint client;
            public uint sink;
            public PaSampleSpec sample_spec;
            public PaChannelMap channel_map;
            public PaCVolume volume;
            public ulong buffer_usec;
            public ulong sink_usec;
            public IntPtr resample_method;
            public IntPtr driver;
            public int mute;
            public IntPtr proplist;
            public int corked;
            public int has_volume;
            public int volume_writable;
            public IntPtr format;
        }

        #endregion

        // Only the peak level matters for dance reactions: 8 kHz mono keeps the same 10 ms
        // callback cadence with 12x less data copied and scanned.
        private const int MonitorRate = 8000;
        private const int MonitorChannels = 1;
        private const uint MonitorFragSize = 320; // 80 mono float frames (~10 ms)
        private const float LevelTau = 0.25f;      // smoothing time constant in seconds
        private const float ScanThrottle = 0.08f;  // minimum seconds between two enumerations
        private const float RescanInterval = 3f;   // fallback rescan in case an event was missed

        private readonly object _programsLock = new object();
        private List<AudioProgram> _programs = new List<AudioProgram>();
        private readonly Dictionary<uint, float> _levels = new Dictionary<uint, float>();
        // Kept for backward compatibility; read via TryGetPeak when possible.
        [NonSerialized]
        public Dictionary<uint, float> ProgramPeaks = new();

        private IntPtr _mainloop;
        private IntPtr _context;
        private volatile bool _initialized;
        private volatile bool _contextReady;
        private volatile bool _failed;
        private volatile bool _running;

        [HideInInspector] public bool allSet;
        [HideInInspector] public bool callbackRunning;

        private readonly ConcurrentQueue<Action> _commands = new ConcurrentQueue<Action>();

        private PaSinkInputInfoCbT _cachedSinkInputCb;
        private PaSubscribeCbT _cachedSubscriptionCb;
        private PaContextNotifyCbT _cachedStateCb;
        private PaContextSuccessCbT _successDelegate;
        private PaStreamRequestCbT _cachedReadCb;

        private Thread _mainloopThread;
        private int _pulseThreadId;

        // ---- the fields below are only touched on the pulse mainloop thread ----
        private readonly Dictionary<uint, IntPtr> _monitors = new Dictionary<uint, IntPtr>();
        private IntPtr _scanOp;
        private bool _scanEol;
        private volatile bool _scanInProgress;
        private volatile bool _scanRequested;
        private float _lastScanTime = -100f;
        private List<AudioProgram> _scanPrograms = new List<AudioProgram>();
        private float[] _sampleBuffer = new float[2048];
        private readonly Stopwatch _pulseClock = new Stopwatch();

        private readonly HashSet<string> _selfPrefixes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly string[] SystemAppNames =
        {
            "kwin", "ksmserver", "kded", "kded6", "kglobalaccel", "kactivitymanagerd", "kaccess",
            "klipper", "kwalletd", "powerdevil", "polkit", "plasmashell", "plasma", "systemd",
            "pipewire", "wireplumber", "pulseaudio", "xdg-desktop-portal", "at-spi",
            "gnome-shell", "mutter", "libcanberra"
        };

        public bool IsReady => _contextReady;
        public bool IsFailed => _failed || _initialized == false;

        private void OnEnable()
        {
            Instance = this;
            _pulseClock.Start();
            Init();
        }

        public void Init()
        {
            if (_initialized) return;

            try
            {
                CollectSelfNames();

                _cachedSinkInputCb = OnSinkInputInfo;
                _cachedSubscriptionCb = OnSubscriptionEvent;
                _cachedStateCb = OnContextState;
                _cachedReadCb = OnStreamRead;
                _successDelegate = SubscribeSuccessCb;

                _mainloop = pa_mainloop_new();
                if (_mainloop == IntPtr.Zero)
                {
                    Fail("Failed to create PulseAudio mainloop");
                    return;
                }

                IntPtr api = pa_mainloop_get_api(_mainloop);
                _context = pa_context_new(api, "MateEngine PulseAudio Wrapper");
                if (_context == IntPtr.Zero)
                {
                    Fail("Failed to create PulseAudio context");
                    return;
                }

                pa_context_set_state_callback(_context, _cachedStateCb, IntPtr.Zero);
                if (pa_context_connect(_context, null, 0, IntPtr.Zero) < 0)
                {
                    Fail("Failed to connect PulseAudio context");
                    return;
                }

                Log("PulseAudio mainloop initialized. Connecting...");
                _running = true;
                _mainloopThread = new Thread(MainloopThread)
                {
                    Name = "PaManThread",
                    IsBackground = true,
                };
                _mainloopThread.Start();
                _initialized = true;
            }
            catch (Exception ex)
            {
                Fail(ex.Message);
            }
        }

        private void Fail(string message)
        {
            ShowError(message);
            _failed = true;
            _contextReady = false;
            allSet = false;
            _initialized = false;
            try
            {
                if (_context != IntPtr.Zero)
                {
                    pa_context_disconnect(_context);
                    pa_context_unref(_context);
                    _context = IntPtr.Zero;
                }
                if (_mainloop != IntPtr.Zero)
                {
                    pa_mainloop_free(_mainloop);
                    _mainloop = IntPtr.Zero;
                }
            }
            catch { }
        }

        private void CollectSelfNames()
        {
            _selfPrefixes.Clear();
            try
            {
                string exe = Environment.GetCommandLineArgs().Length > 0 ? Environment.GetCommandLineArgs()[0] : "";
                AddSelfPrefix(Path.GetFileName(exe));
                AddSelfPrefix(Path.GetFileNameWithoutExtension(exe));
                AddSelfPrefix(Process.GetCurrentProcess().ProcessName);
            }
            catch { }
            AddSelfPrefix("MateEngineX");
            _selfPrefixes.Add("FMOD Ex App");
        }

        private void AddSelfPrefix(string value)
        {
            if (string.IsNullOrEmpty(value)) return;
            if (value.Length > 3) _selfPrefixes.Add(value);
        }

        #region Public API (safe to call from the Unity main thread)

        /// <summary>
        /// Returns a snapshot of all audio streams that are not the pet itself
        /// or part of the desktop sound server. Includes paused/corked streams so
        /// the settings UI can list apps that are not currently playing.
        /// The callback is always invoked on the Unity main thread.
        /// </summary>
        public void GetPlayingAudioPrograms(Action<List<AudioProgram>> onComplete)
        {
            if (!_contextReady)
            {
                onComplete?.Invoke(new List<AudioProgram>());
                return;
            }

            _scanRequested = true;
            if (isActiveAndEnabled)
                StartCoroutine(WaitForScanAndReply(onComplete));
            else
                onComplete?.Invoke(GetProgramsSnapshot());
        }

        private IEnumerator WaitForScanAndReply(Action<List<AudioProgram>> onComplete)
        {
            callbackRunning = true;
            yield return null;
            float deadline = Time.realtimeSinceStartup + 2f;
            while ((_scanRequested || _scanInProgress) && Time.realtimeSinceStartup < deadline)
                yield return null;
            callbackRunning = false;
            onComplete?.Invoke(GetProgramsSnapshot());
        }

        public List<AudioProgram> GetProgramsSnapshot()
        {
            lock (_programsLock)
            {
                return new List<AudioProgram>(_programs);
            }
        }

        public bool TryGetPeak(uint nodeId, out float level)
        {
            lock (_programsLock)
            {
                return _levels.TryGetValue(nodeId, out level);
            }
        }

        /// <summary>
        /// True when any tracked audio program has audible output right now.
        /// onlyAllowedApps=false ignores the whitelist (all apps trigger). When true,
        /// only programs matching the whitelist entries trigger; an empty list matches
        /// nothing (so "whitelist with nothing selected" does not silently mean "all").
        /// Whitelist entries may be desktop IDs from InstalledAppCatalog or legacy
        /// binary/application-name strings.
        /// </summary>
        public bool IsAnyAppAudioActive(List<string> allowedApps, bool onlyAllowedApps, float threshold)
        {
            if (!_contextReady) return false;

            HashSet<string> allowedTokens = null;
            List<string> installDirs = null;
            if (onlyAllowedApps)
            {
                installDirs = new List<string>();
                allowedTokens = InstalledAppCatalog.BuildWhitelistTokens(allowedApps, installDirs);
                if (allowedTokens.Count == 0 && installDirs.Count == 0) return false;
            }

            lock (_programsLock)
            {
                for (int i = 0; i < _programs.Count; i++)
                {
                    AudioProgram p = _programs[i];
                    if (p.IsMuted || p.IsCorked) continue;
                    if (!_levels.TryGetValue(p.NodeId, out float level) || level <= threshold) continue;
                    if (!onlyAllowedApps) return true;
                    if (MatchesAllowed(p, allowedTokens, installDirs)) return true;
                }
            }
            return false;
        }

        // Backwards-compatible overload: old callers treated an empty list as "all apps".
        public bool IsAnyAppAudioActive(List<string> allowedApps, float threshold)
        {
            return IsAnyAppAudioActive(allowedApps, allowedApps != null && allowedApps.Count > 0, threshold);
        }

        private static bool MatchesAllowed(AudioProgram program, HashSet<string> allowedTokens, List<string> installDirs)
        {
            if (program == null) return false;
            var programTokens = new HashSet<string>(StringComparer.Ordinal);
            InstalledAppCatalog.AddToken(programTokens, program.Name);
            InstalledAppCatalog.AddToken(programTokens, program.ProcessName);
            InstalledAppCatalog.AddToken(programTokens, program.CommandName);
            InstalledAppCatalog.AddToken(programTokens, program.Comm);
            if (program.AncestorNames != null)
            {
                for (int i = 0; i < program.AncestorNames.Length; i++)
                    InstalledAppCatalog.AddToken(programTokens, program.AncestorNames[i]);
            }
            string exePath = null;
            if (program.CmdLineArgs != null && program.CmdLineArgs.Length > 0)
            {
                string argv0 = program.CmdLineArgs[0];
                if (!string.IsNullOrEmpty(argv0))
                {
                    if (argv0.StartsWith("/", StringComparison.Ordinal)) exePath = argv0;
                    InstalledAppCatalog.AddToken(programTokens, BaseNameOf(argv0));
                }
                for (int i = 1; i < program.CmdLineArgs.Length && i < 16; i++)
                {
                    string arg = program.CmdLineArgs[i];
                    if (string.IsNullOrEmpty(arg) || arg[0] != '/') continue;
                    InstalledAppCatalog.AddToken(programTokens, BaseNameOf(arg));
                    if (installDirs != null && installDirs.Count > 0)
                    {
                        for (int d = 0; d < installDirs.Count; d++)
                            if (InstalledAppCatalog.IsUnder(arg, installDirs[d])) return true;
                    }
                }
            }
            if (allowedTokens != null)
            {
                foreach (string t in programTokens)
                    if (allowedTokens.Contains(t)) return true;
            }
            if (!string.IsNullOrEmpty(exePath) && installDirs != null)
            {
                for (int d = 0; d < installDirs.Count; d++)
                    if (InstalledAppCatalog.IsUnder(exePath, installDirs[d])) return true;
            }
            return false;
        }

        private static string BaseNameOf(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            int slash = path.LastIndexOf('/');
            return slash >= 0 ? path.Substring(slash + 1) : path;
        }

        public void StartMonitoringStream(uint sinkInputIndex)
        {
            if (!_contextReady) return;
            EnqueueCommand(() => StartMonitoringOnPulseThread(sinkInputIndex));
        }

        #endregion

        private void EnqueueCommand(Action action)
        {
            _commands.Enqueue(action);
            IntPtr loop = _mainloop;
            if (loop != IntPtr.Zero)
            {
                try { pa_mainloop_wakeup(loop); } catch { }
            }
        }

        private void DrainCommands()
        {
            while (_commands.TryDequeue(out Action action))
            {
                try { action(); }
                catch (Exception ex) { ShowError($"Command failed: {ex.Message}"); }
            }
        }

        #region PulseAudio mainloop thread

        private void MainloopThread()
        {
            _pulseThreadId = Thread.CurrentThread.ManagedThreadId;
            try
            {
                while (_running)
                {
                    try
                    {
                        DrainCommands();

                        if (_failed || !_running) break;

                        if (_contextReady)
                        {
                            if (_scanOp != IntPtr.Zero && _scanEol)
                                FinishScan();

                            if (_scanRequested && !_scanInProgress)
                                StartScan();
                            else if (!_scanInProgress &&
                                     (float)_pulseClock.Elapsed.TotalSeconds - _lastScanTime > RescanInterval)
                                _scanRequested = true;
                        }

                        // Block until PulseAudio has an event or one of our commands arrives.
                        // A short timeout keeps the 3 s rescan fallback and context setup alive
                        // without burning 333 wakeups per second while idle.
                        int timeoutMs = 250;
                        if (!_commands.IsEmpty) timeoutMs = 0;
                        else if (_scanRequested && !_scanInProgress) timeoutMs = 10;
                        pa_mainloop_prepare(_mainloop, timeoutMs);
                        pa_mainloop_poll(_mainloop);
                        pa_mainloop_dispatch(_mainloop);
                    }
                    catch (Exception ex)
                    {
                        ShowError($"Mainloop iteration failed: {ex.Message}");
                        Thread.Sleep(20);
                    }
                }
            }
            finally
            {
                CleanupOnPulseThread();
            }
        }

        private void CleanupOnPulseThread()
        {
            try
            {
                if (_scanOp != IntPtr.Zero)
                {
                    if (_scanEol) pa_operation_unref(_scanOp);
                    _scanOp = IntPtr.Zero;
                }
                foreach (uint id in _monitors.Keys.ToList())
                {
                    if (_monitors.TryGetValue(id, out IntPtr stream))
                    {
                        pa_stream_disconnect(stream);
                        pa_stream_unref(stream);
                    }
                }
                _monitors.Clear();
                lock (_programsLock)
                {
                    _levels.Clear();
                    ProgramPeaks.Clear();
                    _programs = new List<AudioProgram>();
                }
                if (_context != IntPtr.Zero)
                {
                    pa_context_disconnect(_context);
                    pa_context_unref(_context);
                    _context = IntPtr.Zero;
                }
                if (_mainloop != IntPtr.Zero)
                {
                    pa_mainloop_free(_mainloop);
                    _mainloop = IntPtr.Zero;
                }
            }
            catch (Exception ex)
            {
                ShowError($"Cleanup failed: {ex.Message}");
            }
            _contextReady = false;
            allSet = false;
            _scanInProgress = false;
        }

        private void OnContextState(IntPtr c, IntPtr userdata)
        {
            PaContextState state = (PaContextState)pa_context_get_state(c);
            if (state == PaContextState.Ready)
            {
                _contextReady = true;
                pa_context_set_subscribe_callback(c, _cachedSubscriptionCb, IntPtr.Zero);
                IntPtr op = pa_context_subscribe(c, PaSubscriptionMask.SinkInput, _successDelegate, IntPtr.Zero);
                if (op != IntPtr.Zero) pa_operation_unref(op);
                allSet = true;
                _scanRequested = true;
                Log("PulseAudio context ready. Event subscribed.");
            }
            else if (state == PaContextState.Failed || state == PaContextState.Terminated)
            {
                _contextReady = false;
                _failed = true;
                allSet = false;
                ShowError("PulseAudio connection failed or was terminated");
            }
        }

        private void SubscribeSuccessCb(IntPtr context, int success, IntPtr userdata)
        {
            if (success == 0) ShowError("Failed to subscribe to events");
        }

        private void OnSubscriptionEvent(IntPtr c, int t, uint index, IntPtr userdata)
        {
            int type = t & (int)PaSubscriptionEventType.TypeMask;
            if (type == (int)PaSubscriptionEventType.Remove)
            {
                EnqueueCommand(() => StopMonitoringOnPulseThread(index));
            }
            // New / Change / Remove all invalidate the cached program list.
            _scanRequested = true;
        }

        private void StartScan()
        {
            if (!_contextReady || _context == IntPtr.Zero) return;
            float now = (float)_pulseClock.Elapsed.TotalSeconds;
            if (now - _lastScanTime < ScanThrottle)
            {
                return;
            }

            _lastScanTime = now;
            _scanRequested = false;
            _scanEol = false;
            _scanPrograms = new List<AudioProgram>();
            _scanInProgress = true;

            IntPtr op = pa_context_get_sink_input_info_list(_context, _cachedSinkInputCb, IntPtr.Zero);
            if (op == IntPtr.Zero)
            {
                _scanInProgress = false;
                return;
            }
            if (_scanEol)
            {
                // Completed synchronously (should not happen in practice).
                pa_operation_unref(op);
            }
            else
            {
                _scanOp = op;
            }
        }

        private void FinishScan()
        {
            _scanEol = false;
            if (_scanOp != IntPtr.Zero)
            {
                pa_operation_unref(_scanOp);
                _scanOp = IntPtr.Zero;
            }

            List<AudioProgram> scanned = _scanPrograms;
            _scanPrograms = new List<AudioProgram>();
            _scanInProgress = false;

            HashSet<uint> alive = new HashSet<uint>();
            for (int i = 0; i < scanned.Count; i++) alive.Add(scanned[i].NodeId);

            List<uint> toStop = null;
            lock (_programsLock)
            {
                foreach (uint id in _monitors.Keys)
                {
                    if (!alive.Contains(id)) (toStop ??= new List<uint>()).Add(id);
                }
                _programs = scanned;
            }

            if (toStop != null)
            {
                for (int i = 0; i < toStop.Count; i++) StopMonitoringOnPulseThread(toStop[i]);
            }

            for (int i = 0; i < scanned.Count; i++)
                StartMonitoringOnPulseThread(scanned[i].NodeId);
        }

        [MonoPInvokeCallback(typeof(PaSinkInputInfoCbT))]
        private void OnSinkInputInfo(IntPtr context, IntPtr info, int eol, IntPtr userdata)
        {
            if (eol != 0)
            {
                _scanEol = true;
                return;
            }
            if (info == IntPtr.Zero) return;

            try
            {
                PaSinkInputInfo sinkInput = Marshal.PtrToStructure<PaSinkInputInfo>(info);
                AudioProgram program = ParseSinkInputProperties(sinkInput);
                if (ShouldTrack(program))
                    _scanPrograms.Add(program);
            }
            catch (Exception ex)
            {
                ShowError($"Error in sink input callback: {ex.Message}");
            }
        }

        private bool ShouldTrack(AudioProgram program)
        {
            if (program == null) return false;
            if (!IsAudioRelatedNode(program.MediaClass)) return false;
            // Muted/corked streams cannot trigger dancing; skip their monitor streams.
            // A subscription event on uncork/play triggers a rescan and starts them again.
            if (program.IsMuted || program.IsCorked) return false;

            string name = program.Name ?? "";
            string binary = program.ProcessName ?? "";

            foreach (string prefix in _selfPrefixes)
            {
                if (name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
                    binary.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            for (int i = 0; i < SystemAppNames.Length; i++)
            {
                string sys = SystemAppNames[i];
                if (name.Equals(sys, StringComparison.OrdinalIgnoreCase) ||
                    binary.Equals(sys, StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith(sys + ".", StringComparison.OrdinalIgnoreCase) ||
                    binary.StartsWith(sys + ".", StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            return true;
        }

        private AudioProgram ParseSinkInputProperties(PaSinkInputInfo sinkInput)
        {
            var volumes = new List<double>();
            int channelCount = Math.Min((int)sinkInput.volume.channels, PaChannelsMax);
            for (int i = 0; i < channelCount && sinkInput.volume.values != null && i < sinkInput.volume.values.Length; i++)
                volumes.Add(sinkInput.volume.values[i] / 65536.0);

            var audioProgram = new AudioProgram
            {
                NodeId = sinkInput.index,
                IsMuted = sinkInput.mute != 0,
                IsCorked = sinkInput.corked != 0,
                Name = $"SinkInput {sinkInput.index}",
                ProcessName = "",
                ProcessId = 0,
                MediaClass = "Stream/Output/Audio",
                Volume = volumes.Count > 0 ? volumes.Average() : 0.0,
            };

            if (sinkInput.proplist == IntPtr.Zero)
                return audioProgram;

            try
            {
                Dictionary<string, string> props = ParsePaProplist(sinkInput.proplist);
                if (props.TryGetValue("media.class", out string mediaClass))
                    audioProgram.MediaClass = mediaClass;
                else
                    audioProgram.MediaClass = "Stream/SinkInput";

                if (props.TryGetValue("application.name", out string appName) && !string.IsNullOrEmpty(appName))
                    audioProgram.Name = appName;
                else if (sinkInput.name != IntPtr.Zero)
                    audioProgram.Name = Marshal.PtrToStringAnsi(sinkInput.name) ?? audioProgram.Name;
                else if (props.TryGetValue("media.name", out string mediaName) && !string.IsNullOrEmpty(mediaName))
                    audioProgram.Name = mediaName;

                if (props.TryGetValue("application.process.binary", out string binary) && !string.IsNullOrEmpty(binary))
                    audioProgram.ProcessName = binary;

                if (props.TryGetValue("application.process.id", out string pidText) && int.TryParse(pidText, out int processId))
                    audioProgram.ProcessId = processId;

                FillProcIdentity(audioProgram);
                return audioProgram;
            }
            catch (Exception ex)
            {
                ShowError($"Error parsing sink input properties: {ex.Message}");
                return audioProgram;
            }
        }

        /// <summary>
        /// Read the shell/desktop process identity from /proc for whitelist matching. All reads
        /// are best-effort; sandboxed or unreadable processes simply keep the PulseAudio props.
        /// Runs on the PulseAudio mainloop thread when a stream first appears.
        /// </summary>
        private static void FillProcIdentity(AudioProgram program)
        {
            if (program == null || program.ProcessId <= 1) return;
            try
            {
                string dir = "/proc/" + program.ProcessId;
                string cmdline = File.ReadAllText(Path.Combine(dir, "cmdline"));
                if (!string.IsNullOrEmpty(cmdline))
                {
                    string[] parts = cmdline.Split('\0');
                    var args = new List<string>();
                    for (int i = 0; i < parts.Length && args.Count < 16; i++)
                    {
                        if (!string.IsNullOrEmpty(parts[i])) args.Add(parts[i]);
                    }
                    if (args.Count > 0)
                    {
                        program.CommandName = BaseNameOf(args[0]);
                        program.CmdLineArgs = args.ToArray();
                    }
                }
                string commPath = Path.Combine(dir, "comm");
                if (File.Exists(commPath)) program.Comm = File.ReadAllText(commPath).Trim();

                var ancestors = new List<string>();
                int pid = program.ProcessId;
                for (int depth = 0; depth < 4 && pid > 1; depth++)
                {
                    string statPath = "/proc/" + pid + "/stat";
                    if (!File.Exists(statPath)) break;
                    string stat = File.ReadAllText(statPath);
                    int close = stat.LastIndexOf(')');
                    if (close < 0 || close + 2 >= stat.Length) break;
                    string[] fields = stat.Substring(close + 2).Split(' ');
                    if (fields.Length < 2 || !int.TryParse(fields[1], out int ppid) || ppid <= 1) break;
                    try
                    {
                        string pc = Path.Combine("/proc", ppid.ToString(), "comm");
                        if (File.Exists(pc))
                        {
                            string name = File.ReadAllText(pc).Trim();
                            if (!string.IsNullOrEmpty(name)) ancestors.Add(name);
                        }
                        // Ancestor argv[0] catches wrappers whose comm is a launcher (bwrap, sh).
                        string pcl = File.ReadAllText(Path.Combine("/proc", ppid.ToString(), "cmdline"));
                        int nul = pcl.IndexOf('\0');
                        string arg0 = nul >= 0 ? pcl.Substring(0, nul) : pcl;
                        if (!string.IsNullOrEmpty(arg0)) ancestors.Add(BaseNameOf(arg0));
                    }
                    catch { }
                    pid = ppid;
                }
                if (ancestors.Count > 0) program.AncestorNames = ancestors.ToArray();
            }
            catch { }
        }

        private bool IsAudioRelatedNode(string mediaClass)
        {
            if (string.IsNullOrEmpty(mediaClass)) return false;
            return mediaClass.Contains("Audio") || mediaClass.Contains("Stream") || mediaClass.Contains("Output");
        }

        private Dictionary<string, string> ParsePaProplist(IntPtr proplist)
        {
            var result = new Dictionary<string, string>();
            if (proplist == IntPtr.Zero) return result;

            string[] keys =
            {
                "application.name",
                "application.process.binary",
                "application.process.id",
                "media.name",
                "media.title",
                "media.artist",
                "media.class"
            };
            foreach (string key in keys)
            {
                IntPtr valuePtr = pa_proplist_gets(proplist, key);
                if (valuePtr != IntPtr.Zero)
                {
                    string value = Marshal.PtrToStringAnsi(valuePtr);
                    if (!string.IsNullOrEmpty(value)) result[key] = value;
                }
            }
            return result;
        }

        private bool IsOnPulseThread => Thread.CurrentThread.ManagedThreadId == _pulseThreadId;

        private void StartMonitoringOnPulseThread(uint sinkInputIndex)
        {
            if (!_contextReady || _context == IntPtr.Zero) return;
            if (_monitors.ContainsKey(sinkInputIndex)) return;

            var ss = new PaSampleSpec
            {
                format = 5, // PA_SAMPLE_FLOAT32LE
                rate = MonitorRate,
                channels = MonitorChannels
            };

            IntPtr stream = pa_stream_new(_context, "MateEngineAudioMonitor", ref ss, IntPtr.Zero);
            if (stream == IntPtr.Zero)
            {
                ShowError("Failed to create an audio monitor stream.");
                return;
            }

            pa_stream_set_monitor_stream(stream, sinkInputIndex);
            pa_stream_set_read_callback(stream, _cachedReadCb, (IntPtr)sinkInputIndex);

            var attr = new PaBufferAttr
            {
                maxlength = uint.MaxValue,
                tlength = uint.MaxValue,
                prebuf = uint.MaxValue,
                minreq = uint.MaxValue,
                fragsize = MonitorFragSize
            };

            int connectRet = pa_stream_connect_record(stream, null, ref attr, PA_STREAM_DONT_MOVE | PA_STREAM_ADJUST_LATENCY);
            if (connectRet < 0)
            {
                ShowError($"Failed to connect audio monitor stream for node {sinkInputIndex}");
                pa_stream_unref(stream);
                return;
            }

            _monitors[sinkInputIndex] = stream;
            lock (_programsLock)
            {
                if (!_levels.ContainsKey(sinkInputIndex)) _levels[sinkInputIndex] = 0f;
                if (!ProgramPeaks.ContainsKey(sinkInputIndex)) ProgramPeaks[sinkInputIndex] = 0f;
            }
        }

        private void StopMonitoringOnPulseThread(uint index)
        {
            if (_monitors.TryGetValue(index, out IntPtr stream))
            {
                pa_stream_disconnect(stream);
                pa_stream_unref(stream);
                _monitors.Remove(index);
            }
            lock (_programsLock)
            {
                _levels.Remove(index);
                ProgramPeaks.Remove(index);
            }
        }

        [MonoPInvokeCallback(typeof(PaStreamRequestCbT))]
        private void OnStreamRead(IntPtr s, UIntPtr nbytes, IntPtr userdata)
        {
            if (pa_stream_peek(s, out IntPtr data, out UIntPtr length) < 0)
                return;

            try
            {
                if (data != IntPtr.Zero && length != UIntPtr.Zero)
                {
                    int sampleCount = checked((int)(ulong)length / sizeof(float));
                    if (sampleCount > 0)
                    {
                        if (sampleCount > _sampleBuffer.Length)
                            _sampleBuffer = new float[sampleCount];
                        Marshal.Copy(data, _sampleBuffer, 0, sampleCount);

                        float peak = 0f;
                        for (int i = 0; i < sampleCount; i++)
                        {
                            float v = _sampleBuffer[i];
                            if (v < 0f) v = -v;
                            if (v > peak) peak = v;
                        }

                        float frames = sampleCount / (float)MonitorChannels;
                        float dt = frames / MonitorRate;
                        uint nodeId = (uint)userdata.ToInt64();

                        lock (_programsLock)
                        {
                            _levels.TryGetValue(nodeId, out float previous);
                            float level = peak >= previous ? peak : previous * (float)Math.Exp(-dt / LevelTau);
                            _levels[nodeId] = level;
                            ProgramPeaks[nodeId] = level;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ShowError($"Error reading audio monitor data: {ex.Message}");
            }
            finally
            {
                if (data != IntPtr.Zero || length != UIntPtr.Zero)
                    pa_stream_drop(s);
            }
        }

        #endregion

        private void OnDestroy() => Cleanup();
        private void OnApplicationQuit() => Cleanup();

        public void Cleanup()
        {
            if (!_initialized && _mainloopThread == null)
            {
                _contextReady = false;
                allSet = false;
                return;
            }

            _running = false;
            _initialized = false;
            IntPtr loop = _mainloop;
            if (loop != IntPtr.Zero && _mainloopThread != null && _mainloopThread.IsAlive)
            {
                try { pa_mainloop_wakeup(loop); } catch { }
            }
            try
            {
                if (_mainloopThread != null && _mainloopThread.IsAlive &&
                    _mainloopThread.ManagedThreadId != Thread.CurrentThread.ManagedThreadId)
                {
                    _mainloopThread.Join(1500);
                }
            }
            catch { }
            _mainloopThread = null;
            _contextReady = false;
            allSet = false;
            lock (_programsLock)
            {
                _programs = new List<AudioProgram>();
                _levels.Clear();
                ProgramPeaks.Clear();
            }
        }

        private void Log(string message)
        {
            Debug.Log($"{typeof(PulseAudioManager)}: {message}");
        }

        private void ShowError(string error)
        {
            Console.WriteLine($"\u001b[31m{GetType().Name}: {error}\u001b[0m");
        }
    }
}
