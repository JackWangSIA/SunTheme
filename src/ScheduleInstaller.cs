using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;

namespace SunTheme
{
    internal static class RunnerScriptFactory
    {
        private static string _template;

        public static string Template
        {
            get
            {
                if (_template == null)
                {
                    using (Stream stream = Assembly.GetExecutingAssembly()
                        .GetManifestResourceStream("SunTheme.RunnerScript.ps1"))
                    {
                        if (stream == null) throw new InvalidOperationException("缺少内置的定时脚本模板。");
                        using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                            _template = reader.ReadToEnd();
                    }
                }
                return _template;
            }
        }

        public static string Build(SunThemeState state, string taskName)
        {
            string mode = state.Mode == SunThemeMode.Custom ? "Custom" : "Solar";
            return Template
                .Replace("__MODE__", mode)
                .Replace("__LAT__", state.Latitude.ToString("R", CultureInfo.InvariantCulture))
                .Replace("__LON__", state.Longitude.ToString("R", CultureInfo.InvariantCulture))
                .Replace("__START__", state.LightStartMinutes.ToString(CultureInfo.InvariantCulture))
                .Replace("__END__", state.LightEndMinutes.ToString(CultureInfo.InvariantCulture))
                .Replace("__TASKNAME__", taskName.Replace("'", "''"));
        }
    }

    /// <summary>
    /// Installs / updates / removes the persistent Windows Task Scheduler-based schedule.
    /// After a successful Install no SunTheme process is needed: one self-renewing solar task or
    /// one daily custom-window task lives in Task Scheduler and calls a small runner script.
    /// </summary>
    internal sealed class ScheduleInstaller
    {
        private readonly StateStore _store;
        private readonly SunThemeScheduler _scheduler;
        private readonly ThemeService _theme;
        public string RunnerDirectory { get; private set; }
        public SunThemeState Saved { get; private set; }

        public ScheduleInstaller(StateStore store, SunThemeScheduler scheduler, ThemeService theme,
            string runnerDirectory = null)
        {
            _store = store;
            _scheduler = scheduler;
            _theme = theme;
            RunnerDirectory = runnerDirectory ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SunTheme");
            Saved = _store.Load();
        }

        public SunThemeScheduler Scheduler { get { return _scheduler; } }
        public StateStore Store { get { return _store; } }
        public ThemeService Theme { get { return _theme; } }
        public bool AnyInstalled { get { return _scheduler.AnyInstalled; } }
        public string HostPath { get { return AmbientRuntime.GetHostPath(RunnerDirectory); } }

        public bool SavedMatches(SunThemeState draft)
        {
            return AnyInstalled && Saved != null && Saved.SameConfiguration(draft);
        }

        public bool CanRestoreOriginal
        {
            get { return Saved != null && Saved.Backup != null; }
        }

        public void RefreshTasks()
        {
            _scheduler.Refresh();
        }

        public static void Validate(SunThemeState draft, UiLanguage language = UiLanguage.Chinese)
        {
            bool en = language == UiLanguage.English;
            if (draft == null) throw new ArgumentNullException("draft");
            if (draft.AmbientEnabled && draft.Mode != SunThemeMode.Solar)
                throw new InvalidOperationException(en
                    ? "All-display rhythm is available in sunrise/sunset mode only."
                    : "全显示器调节仅在日出日落模式下可用。");
            if (draft.Mode == SunThemeMode.Solar)
            {
                if (!draft.HasLocation)
                    throw new InvalidOperationException(en ? "Please choose a location first." : "请先设置所在城市。");
                if (draft.Latitude < -90 || draft.Latitude > 90 || draft.Longitude < -180 || draft.Longitude > 180)
                    throw new InvalidOperationException(en ? "The location coordinates are out of range." : "位置坐标超出范围。");
            }
            else
            {
                if (draft.LightStartMinutes < 0 || draft.LightStartMinutes > 1439 ||
                    draft.LightEndMinutes < 0 || draft.LightEndMinutes > 1439)
                    throw new InvalidOperationException(en ? "The time is out of range." : "时间超出范围。");
                if (draft.LightStartMinutes == draft.LightEndMinutes)
                    throw new InvalidOperationException(en ? "Light hours start and end cannot be the same."
                        : "浅色开始与结束时间不能相同。");
            }
        }

