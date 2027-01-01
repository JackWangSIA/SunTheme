using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace SunTheme
{
    /// <summary>One physical monitor controlled through DDC/CI (dxva2.dll).</summary>
    internal sealed class DdcMonitor : IDisposable
    {
        public string Device = "";
        public string Description = "";
        internal IntPtr Handle;
        public bool BrightnessSupported;
        public uint MinBrightness;
        public uint CurrentBrightness;
        public uint MaxBrightness;
        public bool ContrastSupported;
        public uint MinContrast;
        public uint CurrentContrast;
        public uint MaxContrast;
        private uint? _appliedBrightness;
        private uint? _appliedContrast;
        private bool _disposed;

        internal DdcMonitor(string device, string description, IntPtr handle)
        {
            Device = device ?? "";
            Description = description ?? "";
            Handle = handle;
        }

        public bool BrightnessApplied
        {
            get { return BrightnessSupported && _appliedBrightness.HasValue; }
        }

        public int AppliedBrightnessValue
        {
            get { return _appliedBrightness.HasValue ? (int)_appliedBrightness.Value : -1; }
        }

        public int AppliedContrastValue
        {
            get { return _appliedContrast.HasValue ? (int)_appliedContrast.Value : -1; }
        }

        public void ReadCurrentValues()
        {
            if (_disposed) return;
            uint min, current, max;
            BrightnessSupported = DdcNative.GetMonitorBrightness(Handle, out min, out current, out max);
            if (BrightnessSupported)
            {
                MinBrightness = min;
                CurrentBrightness = current;
                MaxBrightness = max;
            }
            ContrastSupported = DdcNative.GetMonitorContrast(Handle, out min, out current, out max);
            if (ContrastSupported)
            {
                MinContrast = min;
                CurrentContrast = current;
                MaxContrast = max;
            }
        }

        public MonitorBackup ToBackup()
        {
            MonitorBackup backup = new MonitorBackup();
            backup.Device = Device;
            backup.Description = Description;
            backup.BrightnessSupported = BrightnessSupported;
            backup.Brightness = (int)CurrentBrightness;
            backup.MinBrightness = (int)MinBrightness;
            backup.MaxBrightness = (int)MaxBrightness;
            backup.ContrastSupported = ContrastSupported;
            backup.Contrast = (int)CurrentContrast;
            backup.MinContrast = (int)MinContrast;
            backup.MaxContrast = (int)MaxContrast;
            return backup;
        }

        public bool SetBrightnessValue(uint value)
        {
            if (_disposed || !BrightnessSupported) return false;
            if (value < MinBrightness) value = MinBrightness;
            if (value > MaxBrightness) value = MaxBrightness;
            bool ok = DdcNative.SetMonitorBrightness(Handle, value);
            if (ok) _appliedBrightness = value;
            return ok;
        }

        public bool SetContrastValue(uint value)
        {
            if (_disposed || !ContrastSupported) return false;
            if (value < MinContrast) value = MinContrast;
            if (value > MaxContrast) value = MaxContrast;
            bool ok = DdcNative.SetMonitorContrast(Handle, value);
            if (ok) _appliedContrast = value;
            return ok;
        }

        public static uint MapPercent(double percent, uint min, uint max)
        {
            if (max <= min) return min;
            if (percent < 0.0) percent = 0.0;
            if (percent > 100.0) percent = 100.0;
            double raw = min + ((double)(max - min) * percent / 100.0);
            long value = (long)Math.Round(raw, MidpointRounding.AwayFromZero);
            if (value < min) value = min;
            if (value > max) value = max;
            return (uint)value;
        }

        public bool SetBrightnessPercent(double percent)
        {
            if (!BrightnessSupported) return false;
            uint wanted = MapPercent(percent, MinBrightness, MaxBrightness);
            if (_appliedBrightness.HasValue && _appliedBrightness.Value == wanted) return true;
            return SetBrightnessValue(wanted);
        }

        public bool SetContrastPercent(double percent)
        {
            if (!ContrastSupported) return false;
            uint wanted = MapPercent(percent, MinContrast, MaxContrast);
            if (_appliedContrast.HasValue && _appliedContrast.Value == wanted) return true;
            return SetContrastValue(wanted);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try { DdcNative.DestroyPhysicalMonitor(Handle); } catch { }
            Handle = IntPtr.Zero;
        }
    }

    internal static class DdcNative
    {
        public delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, ref RECT rect, IntPtr data);

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct MONITORINFOEX
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string szDevice;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct PHYSICAL_MONITOR
        {
            public IntPtr hPhysicalMonitor;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string szPhysicalMonitorDescription;
        }

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc callback, IntPtr data);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX info);

        [DllImport("dxva2.dll", SetLastError = true)]
        public static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, out uint count);

        [DllImport("dxva2.dll", SetLastError = true)]
        public static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, uint count,
            [Out] PHYSICAL_MONITOR[] monitors);

        [DllImport("dxva2.dll", SetLastError = true)]
        public static extern bool GetMonitorBrightness(IntPtr hMonitor, out uint minimum, out uint current, out uint maximum);

        [DllImport("dxva2.dll", SetLastError = true)]
        public static extern bool SetMonitorBrightness(IntPtr hMonitor, uint value);

        [DllImport("dxva2.dll", SetLastError = true)]
        public static extern bool GetMonitorContrast(IntPtr hMonitor, out uint minimum, out uint current, out uint maximum);

        [DllImport("dxva2.dll", SetLastError = true)]
        public static extern bool SetMonitorContrast(IntPtr hMonitor, uint value);

        [DllImport("dxva2.dll", SetLastError = true)]
        public static extern bool DestroyPhysicalMonitor(IntPtr hMonitor);
    }

    /// <summary>Enumerates every active physical monitor and applies the same brightness/contrast targets to each.</summary>
    internal sealed class DdcController : IDisposable
    {
        public readonly List<DdcMonitor> Monitors = new List<DdcMonitor>();
        private bool _disposed;
        private bool _needsRefresh;
        private DateTime _lastRefreshUtc = DateTime.MinValue;

        public DdcController()
        {
            Refresh();
        }

        public void Refresh()
        {
            if (_disposed) return;
            _lastRefreshUtc = DateTime.UtcNow;
            _needsRefresh = false;
            foreach (DdcMonitor old in Monitors)
            {
                try { old.Dispose(); } catch { }
            }
            Monitors.Clear();
            try { DdcNative.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, OnMonitor, IntPtr.Zero); }
            catch { }
        }

        private bool OnMonitor(IntPtr hMonitor, IntPtr hdc, ref DdcNative.RECT rect, IntPtr data)
        {
            try
            {
                DdcNative.MONITORINFOEX info = new DdcNative.MONITORINFOEX();
                info.cbSize = Marshal.SizeOf(typeof(DdcNative.MONITORINFOEX));
                string device = "";
                if (DdcNative.GetMonitorInfo(hMonitor, ref info)) device = info.szDevice ?? "";
                uint count;
                if (!DdcNative.GetNumberOfPhysicalMonitorsFromHMONITOR(hMonitor, out count) || count == 0) return true;
                if (count > 16) count = 16;
                DdcNative.PHYSICAL_MONITOR[] physical = new DdcNative.PHYSICAL_MONITOR[count];
                if (!DdcNative.GetPhysicalMonitorsFromHMONITOR(hMonitor, count, physical)) return true;
                for (int i = 0; i < physical.Length; i++)
                {
                    DdcMonitor monitor = new DdcMonitor(device, physical[i].szPhysicalMonitorDescription,
                        physical[i].hPhysicalMonitor);
                    monitor.ReadCurrentValues();
                    Monitors.Add(monitor);
                }
            }
            catch
            {
                // A single bad monitor must not prevent controlling the others.
            }
            return true;
        }

        public AmbientBackup CaptureBackup()
        {
            AmbientBackup backup = new AmbientBackup();
            foreach (DdcMonitor monitor in Monitors)
            {
                monitor.ReadCurrentValues();
                backup.Monitors.Add(monitor.ToBackup());
            }
            backup.Captured = true;
            return backup;
        }

        /// <summary>Writes the captured original values back to matching physical monitors.</summary>
        public List<string> RestoreBackup(AmbientBackup backup)
        {
            List<string> errors = new List<string>();
            if (backup == null || backup.Monitors.Count == 0) return errors;
            bool[] used = new bool[Monitors.Count];
            foreach (MonitorBackup original in backup.Monitors)
            {
                int index = FindMonitor(original, used);
                if (index < 0)
                {
                    errors.Add("monitor not found: " + original.Description);
                    continue;
                }
                used[index] = true;
                DdcMonitor monitor = Monitors[index];
                if (original.BrightnessSupported && monitor.BrightnessSupported)
                {
                    if (!monitor.SetBrightnessValue((uint)Math.Max(0, original.Brightness)))
                        errors.Add(monitor.Device + " brightness restore failed");
                }
                if (original.ContrastSupported && monitor.ContrastSupported)
                {
                    if (!monitor.SetContrastValue((uint)Math.Max(0, original.Contrast)))
                        errors.Add(monitor.Device + " contrast restore failed");
                }
            }
            return errors;
        }

        private int FindMonitor(MonitorBackup original, bool[] used)
        {
            for (int i = 0; i < Monitors.Count; i++)
            {
                if (used[i]) continue;
                if (string.Equals(Monitors[i].Device, original.Device, StringComparison.OrdinalIgnoreCase)) return i;
            }
            for (int i = 0; i < Monitors.Count; i++)
            {
                if (used[i]) continue;
                if (string.Equals(Monitors[i].Description, original.Description, StringComparison.OrdinalIgnoreCase)) return i;
            }
            return -1;
        }

        /// <summary>Applies target percentages to every supporting monitor; returns the monitors that failed.</summary>
        public List<string> Apply(double brightnessPercent, double contrastPercent, bool force)
        {
            if (_disposed) return new List<string>();
            DateTime utcNow = DateTime.UtcNow;
            if (_needsRefresh && (utcNow - _lastRefreshUtc).TotalSeconds >= 10.0)
            {
                Refresh();
                force = true;
            }
            if (Monitors.Count == 0 && (utcNow - _lastRefreshUtc).TotalSeconds >= 30.0)
            {
                Refresh();
                force = true;
            }
            List<string> failures = new List<string>();
            foreach (DdcMonitor monitor in Monitors)
            {
                if (!monitor.BrightnessSupported && !monitor.ContrastSupported) continue;
                if (monitor.BrightnessSupported)
                {
                    uint wanted = DdcMonitor.MapPercent(brightnessPercent, monitor.MinBrightness, monitor.MaxBrightness);
                    if (force || monitor.AppliedBrightnessValue != (int)wanted)
                    {
                        if (!monitor.SetBrightnessValue(wanted))
                            failures.Add(monitor.Device + " brightness");
                    }
                }
                if (monitor.ContrastSupported)
                {
                    uint wanted = DdcMonitor.MapPercent(contrastPercent, monitor.MinContrast, monitor.MaxContrast);
                    if (force || monitor.AppliedContrastValue != (int)wanted)
                    {
                        if (!monitor.SetContrastValue(wanted))
                            failures.Add(monitor.Device + " contrast");
                    }
                }
            }
            if (failures.Count > 0) _needsRefresh = true;
            return failures;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            foreach (DdcMonitor monitor in Monitors)
            {
                try { monitor.Dispose(); } catch { }
            }
            Monitors.Clear();
        }
    }
}
