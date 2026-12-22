using System;
using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace SunTheme
{
    internal static class NativeMethods
    {
        public const uint WM_SETTINGCHANGE = 0x001A;
        public const int WM_NCLBUTTONDOWN = 0x00A1;
        public const int HTCAPTION = 2;
        public const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        public const int DWMWCP_ROUND = 2;
        public const uint SMTO_ABORTIFHUNG = 0x0002;
        public const int EM_SETCUEBANNER = 0x1501;

        public static readonly IntPtr HWND_BROADCAST = new IntPtr(0xFFFF);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool ReleaseCapture();

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        [DllImport("dwmapi.dll")]
        internal static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessageTimeoutString(IntPtr hWnd, uint msg, IntPtr wParam,
            string lParam, uint flags, uint timeout, out IntPtr result);

        internal static void BroadcastThemeChanged()
        {
            IntPtr result;
            SendMessageTimeoutString(HWND_BROADCAST, WM_SETTINGCHANGE, IntPtr.Zero,
                "ImmersiveColorSet", SMTO_ABORTIFHUNG, 1500, out result);
        }

        internal static void ApplyRoundedWindowCorners(IntPtr handle)
        {
            try
            {
                int preference = DWMWCP_ROUND;
                DwmSetWindowAttribute(handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref preference, sizeof(int));
            }
            catch
            {
                // Windows 10 ignores unknown DWM attributes; the window still works there.
            }
        }
    }

    /// <summary>
    /// Only per-user appearance values in HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize.
    /// Registry paths are injectable so tests can use a throw-away HKCU subtree.
    /// </summary>
    internal sealed class ThemeService
    {
        public const string DefaultPersonalizePath =
            @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        private const string AppsValueName = "AppsUseLightTheme";
        private const string SystemValueName = "SystemUsesLightTheme";

        private readonly string _personalizePath;
        private readonly bool _broadcast;

        public ThemeService(bool broadcast)
            : this(DefaultPersonalizePath, broadcast)
        {
        }

        public ThemeService(string personalizePath, bool broadcast)
        {
            _personalizePath = personalizePath;
            _broadcast = broadcast;
        }

        public ThemeBackup CaptureBackup()
        {
            ThemeBackup backup = new ThemeBackup();
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(_personalizePath, false))
            {
                backup.Apps = ReadBackupValue(key, AppsValueName);
                backup.System = ReadBackupValue(key, SystemValueName);
            }
            return backup;
        }

        private static ThemeValueBackup ReadBackupValue(RegistryKey key, string name)
        {
            ThemeValueBackup result = new ThemeValueBackup();
            if (key == null) return result;
            object raw = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            if (raw == null) return result;
            if (!(raw is int))
                throw new InvalidOperationException("注册表值 " + name + " 不是预期的 DWORD 类型。");
            result.Exists = true;
            result.Value = (int)raw;
            return result;
        }

        public ThemeSnapshot ReadSnapshot()
        {
            ThemeSnapshot snapshot = new ThemeSnapshot();
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(_personalizePath, false))
            {
                snapshot.AppsLight = ResolveLight(key, AppsValueName);
                snapshot.SystemLight = ResolveLight(key, SystemValueName);
            }
            return snapshot;
        }

        private static bool ResolveLight(RegistryKey key, string name)
        {
            // Windows treats a missing value as its default: light appearance.
            if (key == null) return true;
            object raw = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            if (raw == null) return true;
            try { return Convert.ToInt64(raw, CultureInfo.InvariantCulture) != 0; }
            catch { return true; }
        }

        /// <summary>Sets apps + system light/dark, then notifies the shell and running applications.</summary>
        public void ApplyTheme(bool light)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(_personalizePath))
            {
                if (key == null) throw new UnauthorizedAccessException("无法打开外观设置注册表项。");
                int value = light ? 1 : 0;
                key.SetValue(AppsValueName, value, RegistryValueKind.DWord);
                key.SetValue(SystemValueName, value, RegistryValueKind.DWord);
            }
            if (_broadcast) NativeMethods.BroadcastThemeChanged();
        }

        public void RestoreBackup(ThemeBackup backup)
        {
            if (backup == null) throw new ArgumentNullException("backup");
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(_personalizePath))
            {
                if (key == null) throw new UnauthorizedAccessException("无法打开外观设置注册表项。");
                RestoreValue(key, AppsValueName, backup.Apps);
                RestoreValue(key, SystemValueName, backup.System);
            }
            if (_broadcast) NativeMethods.BroadcastThemeChanged();
        }

        private static void RestoreValue(RegistryKey key, string name, ThemeValueBackup value)
        {
            if (value == null) throw new InvalidOperationException("原始设置备份不完整。");
            if (value.Exists) key.SetValue(name, value.Value, RegistryValueKind.DWord);
            else key.DeleteValue(name, false);
        }

        public static bool BackupValueLight(ThemeValueBackup value)
        {
            return !value.Exists || value.Value != 0;
        }
    }
}
