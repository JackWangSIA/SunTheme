using System;
using System.Collections.Generic;

namespace SunTheme
{
    /// <summary>Captures and restores the display / Night Light values owned by the optional rhythm.</summary>
    internal static class AmbientSupport
    {
        public static AmbientBackup Capture(UiLanguage language, out string warning)
        {
            bool en = language == UiLanguage.English;
            AmbientBackup backup = new AmbientBackup();
            List<string> warnings = new List<string>();

            using (DdcController ddc = new DdcController())
            {
                AmbientBackup ddcBackup = ddc.CaptureBackup();
                int brightnessCount = 0;
                int missingBrightness = 0;
                int missingContrast = 0;
                foreach (MonitorBackup monitor in ddcBackup.Monitors)
                {
                    backup.Monitors.Add(monitor);
                    if (monitor.BrightnessSupported) brightnessCount++;
                    else missingBrightness++;
                    if (!monitor.ContrastSupported) missingContrast++;
                }
                if (brightnessCount == 0)
                {
                    throw new InvalidOperationException(en
                        ? "No monitor with DDC/CI brightness control was found. Turn on DDC/CI in the monitor menu and keep the monitor connected."
                        : "未找到支持 DDC/CI 亮度调节的显示器。请在显示器菜单中打开 DDC/CI，并确认显示器已连接、处于开机状态。");
                }
                if (missingBrightness > 0)
                {
                    warnings.Add(en
                        ? missingBrightness + " monitor(s) do not support DDC/CI brightness and were skipped."
                        : missingBrightness + " 台显示器不支持 DDC/CI 亮度，已跳过。");
                }
                if (missingContrast > 0)
                {
                    warnings.Add(en
                        ? missingContrast + " monitor(s) do not support DDC/CI contrast, so it stays unchanged."
                        : missingContrast + " 台显示器不支持 DDC/CI 对比度，将保持原值。");
                }
            }

            NightLightSnapshot snapshot = NightLightStore.ReadSnapshot();
            if (!snapshot.Usable)
            {
                throw new InvalidOperationException(en
                    ? "Windows Night Light is not initialized or its settings cannot be read. Open Windows Settings → System → Display → Night light once, then try again."
                    : "Windows 夜览尚未初始化，或无法读取其设置。请先在“设置 → 系统 → 显示 → 夜间模式”中打开一次夜览，然后再试。");
            }
            foreach (NightLightValue value in snapshot.Values)
            {
                NightLightRecordBackup record = new NightLightRecordBackup();
                record.KeyPath = value.KeyPath;
                record.IsState = value.IsState;
                record.DataBase64 = Convert.ToBase64String(value.Blob);
                backup.Records.Add(record);
            }
            backup.Captured = true;
            warning = warnings.Count == 0 ? null : string.Join(" ", warnings.ToArray());
            return backup;
        }

        /// <summary>Restores captured display + Night Light values; returns a warning or null.</summary>
        public static string Restore(AmbientBackup backup, UiLanguage language)
        {
            if (backup == null) return null;
            bool en = language == UiLanguage.English;
            List<string> errors = new List<string>();
            try
            {
                using (DdcController ddc = new DdcController())
                {
                    errors.AddRange(ddc.RestoreBackup(backup));
                }
            }
            catch (Exception ex)
            {
                errors.Add("DDC: " + ex.Message);
            }
            try
            {
                NightLightController controller = new NightLightController();
                errors.AddRange(controller.RestoreBackup(backup));
            }
            catch (Exception ex)
            {
                errors.Add("Night Light: " + ex.Message);
            }
            if (errors.Count == 0) return null;
            string prefix = en
                ? "Display settings were not fully restored: "
                : "显示器设置未能完全恢复：";
            return prefix + string.Join("; ", errors.ToArray());
        }
    }
}
