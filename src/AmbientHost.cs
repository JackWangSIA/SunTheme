using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace SunTheme
{
    /// <summary>Creates, stops and starts the copied background adjuster executable.</summary>
    internal static class AmbientRuntime
    {
        public const string HostFileName = "ambient-host.exe";
        public const string LogFileName = "ambient.log";

        public static string GetHostPath(string runnerDirectory)
        {
            return Path.Combine(runnerDirectory, HostFileName);
        }

        public static string GetLogPath()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SunTheme", LogFileName);
        }

        public static void DeleteLog()
        {
            try
            {
                string path = GetLogPath();
                if (File.Exists(path)) File.Delete(path);
            }
            catch { }
        }

        public static void StopHost(string hostPath)
        {
            if (string.IsNullOrEmpty(hostPath)) return;
            string wanted = Path.GetFullPath(hostPath);
            Process[] processes;
            try { processes = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(HostFileName)); }
            catch { return; }
            foreach (Process process in processes)
            {
                try
                {
                    string file = null;
                    try { file = process.MainModule != null ? process.MainModule.FileName : null; }
                    catch { file = null; }
                    if (file == null || !string.Equals(Path.GetFullPath(file), wanted, StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (!process.HasExited) process.Kill();
                    process.WaitForExit(4000);
                }
                catch
                {
                    // Best effort; the task is also removed when the feature is switched off.
                }
                finally
                {
                    try { process.Dispose(); } catch { }
                }
            }
        }

        public static void CopyHost(string sourceExe, string runnerDirectory)
        {
            Directory.CreateDirectory(runnerDirectory);
            string hostPath = GetHostPath(runnerDirectory);
            StopHost(hostPath);
            File.Copy(sourceExe, hostPath, true);
        }

        public static Process StartHost(string hostPath)
        {
            ProcessStartInfo info = new ProcessStartInfo();
            info.FileName = hostPath;
            info.Arguments = "--ambient";
            info.WorkingDirectory = Path.GetDirectoryName(hostPath) ?? "";
            info.UseShellExecute = false;
            info.WindowStyle = ProcessWindowStyle.Hidden;
            return Process.Start(info);
        }
    }

    internal static class AmbientLog
    {
        private static readonly object Gate = new object();

        public static void Write(string message)
        {
            try
            {
                string path = AmbientRuntime.GetLogPath();
                string directory = Path.GetDirectoryName(path);
                Directory.CreateDirectory(directory);
                lock (Gate)
                {
                    try
                    {
                        FileInfo info = new FileInfo(path);
                        if (info.Exists && info.Length > 1024 * 1024) info.Delete();
                    }
                    catch { }
                    File.AppendAllText(path,
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture) +
                        "  " + message + Environment.NewLine, new UTF8Encoding(false));
                }
            }
            catch
            {
                // Diagnostics must never break the adjuster.
            }
        }
    }

    /// <summary>Reads whether the interactive session is currently locked.</summary>
    internal static class SessionLockProbe
    {
        [DllImport("wtsapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool WTSQuerySessionInformationW(IntPtr server, uint sessionId, int infoClass,
            out IntPtr buffer, out uint bytes);

        [DllImport("wtsapi32.dll")]
        private static extern void WTSFreeMemory(IntPtr pointer);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr OpenInputDesktop(uint flags, bool inherit, uint access);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool CloseDesktop(IntPtr desktop);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetUserObjectInformationW(IntPtr handle, int index, StringBuilder name,
            uint length, out uint needed);

        public static bool IsLocked()
        {
            try
            {
                IntPtr buffer;
                uint bytes;
                if (WTSQuerySessionInformationW(IntPtr.Zero, 0xFFFFFFFF, 25, out buffer, out bytes))
                {
                    try
                    {
                        if (buffer != IntPtr.Zero && bytes >= 20)
                        {
                            int flags = Marshal.ReadInt32(buffer, 16);
                            return flags == 0;
                        }
                    }
                    finally
                    {
                        if (buffer != IntPtr.Zero) WTSFreeMemory(buffer);
                    }
                }
            }
            catch { }
            try
            {
                IntPtr desktop = OpenInputDesktop(0, false, 0x0002);
                if (desktop == IntPtr.Zero) return true;
                try
                {
                    StringBuilder name = new StringBuilder(128);
                    uint needed;
                    if (GetUserObjectInformationW(desktop, 2, name, 256, out needed))
                    {
                        string text = name.ToString();
                        if (string.Equals(text, "Default", StringComparison.OrdinalIgnoreCase)) return false;
                        if (text.IndexOf("Winlogon", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                    }
                }
                finally { CloseDesktop(desktop); }
            }
            catch { }
            return false;
        }
    }

    internal static class AmbientHost
    {
        public static int Run()
        {
            return Run(new StateStore(), false);
        }

        /// <summary>Runs the adjuster for the given store (the store overload is used by tests).</summary>
        internal static int Run(StateStore store, bool once)
        {
            try
            {
                SunThemeState initial = store.Load();
                if (!IsActive(initial)) return 0;
                string sid = "unknown";
                try
                {
                    using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
                        if (identity.User != null) sid = identity.User.Value;
                }
                catch { }
                StringBuilder safe = new StringBuilder();
                foreach (char ch in sid)
                    safe.Append(char.IsLetterOrDigit(ch) || ch == '-' ? ch : '_');
                using (Mutex mutex = new Mutex(false, "Local\\SunTheme.Ambient." + safe))
                {
                    bool owned = false;
                    try
                    {
                        try { owned = mutex.WaitOne(0); }
                        catch (AbandonedMutexException) { owned = true; }
                        if (!owned) return 0;
                        AmbientLog.Write("host start (session " + Process.GetCurrentProcess().SessionId + ")");
                        using (AmbientSession session = new AmbientSession(store))
                        {
                            if (once)
                            {
                                session.Tick(true);
                                return 0;
                            }
                            using (AmbientContext context = new AmbientContext(session))
                            {
                                if (!context.Start()) return 0;
                                try { Application.Run(context); }
                                finally { context.Stop(); }
                            }
                        }
                    }
                    finally
                    {
                        if (owned)
                        {
                            try { mutex.ReleaseMutex(); } catch { }
                        }
                    }
                }
                return 0;
            }
            catch (Exception ex)
            {
                AmbientLog.Write("host fatal: " + ex.Message);
                return 1;
            }
        }

        private static bool IsActive(SunThemeState state)
        {
            return state != null && state.AmbientEnabled && state.Mode == SunThemeMode.Solar &&
                   state.AmbientBackup != null && state.AmbientBackup.Captured;
        }
    }

    internal sealed class AmbientContext : ApplicationContext
    {
        private readonly AmbientSession _session;
        private readonly System.Windows.Forms.Timer _timer;
        private bool _stopped;

        public AmbientContext(AmbientSession session)
        {
            _session = session;
            _timer = new System.Windows.Forms.Timer();
            _timer.Interval = AmbientPlanner.TickMilliseconds;
            _timer.Tick += OnTimer;
            SystemEvents.SessionSwitch += OnSessionSwitch;
            SystemEvents.PowerModeChanged += OnPowerModeChanged;
        }

        public bool Start()
        {
            bool keepRunning = _session.Tick(true);
            if (!keepRunning) return false;
            _timer.Start();
            return true;
        }

        private void OnTimer(object sender, EventArgs e)
        {
            if (_stopped) return;
            bool keepRunning;
            try { keepRunning = _session.Tick(false); }
            catch (Exception ex)
            {
                AmbientLog.Write("tick error: " + ex.Message);
                keepRunning = true;
            }
            if (!keepRunning) ExitThread();
        }

        private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            _session.HandleSessionSwitch(e.Reason);
        }

        private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            _session.HandlePowerMode(e.Mode);
        }

        public void Stop()
        {
            if (_stopped) return;
            _stopped = true;
            try { _timer.Stop(); } catch { }
            try { _timer.Tick -= OnTimer; } catch { }
            try { _timer.Dispose(); } catch { }
            try { SystemEvents.SessionSwitch -= OnSessionSwitch; } catch { }
            try { SystemEvents.PowerModeChanged -= OnPowerModeChanged; } catch { }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) Stop();
            base.Dispose(disposing);
        }
    }

    /// <summary>One timer tick = read the current solar position and adjust all displays to it.</summary>
    internal sealed class AmbientSession : IDisposable
    {
        private readonly StateStore _store;
        private readonly DdcController _ddc;
        private readonly NightLightController _nightLight;
        private readonly ThemeService _theme;
        private readonly long _startMono = Stopwatch.GetTimestamp();
        private long _lastMono;
        private DateTime _lastTickUtc;
        private string _signature = "";
        private string _lastPhase = "";
        private string _lastErrorText = "";
        private DateTime _lastErrorLogUtc = DateTime.MinValue;
        private bool _first = true;
        private volatile bool _pendingDirect = true;
        private volatile bool _sessionLockedHint;
        private readonly object _gate = new object();

        public AmbientSession(StateStore store)
        {
            _store = store;
            _ddc = new DdcController();
            SunThemeState initial = store.Load();
            HashSet<string> keys = null;
            if (initial != null && initial.AmbientBackup != null && initial.AmbientBackup.Records.Count > 0)
            {
                keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (NightLightRecordBackup record in initial.AmbientBackup.Records)
                    keys.Add(record.KeyPath);
            }
            _nightLight = new NightLightController(keys);
            _theme = new ThemeService(true);
            _lastMono = _startMono;
            _lastTickUtc = DateTime.Now;
            if (initial != null) _signature = Signature(initial);
        }

        public void HandleSessionSwitch(SessionSwitchReason reason)
        {
            _pendingDirect = true;
            if (reason == SessionSwitchReason.SessionLock ||
                reason == SessionSwitchReason.ConsoleDisconnect ||
                reason == SessionSwitchReason.RemoteDisconnect)
            {
                _sessionLockedHint = true;
            }
            else if (reason == SessionSwitchReason.SessionUnlock ||
                     reason == SessionSwitchReason.SessionLogon ||
                     reason == SessionSwitchReason.ConsoleConnect ||
                     reason == SessionSwitchReason.RemoteConnect ||
                     reason == SessionSwitchReason.SessionRemoteControl)
            {
                _sessionLockedHint = false;
            }
        }

        public void HandlePowerMode(PowerModes mode)
        {
            if (mode == PowerModes.Resume || mode == PowerModes.Suspend) _pendingDirect = true;
        }

        /// <summary>Returns false when the feature is no longer installed and the host should exit.</summary>
        public bool Tick(bool forceNow)
        {
            lock (_gate)
            {
                bool keepRunning = true;
                DateTime now = DateTime.Now;
                try
                {
                    SunThemeState state = _store.Load();
                    if (state == null || !state.AmbientEnabled || state.Mode != SunThemeMode.Solar ||
                        state.AmbientBackup == null || !state.AmbientBackup.Captured)
                    {
                        return false;
                    }

                    bool probeLocked = SessionLockProbe.IsLocked();
                    if (!probeLocked) _sessionLockedHint = false;
                    if (probeLocked || _sessionLockedHint)
                    {
                        // Never write while the desktop is locked. Unlock will apply the direct target.
                        _pendingDirect = true;
                        _first = true;
                        return true;
                    }

                    double monoSeconds = _lastMono == 0 ? 0.0 :
                        (double)(Stopwatch.GetTimestamp() - _lastMono) / Stopwatch.Frequency;
                    double wallSeconds = (now - _lastTickUtc).TotalSeconds;
                    bool gap = _lastMono != 0 && (monoSeconds > 20.0 || wallSeconds > 20.0 || wallSeconds < -5.0);
                    bool configChanged = !string.Equals(_signature, Signature(state), StringComparison.Ordinal);
                    bool direct = forceNow || _first || _pendingDirect || gap || configChanged;

                    AmbientTarget target = AmbientPlanner.Evaluate(now, state.Latitude, state.Longitude);

                    ThemeSnapshot snapshot = _theme.ReadSnapshot();
                    bool themeMatches = target.DesiredLight ? snapshot.IsLight : snapshot.IsDark;
                    if (!themeMatches) _theme.ApplyTheme(target.DesiredLight);

                    List<string> ddcErrors = _ddc.Apply(target.BrightnessPercent,
                        AmbientPlanner.ContrastPercent, direct);
                    List<string> nightErrors = _nightLight.Apply(target.Kelvin, target.NightLightOn, direct);

                    if (direct || !string.Equals(_lastPhase, target.Phase, StringComparison.Ordinal))
                    {
                        AmbientLog.Write(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                            "apply {0} direct={1} brightness={2:0.0}% kelvin={3} night={4} theme={5} ddcMonitors={6}",
                            target.Phase, direct, target.BrightnessPercent, target.Kelvin,
                            target.NightLightOn ? "on" : "off", target.DesiredLight ? "light" : "dark",
                            _ddc.Monitors.Count));
                        _lastPhase = target.Phase;
                    }

                    List<string> allErrors = new List<string>();
                    allErrors.AddRange(ddcErrors);
                    allErrors.AddRange(nightErrors);
                    string errorText = string.Join("; ", allErrors.ToArray());
                    if (errorText.Length > 0)
                    {
                        if (!string.Equals(errorText, _lastErrorText, StringComparison.Ordinal) ||
                            (DateTime.UtcNow - _lastErrorLogUtc) > TimeSpan.FromMinutes(1))
                        {
                            AmbientLog.Write("error: " + errorText);
                            _lastErrorText = errorText;
                            _lastErrorLogUtc = DateTime.UtcNow;
                        }
                    }
                    else
                    {
                        _lastErrorText = "";
                    }

                    _signature = Signature(state);
                    _first = false;
                    _pendingDirect = false;
                }
                catch (Exception ex)
                {
                    AmbientLog.Write("tick error: " + ex.Message);
                }
                finally
                {
                    _lastMono = Stopwatch.GetTimestamp();
                    _lastTickUtc = now;
                }
                return keepRunning;
            }
        }

        private static string Signature(SunThemeState state)
        {
            return state.Latitude.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "|" +
                   state.Longitude.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "|" +
                   (state.Mode == SunThemeMode.Solar ? "solar" : "custom");
        }

        public void Dispose()
        {
            try { _ddc.Dispose(); } catch { }
        }
    }
}