        /// <summary>
        /// Registers the selected plan, persists its metadata + original appearance backup, removes
        /// the other mode's task and old runner file, and applies the right-now appearance once.
        /// Returns a non-fatal warning message, or null on complete success.
        /// </summary>
        public string Install(SunThemeState draft, DateTime now, UiLanguage language = UiLanguage.Chinese)
        {
            Validate(draft, language);
            bool en = language == UiLanguage.English;
            SunThemeState next = draft.Clone();
            next.Backup = (Saved != null && Saved.Backup != null)
                ? CloneBackup(Saved.Backup)
                : _theme.CaptureBackup();
            bool hadAmbient = Saved != null && Saved.AmbientEnabled && Saved.AmbientBackup != null;
            bool wantAmbient = next.AmbientEnabled && next.Mode == SunThemeMode.Solar;
            AmbientBackup restoreAmbient = null;
            List<string> warnings = new List<string>();
            string captureWarning;
            if (wantAmbient)
            {
                if (hadAmbient)
                {
                    next.AmbientBackup = Saved.AmbientBackup.Clone();
                }
                else
                {
                    next.AmbientBackup = AmbientSupport.Capture(language, out captureWarning);
                    if (!string.IsNullOrEmpty(captureWarning)) warnings.Add(captureWarning);
                }
            }
            else
            {
                if (hadAmbient) restoreAmbient = Saved.AmbientBackup.Clone();
                next.AmbientBackup = null;
            }

            if (wantAmbient)
            {
                try
                {
                    AmbientRuntime.CopyHost(Assembly.GetExecutingAssembly().Location, RunnerDirectory);
                }
                catch (Exception ex)
                {
                    if (hadAmbient)
                    {
                        try { AmbientRuntime.StartHost(HostPath); } catch { }
                    }
                    throw new InvalidOperationException(en
                        ? "Could not prepare the all-display adjuster: " + ex.Message
                        : "无法准备全显示器调节器：" + ex.Message, ex);
                }
            }

            Directory.CreateDirectory(RunnerDirectory);
            string kind = next.Mode == SunThemeMode.Custom ? "custom" : "solar";
            string newRunner = Path.Combine(RunnerDirectory,
                "runner-" + kind + "-" + Guid.NewGuid().ToString("N").Substring(0, 12) + ".ps1");
            string taskName = next.Mode == SunThemeMode.Custom ? _scheduler.CustomTaskName : _scheduler.SolarTaskName;
            string script = RunnerScriptFactory.Build(next, taskName);
            File.WriteAllText(newRunner, script, new UTF8Encoding(true));

            bool registered = false;
            bool ambientRegistered = false;
            try
            {
                if (next.Mode == SunThemeMode.Custom)
                {
                    _scheduler.RegisterCustom(newRunner, next.LightStartMinutes, next.LightEndMinutes, now);
                }
                else
                {
                    PlanPreview plan = PlanBuilder.Solar(now, next.Latitude, next.Longitude);
                    DateTime nextTrigger;
                    if (plan.NextKnown && plan.NextAt.HasValue && plan.NextAt.Value > now)
                        nextTrigger = plan.NextAt.Value;
                    else
                        nextTrigger = now.Date.AddDays(1); // polar night/day: re-check at local midnight
                    if (nextTrigger <= now) nextTrigger = now.AddMinutes(1);
                    _scheduler.RegisterSolar(newRunner, nextTrigger);
                }
                registered = true;

                // The new task points at the new immutable runner file. Only now is it safe to
                // retire the other mode's task and the old runner file.
                if (next.Mode == SunThemeMode.Custom)
                    _scheduler.DeleteSolar();
                else
                    _scheduler.DeleteCustom();

                if (wantAmbient)
                {
                    _scheduler.RegisterAmbient(HostPath);
                    ambientRegistered = true;
                }
                else
                {
                    _scheduler.DeleteAmbient();
                    AmbientRuntime.StopHost(HostPath);
                    try { if (File.Exists(HostPath)) File.Delete(HostPath); } catch { }
                    AmbientRuntime.DeleteLog();
                }

                _store.Save(next);
                Saved = next.Clone();
                CleanupOldRunners(newRunner);
            }
            catch
            {
                if (registered)
                {
                    // Best-effort rollback of a half-installed task; never delete old runners here,
                    // because a still-existing old task may be using them.
                    try
                    {
                        if (next.Mode == SunThemeMode.Custom) _scheduler.DeleteCustom();
                        else _scheduler.DeleteSolar();
                    }
                    catch { }
                }
                if (ambientRegistered)
                {
                    try { _scheduler.DeleteAmbient(); } catch { }
                }
                if (hadAmbient)
                {
                    try { _scheduler.RegisterAmbient(HostPath); } catch { }
                    try { AmbientRuntime.StartHost(HostPath); } catch { }
                }
                else if (wantAmbient)
                {
                    try { _scheduler.DeleteAmbient(); } catch { }
                    try { if (File.Exists(HostPath)) File.Delete(HostPath); } catch { }
                    AmbientRuntime.DeleteLog();
                }
                try { if (File.Exists(newRunner)) File.Delete(newRunner); } catch { }
                try { _scheduler.Refresh(); } catch { }
                throw;
            }

            if (wantAmbient)
            {
                try { AmbientRuntime.StartHost(HostPath); }
                catch (Exception ex)
                {
                    warnings.Add(en
                        ? "The all-display adjuster could not be started now: " + ex.Message +
                          " (it will start at the next sign-in)."
                        : "全显示器调节器未能立即启动：" + ex.Message + "（下次登录时会自动启动）");
                }
            }
            else if (restoreAmbient != null)
            {
                string restoreWarning = AmbientSupport.Restore(restoreAmbient, language);
                if (!string.IsNullOrEmpty(restoreWarning)) warnings.Add(restoreWarning);
            }

            // Immediate one-time theme effect. If this fails, the schedule is still installed and
            // will correct the appearance at the next trigger/logon; report that as a warning.
            try
            {
                PlanPreview nowPlan = PlanBuilder.Build(now, next);
                _theme.ApplyTheme(nowPlan.DesiredLight);
            }
            catch (Exception ex)
            {
                warnings.Add(en
                    ? "The Windows schedule was installed, but applying the theme now failed: " + ex.Message +
                      " (it will retry at the next sign-in or switch time)."
                    : "定时任务已写入系统，但立即切换外观失败：" + ex.Message + "（下次登录或到点时会再次校准）");
            }
            return warnings.Count == 0 ? null : string.Join(" ", warnings.ToArray());
        }

