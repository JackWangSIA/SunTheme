using System;
using System.Globalization;
using Microsoft.Win32;

namespace SunTheme
{
    /// <summary>Registry-backed installation state (HKCU\Software\SunTheme).</summary>
    internal sealed class StateStore
    {
        public const string DefaultSubKey = @"Software\SunTheme";
        private const int Version = 2;
        private readonly string _subKey;

        public StateStore() : this(DefaultSubKey) { }

        public StateStore(string subKey)
        {
            _subKey = subKey;
        }

        public SunThemeState Load()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(_subKey, false))
            {
                if (key == null) return null;
                if (ReadInt(key, "Version", 0) != Version) return null;
                SunThemeState state = new SunThemeState();
                string mode = key.GetValue("Mode") as string;
                state.Mode = string.Equals(mode, "Custom", StringComparison.OrdinalIgnoreCase)
                    ? SunThemeMode.Custom : SunThemeMode.Solar;
                state.Latitude = ReadDouble(key, "Latitude", 0.0);
                state.Longitude = ReadDouble(key, "Longitude", 0.0);
                state.LocationName = (key.GetValue("LocationName") as string ?? "").Trim();
                state.LightStartMinutes = Clamp(ReadInt(key, "LightStartMinutes", 7 * 60), 0, 1439);
                state.LightEndMinutes = Clamp(ReadInt(key, "LightEndMinutes", 22 * 60), 0, 1439);
                if (state.Latitude < -90 || state.Latitude > 90 || state.Longitude < -180 || state.Longitude > 180 ||
                    double.IsNaN(state.Latitude) || double.IsNaN(state.Longitude))
                {
                    state.Latitude = 0;
                    state.Longitude = 0;
                    state.LocationName = "";
                }
                if (ReadInt(key, "HasBackup", 0) != 0)
                {
                    state.Backup = new ThemeBackup();
                    state.Backup.Apps = new ThemeValueBackup
                    {
                        Exists = ReadInt(key, "BackupAppsExists", 0) != 0,
                        Value = ReadInt(key, "BackupAppsValue", 0)
                    };
                    state.Backup.System = new ThemeValueBackup
                    {
                        Exists = ReadInt(key, "BackupSystemExists", 0) != 0,
                        Value = ReadInt(key, "BackupSystemValue", 0)
                    };
                }
                return state;
            }
        }

        public void Save(SunThemeState state)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(_subKey))
            {
                if (key == null) throw new UnauthorizedAccessException("无法写入 SunTheme 状态。");
                key.SetValue("Version", Version, RegistryValueKind.DWord);
                key.SetValue("Mode", state.Mode == SunThemeMode.Custom ? "Custom" : "Solar", RegistryValueKind.String);
                key.SetValue("Latitude", state.Latitude.ToString("R", CultureInfo.InvariantCulture), RegistryValueKind.String);
                key.SetValue("Longitude", state.Longitude.ToString("R", CultureInfo.InvariantCulture), RegistryValueKind.String);
                key.SetValue("LocationName", state.LocationName ?? "", RegistryValueKind.String);
                key.SetValue("LightStartMinutes", state.LightStartMinutes, RegistryValueKind.DWord);
                key.SetValue("LightEndMinutes", state.LightEndMinutes, RegistryValueKind.DWord);
                if (state.Backup != null)
                {
                    key.SetValue("HasBackup", 1, RegistryValueKind.DWord);
                    key.SetValue("BackupAppsExists", state.Backup.Apps.Exists ? 1 : 0, RegistryValueKind.DWord);
                    key.SetValue("BackupAppsValue", state.Backup.Apps.Value, RegistryValueKind.DWord);
                    key.SetValue("BackupSystemExists", state.Backup.System.Exists ? 1 : 0, RegistryValueKind.DWord);
                    key.SetValue("BackupSystemValue", state.Backup.System.Value, RegistryValueKind.DWord);
                }
                else
                {
                    key.DeleteValue("HasBackup", false);
                    key.DeleteValue("BackupAppsExists", false);
                    key.DeleteValue("BackupAppsValue", false);
                    key.DeleteValue("BackupSystemExists", false);
                    key.DeleteValue("BackupSystemValue", false);
                }
            }
        }

        public void Clear()
        {
            try { Registry.CurrentUser.DeleteSubKeyTree(_subKey, false); }
            catch (ArgumentException) { }
        }

        private static int ReadInt(RegistryKey key, string name, int fallback)
        {
            object raw = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            if (raw == null) return fallback;
            try { return Convert.ToInt32(raw, CultureInfo.InvariantCulture); }
            catch { return fallback; }
        }

        private static double ReadDouble(RegistryKey key, string name, double fallback)
        {
            object raw = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            if (raw == null) return fallback;
            double value;
            if (double.TryParse(Convert.ToString(raw, CultureInfo.InvariantCulture), NumberStyles.Float,
                CultureInfo.InvariantCulture, out value) && !double.IsNaN(value) && !double.IsInfinity(value))
                return value;
            return fallback;
        }

        private static int Clamp(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
