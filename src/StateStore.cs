using System;
using System.Globalization;
using Microsoft.Win32;

namespace SunTheme
{
    /// <summary>Registry-backed installation state (HKCU\Software\SunTheme).</summary>
    internal sealed class StateStore
    {
        public const string DefaultSubKey = @"Software\SunTheme";
        private const int Version = 3;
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
                int version = ReadInt(key, "Version", 0);
                if (version != 2 && version != Version) return null;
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
                bool ambientEnabled = ReadInt(key, "AmbientEnabled", 0) != 0;
                if (ReadInt(key, "HasAmbientBackup", 0) != 0)
                {
                    state.AmbientBackup = ReadAmbientBackup(key);
                }
                state.AmbientEnabled = ambientEnabled && state.AmbientBackup != null && state.AmbientBackup.Captured;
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
                key.SetValue("AmbientEnabled", state.AmbientEnabled ? 1 : 0, RegistryValueKind.DWord);
                DeleteAmbientValues(key);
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

                if (state.AmbientBackup != null)
                {
                    key.SetValue("HasAmbientBackup", 1, RegistryValueKind.DWord);
                    key.SetValue("AmbientMonitorCount", state.AmbientBackup.Monitors.Count, RegistryValueKind.DWord);
                    for (int i = 0; i < state.AmbientBackup.Monitors.Count; i++)
                    {
                        MonitorBackup monitor = state.AmbientBackup.Monitors[i];
                        string prefix = "AmbientMonitor" + i.ToString(CultureInfo.InvariantCulture);
                        key.SetValue(prefix + "Device", monitor.Device ?? "", RegistryValueKind.String);
                        key.SetValue(prefix + "Description", monitor.Description ?? "", RegistryValueKind.String);
                        key.SetValue(prefix + "BrightnessSupported", monitor.BrightnessSupported ? 1 : 0, RegistryValueKind.DWord);
                        key.SetValue(prefix + "Brightness", monitor.Brightness, RegistryValueKind.DWord);
                        key.SetValue(prefix + "MinBrightness", monitor.MinBrightness, RegistryValueKind.DWord);
                        key.SetValue(prefix + "MaxBrightness", monitor.MaxBrightness, RegistryValueKind.DWord);
                        key.SetValue(prefix + "ContrastSupported", monitor.ContrastSupported ? 1 : 0, RegistryValueKind.DWord);
                        key.SetValue(prefix + "Contrast", monitor.Contrast, RegistryValueKind.DWord);
                        key.SetValue(prefix + "MinContrast", monitor.MinContrast, RegistryValueKind.DWord);
                        key.SetValue(prefix + "MaxContrast", monitor.MaxContrast, RegistryValueKind.DWord);
                    }
                    key.SetValue("AmbientRecordCount", state.AmbientBackup.Records.Count, RegistryValueKind.DWord);
                    for (int i = 0; i < state.AmbientBackup.Records.Count; i++)
                    {
                        NightLightRecordBackup record = state.AmbientBackup.Records[i];
                        string prefix = "AmbientRecord" + i.ToString(CultureInfo.InvariantCulture);
                        key.SetValue(prefix + "KeyPath", record.KeyPath ?? "", RegistryValueKind.String);
                        key.SetValue(prefix + "IsState", record.IsState ? 1 : 0, RegistryValueKind.DWord);
                        key.SetValue(prefix + "Data", record.DataBase64 ?? "", RegistryValueKind.String);
                    }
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

        private static String ReadString(RegistryKey key, string name, string fallback)
        {
            object raw = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            if (raw == null) return fallback;
            return raw as string ?? Convert.ToString(raw, CultureInfo.InvariantCulture);
        }

        private static AmbientBackup ReadAmbientBackup(RegistryKey key)
        {
            AmbientBackup backup = new AmbientBackup();
            int monitorCount = Clamp(ReadInt(key, "AmbientMonitorCount", 0), 0, 64);
            for (int i = 0; i < monitorCount; i++)
            {
                string prefix = "AmbientMonitor" + i.ToString(CultureInfo.InvariantCulture);
                MonitorBackup monitor = new MonitorBackup();
                monitor.Device = ReadString(key, prefix + "Device", "");
                monitor.Description = ReadString(key, prefix + "Description", "");
                monitor.BrightnessSupported = ReadInt(key, prefix + "BrightnessSupported", 0) != 0;
                monitor.Brightness = ReadInt(key, prefix + "Brightness", 0);
                monitor.MinBrightness = ReadInt(key, prefix + "MinBrightness", 0);
                monitor.MaxBrightness = ReadInt(key, prefix + "MaxBrightness", 100);
                monitor.ContrastSupported = ReadInt(key, prefix + "ContrastSupported", 0) != 0;
                monitor.Contrast = ReadInt(key, prefix + "Contrast", 0);
                monitor.MinContrast = ReadInt(key, prefix + "MinContrast", 0);
                monitor.MaxContrast = ReadInt(key, prefix + "MaxContrast", 100);
                backup.Monitors.Add(monitor);
            }
            int recordCount = Clamp(ReadInt(key, "AmbientRecordCount", 0), 0, 64);
            for (int i = 0; i < recordCount; i++)
            {
                string prefix = "AmbientRecord" + i.ToString(CultureInfo.InvariantCulture);
                NightLightRecordBackup record = new NightLightRecordBackup();
                record.KeyPath = ReadString(key, prefix + "KeyPath", "");
                record.IsState = ReadInt(key, prefix + "IsState", 0) != 0;
                record.DataBase64 = ReadString(key, prefix + "Data", "");
                if (record.KeyPath.Length > 0 && record.DataBase64.Length > 0) backup.Records.Add(record);
            }
            backup.Captured = backup.Monitors.Count > 0 || backup.Records.Count > 0;
            return backup;
        }

        private static void DeleteAmbientValues(RegistryKey key)
        {
            string[] names = key.GetValueNames();
            foreach (string name in names)
            {
                if (name.StartsWith("AmbientMonitor", StringComparison.Ordinal) ||
                    name.StartsWith("AmbientRecord", StringComparison.Ordinal) ||
                    name == "HasAmbientBackup")
                {
                    key.DeleteValue(name, false);
                }
            }
        }
    }
}