        /// <summary>Removes every SunTheme task, restores the exact appearance from before install, clears state.</summary>
        public string RestoreOriginal(UiLanguage language = UiLanguage.Chinese)
        {
            if (Saved == null || Saved.Backup == null)
                throw new InvalidOperationException(language == UiLanguage.English
                    ? "No original settings backup is available." : "没有可用的原始设置备份。");
            ThemeBackup backup = Saved.Backup;
            AmbientBackup ambient = Saved.AmbientBackup != null ? Saved.AmbientBackup.Clone() : null;
            _scheduler.DeleteAll();
            AmbientRuntime.StopHost(HostPath);
            string warning = AmbientSupport.Restore(ambient, language);
            _theme.RestoreBackup(backup);
            _store.Clear();
            Saved = null;
            CleanupAllRunners();
            return warning;
        }

        /// <summary>Removes every SunTheme task, applies Windows' default light appearance, clears state.</summary>
        public string RestoreDefaultLight(UiLanguage language = UiLanguage.Chinese)
        {
            AmbientBackup ambient = Saved != null && Saved.AmbientBackup != null
                ? Saved.AmbientBackup.Clone() : null;
            _scheduler.DeleteAll();
            AmbientRuntime.StopHost(HostPath);
            string warning = AmbientSupport.Restore(ambient, language);
            _theme.ApplyTheme(true);
            _store.Clear();
            Saved = null;
            CleanupAllRunners();
            return warning;
        }

        private static ThemeBackup CloneBackup(ThemeBackup backup)
        {
            ThemeBackup copy = new ThemeBackup();
            copy.Apps = new ThemeValueBackup { Exists = backup.Apps.Exists, Value = backup.Apps.Value };
            copy.System = new ThemeValueBackup { Exists = backup.System.Exists, Value = backup.System.Value };
            return copy;
        }

        private void CleanupOldRunners(string keepPath)
        {
            try
            {
                if (!Directory.Exists(RunnerDirectory)) return;
                string keepFull = Path.GetFullPath(keepPath);
                foreach (string file in Directory.GetFiles(RunnerDirectory, "runner-*.ps1"))
                {
                    if (!string.Equals(Path.GetFullPath(file), keepFull, StringComparison.OrdinalIgnoreCase))
                        try { File.Delete(file); } catch { }
                }
            }
            catch
            {
                // Old runner files are inert; a failed tidy must not invalidate a working schedule.
            }
        }

        private void CleanupAllRunners()
        {
            try
            {
                if (Directory.Exists(RunnerDirectory)) Directory.Delete(RunnerDirectory, true);
            }
            catch
            {
                // Best effort: the tasks are already gone, so leftover files do nothing.
            }
        }
    }
}
