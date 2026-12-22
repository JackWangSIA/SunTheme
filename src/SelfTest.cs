using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Microsoft.Win32;

namespace SunTheme
{
    /// <summary>
    /// Deterministic logic checks: SunTheme.exe --selftest report.txt
    /// Registry checks use only temporary HKCU subtrees; the Task Scheduler check uses two
    /// uniquely suffixed temporary tasks and removes them before returning.
    /// </summary>
    internal static class SelfTest
    {
        private sealed class Report
        {
            public readonly StringBuilder Lines = new StringBuilder();
            public int Passed;
            public int Failed;

            public void Pass(string name, string detail)
            {
                Passed++;
                Lines.Append("[PASS] ").Append(name);
                if (!string.IsNullOrEmpty(detail)) Lines.Append(" — ").Append(detail);
                Lines.AppendLine();
            }

            public void Fail(string name, string detail)
            {
                Failed++;
                Lines.Append("[FAIL] ").Append(name);
                if (!string.IsNullOrEmpty(detail)) Lines.Append(" — ").Append(detail);
                Lines.AppendLine();
            }
        }

        public static int Run(string reportPath)
        {
            Report r = new Report();
            Stopwatch watch = Stopwatch.StartNew();
            r.Lines.AppendLine("SunTheme self-test (scheduled-task edition)");
            r.Lines.AppendLine("Time: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture));
            r.Lines.AppendLine("OS: " + Environment.OSVersion.VersionString + " / .NET " + Environment.Version);
            r.Lines.AppendLine("Local zone: " + TimeZoneInfo.Local.Id);
            r.Lines.AppendLine();
            try
            {
                r.Lines.AppendLine("== Solar calculations vs sunrise-sunset.org reference ==");
                SolarReferenceTests(r);
                r.Lines.AppendLine();
                r.Lines.AppendLine("== Schedule decisions and previews (solar + custom) ==");
                PlanTests(r);
                r.Lines.AppendLine();
                r.Lines.AppendLine("== Registry state persistence ==");
                StateTests(r);
                r.Lines.AppendLine();
                r.Lines.AppendLine("== Theme backup / apply / restore in an isolated HKCU subtree ==");
                ThemeRegistryTests(r);
                r.Lines.AppendLine();
                r.Lines.AppendLine("== Embedded runner template ==");
                RunnerTemplateTests(r);
                r.Lines.AppendLine();
                r.Lines.AppendLine("== Real Task Scheduler COM registration (uniquely suffixed, removed afterwards) ==");
                SchedulerTests(r);
                r.Lines.AppendLine();
                r.Lines.AppendLine("== City names / coordinate helpers ==");
                GeographyTests(r);
                r.Lines.AppendLine();
                r.Lines.AppendLine("== Bilingual UI strings and language preference ==");
                LanguageTests(r);
            }
            catch (Exception ex)
            {
                r.Fail("Selftest aborted by unexpected exception", ex.ToString());
            }
            watch.Stop();
            r.Lines.AppendLine();
            r.Lines.AppendLine(string.Format(CultureInfo.InvariantCulture, "RESULT: {0} passed, {1} failed ({2} ms)",
                r.Passed, r.Failed, watch.ElapsedMilliseconds));
            r.Lines.AppendLine(r.Failed == 0 ? "ALL TESTS PASSED" : "TESTS FAILED");
            try
            {
                string parent = Path.GetDirectoryName(Path.GetFullPath(reportPath));
                if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                File.WriteAllText(reportPath, r.Lines.ToString(), new UTF8Encoding(false));
            }
            catch { return 2; }
            return r.Failed == 0 ? 0 : 1;
        }

        private static void Check(Report r, string name, bool condition, string detail)
        {
            if (condition) r.Pass(name, detail); else r.Fail(name, detail);
        }

        private static void Near(Report r, string name, DateTime? actual, DateTime expected, double toleranceSeconds)
        {
            if (!actual.HasValue) { r.Fail(name, "no value returned"); return; }
            double diff = Math.Abs((actual.Value - expected).TotalSeconds);
            string detail = "actual " + actual.Value.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) +
                            ", reference " + expected.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) +
                            ", diff " + diff.ToString("0.0", CultureInfo.InvariantCulture) + " s";
            Check(r, name, diff <= toleranceSeconds, detail);
        }

        private static TimeZoneInfo FindZone(string id)
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
            catch { return null; }
        }

        private static void SolarReferenceTests(Report r)
        {
            TimeZoneInfo china = FindZone("China Standard Time");
            Check(r, "Windows zone China Standard Time available", china != null, china == null ? "missing" : china.DisplayName);
            if (china == null) return;
            SolarDay bj = SolarCalc.Compute(new DateTime(2026, 12, 22), 39.9042, 116.4074, china);
            Near(r, "Beijing 2026-12-22 sunrise", bj.Sunrise, new DateTime(2026, 12, 22, 7, 32, 35), 150);
            Near(r, "Beijing 2026-12-22 sunset", bj.Sunset, new DateTime(2026, 12, 22, 16, 52, 56), 150);
            Near(r, "Beijing 2026-12-22 solar noon", bj.SolarNoon, new DateTime(2026, 12, 22, 12, 12, 46), 150);
            SolarDay sh = SolarCalc.Compute(new DateTime(2026, 6, 21), 31.2304, 121.4737, china);
            Near(r, "Shanghai 2026-06-21 sunrise", sh.Sunrise, new DateTime(2026, 6, 21, 4, 50, 25), 150);
            Near(r, "Shanghai 2026-06-21 sunset", sh.Sunset, new DateTime(2026, 6, 21, 19, 1, 17), 150);
            TimeZoneInfo uk = FindZone("GMT Standard Time");
            if (uk != null)
            {
                SolarDay lon = SolarCalc.Compute(new DateTime(2026, 6, 21), 51.5074, -0.1278, uk);
                Near(r, "London 2026-06-21 sunrise (BST handled)", lon.Sunrise, new DateTime(2026, 6, 21, 4, 43, 4), 180);
                Near(r, "London 2026-06-21 sunset (BST handled)", lon.Sunset, new DateTime(2026, 6, 21, 21, 21, 36), 180);
            }
            TimeZoneInfo aus = FindZone("AUS Eastern Standard Time");
            if (aus != null)
            {
                SolarDay syd = SolarCalc.Compute(new DateTime(2026, 12, 22), -33.8688, 151.2093, aus);
                Near(r, "Sydney 2026-12-22 sunrise (AEDT handled)", syd.Sunrise, new DateTime(2026, 12, 22, 5, 41, 9), 180);
                Near(r, "Sydney 2026-12-22 sunset (AEDT handled)", syd.Sunset, new DateTime(2026, 12, 22, 20, 5, 52), 180);
            }
            double winter = (bj.Sunset.Value - bj.Sunrise.Value).TotalHours;
            double summer = (sh.Sunset.Value - sh.Sunrise.Value).TotalHours;
            Check(r, "Longer daylight in summer than winter", summer > winter + 3.0,
                summer.ToString("0.00", CultureInfo.InvariantCulture) + " h vs " + winter.ToString("0.00", CultureInfo.InvariantCulture) + " h");
            TimeZoneInfo utc = TimeZoneInfo.CreateCustomTimeZone("SelfTestUTC", TimeSpan.Zero, "UTC", "UTC");
            SolarDay pday = SolarCalc.Compute(new DateTime(2026, 6, 21), 78.2232, 15.6469, utc);
            SolarDay pnight = SolarCalc.Compute(new DateTime(2026, 12, 21), 78.2232, 15.6469, utc);
            Check(r, "Svalbard midnight sun marked as polar day", pday.PolarDay && !pday.IsNormal, "");
            Check(r, "Svalbard polar night marked as polar night", pnight.PolarNight && !pnight.IsNormal, "");
        }

        private static void PlanTests(Report r)
        {
            DateTime date = new DateTime(2026, 12, 22);
            // Solar decision boundaries (local time zone is China Standard Time on this machine).
            double lat = 39.9042, lon = 116.4074;
            SolarDay today = SolarCalc.Compute(date, lat, lon, TimeZoneInfo.Local);
            SolarDay tomorrow = SolarCalc.Compute(date.AddDays(1), lat, lon, TimeZoneInfo.Local);
            ScheduleInfo noonSolar = SolarCalc.Evaluate(date.AddHours(12), lat, lon);
            Check(r, "Solar noon wants light and points to today's sunset",
                noonSolar.DesiredLight && noonSolar.PhaseLabel == "白天" && noonSolar.NextKnown &&
                noonSolar.NextKind == "日落" && noonSolar.NextAt == today.Sunset && !noonSolar.NextIsLight, "");
            ScheduleInfo before = SolarCalc.Evaluate(date.AddHours(5), lat, lon);
            Check(r, "Solar pre-dawn wants dark and points to today's sunrise",
                !before.DesiredLight && before.NextKind == "日出" && before.NextAt == today.Sunrise && before.NextIsLight, "");
            ScheduleInfo after = SolarCalc.Evaluate(date.AddHours(20), lat, lon);
            Check(r, "Solar after sunset points to tomorrow's sunrise",
                !after.DesiredLight && after.NextKind == "日出" && after.NextIsTomorrow &&
                after.NextAt == tomorrow.Sunrise && after.NextIsLight, "");
            ScheduleInfo atRise = SolarCalc.Evaluate(today.Sunrise.Value, lat, lon);
            ScheduleInfo atSet = SolarCalc.Evaluate(today.Sunset.Value, lat, lon);
            Check(r, "Sunrise boundary selects light; sunset boundary selects dark", atRise.DesiredLight && !atSet.DesiredLight, "");
            int mismatch = 0;
            for (int m = 0; m < 1440; m += 7)
            {
                DateTime t = date.AddMinutes(m);
                if (SolarCalc.Evaluate(t, lat, lon).DesiredLight != (t >= today.Sunrise.Value && t < today.Sunset.Value)) mismatch++;
            }
            Check(r, "Every sampled minute matches the sunrise/sunset window", mismatch == 0, mismatch + " mismatches");

            PlanPreview solarPlan = PlanBuilder.Solar(date.AddHours(12), lat, lon);
            Check(r, "Solar preview: one light span, two markers, correct next boundary",
                solarPlan.Valid && solarPlan.IsSolar && !solarPlan.IsPolar && solarPlan.Spans.Count == 1 &&
                solarPlan.Markers.Count == 2 && solarPlan.Markers[0].Label.StartsWith("日出 ") &&
                solarPlan.Markers[1].Label.StartsWith("日落 ") && solarPlan.NextKind == "日落", "");
            PlanPreview polarPlan = PlanBuilder.Solar(new DateTime(2026, 6, 21), 78.2232, 15.6469);
            Check(r, "Solar preview marks polar day", polarPlan.Valid && polarPlan.IsPolar && polarPlan.PolarKind == "极昼" &&
                polarPlan.DesiredLight && polarPlan.Spans.Count == 1, "");

            // Custom daily window: light 07:00-22:00, dark otherwise.
            PlanPreview noon = PlanBuilder.Custom(date.AddHours(12), 7 * 60, 22 * 60);
            Check(r, "Custom noon: light phase with one span and next 深色开始 at 22:00",
                noon.Valid && !noon.IsSolar && noon.DesiredLight && noon.PhaseLabel == "浅色时段" &&
                noon.Spans.Count == 1 && noon.Markers.Count == 2 && noon.NextKnown && noon.NextIsLight == false &&
                noon.NextKind == "深色开始" && noon.NextAt == date.AddHours(22) && !noon.NextIsTomorrow, "");
            PlanPreview customBefore = PlanBuilder.Custom(date.AddHours(6).AddMinutes(59), 420, 1320);
            Check(r, "Custom 06:59: dark, next 浅色开始 at 07:00 today",
                !customBefore.DesiredLight && customBefore.NextKind == "浅色开始" && customBefore.NextIsLight &&
                customBefore.NextAt == date.AddHours(7), "");
            PlanPreview atStart = PlanBuilder.Custom(date.AddHours(7), 420, 1320);
            Check(r, "Custom 07:00 exactly is already light", atStart.DesiredLight && atStart.NextAt == date.AddHours(22), "");
            PlanPreview atEnd = PlanBuilder.Custom(date.AddHours(22), 420, 1320);
            Check(r, "Custom 22:00 exactly is dark and points to tomorrow 07:00",
                !atEnd.DesiredLight && atEnd.NextIsTomorrow && atEnd.NextKind == "浅色开始" &&
                atEnd.NextAt == date.AddDays(1).AddHours(7), "");

            // Overnight window: light from 22:00 through 06:00 next morning.
            PlanPreview late = PlanBuilder.Custom(date.AddHours(23), 1320, 360);
            PlanPreview early = PlanBuilder.Custom(date.AddHours(5), 1320, 360);
            PlanPreview morning = PlanBuilder.Custom(date.AddHours(6), 1320, 360);
            PlanPreview afternoon = PlanBuilder.Custom(date.AddHours(12), 1320, 360);
            Check(r, "Custom overnight 23:00 and 05:00 are light", late.DesiredLight && early.DesiredLight && late.Spans.Count == 2, "");
            Check(r, "Custom overnight 06:00 and 12:00 are dark", !morning.DesiredLight && !afternoon.DesiredLight, "");
            Check(r, "Custom overnight next boundary at 06:00 is dark start",
                !early.NextIsLight && early.NextKind == "深色开始" && early.NextAt == date.AddHours(6), "");
            Check(r, "Custom overnight 23:00 next boundary is tomorrow 06:00",
                !late.NextIsLight && late.NextIsTomorrow && late.NextAt == date.AddDays(1).AddHours(6), "");
            PlanPreview invalid = PlanBuilder.Custom(date.AddHours(12), 420, 420);
            Check(r, "Custom equal start/end is invalid and explains why", !invalid.Valid && !string.IsNullOrEmpty(invalid.ErrorText), invalid.ErrorText);
            Check(r, "Custom phase label and next kinds use the right wording",
                morning.PhaseLabel == "深色时段" && morning.NextKind == "浅色开始", "");

            PlanPreview en = PlanBuilder.Custom(date.AddHours(12), 420, 1320, UiLanguage.English);
            Check(r, "English custom preview labels: phase, markers, next boundary",
                en.PhaseLabel == "Light hours" && en.Markers[0].Label == "Light 07:00" &&
                en.Markers[1].Label == "Dark 22:00" && en.NextKind == "Dark starts" &&
                en.NextIsLight == false, "");
            PlanPreview enSolar = PlanBuilder.Solar(date.AddHours(12), lat, lon, UiLanguage.English);
            Check(r, "English solar preview labels: phase, sunrise/sunset markers, next boundary",
                enSolar.PhaseLabel == "Daytime" && enSolar.Markers[0].Label.StartsWith("Sunrise ") &&
                enSolar.Markers[1].Label.StartsWith("Sunset ") && enSolar.NextKind == "Sunset", "");
            PlanPreview enInvalid = PlanBuilder.Custom(date.AddHours(12), 420, 420, UiLanguage.English);
            Check(r, "English custom invalid message is localized",
                !enInvalid.Valid && enInvalid.ErrorText == "Start and end cannot be the same", enInvalid.ErrorText);
        }

        private static void StateTests(Report r)
        {
            string root = @"Software\SunThemeSelfTest\" + Guid.NewGuid().ToString("N");
            try
            {
                StateStore store = new StateStore(root + @"\State");
                Check(r, "Missing state loads as null", store.Load() == null, "");
                SunThemeState s = new SunThemeState();
                s.Mode = SunThemeMode.Custom;
                s.Latitude = 31.2304;
                s.Longitude = 121.4737;
                s.LocationName = "上海";
                s.LightStartMinutes = 6 * 60 + 30;
                s.LightEndMinutes = 23 * 60 + 15;
                s.Backup = new ThemeBackup();
                s.Backup.Apps = new ThemeValueBackup { Exists = true, Value = 0 };
                s.Backup.System = new ThemeValueBackup { Exists = false, Value = 0 };
                store.Save(s);
                SunThemeState l = store.Load();
                Check(r, "State round-trip: mode, coords, location, custom minutes",
                    l != null && l.Mode == SunThemeMode.Custom && Math.Abs(l.Latitude - 31.2304) < 1e-9 &&
                    Math.Abs(l.Longitude - 121.4737) < 1e-9 && l.LocationName == "上海" &&
                    l.LightStartMinutes == 390 && l.LightEndMinutes == 1395, "");
                Check(r, "State round-trip: backup existence and values",
                    l.Backup != null && l.Backup.Apps.Exists && l.Backup.Apps.Value == 0 && !l.Backup.System.Exists, "");
                l.Backup = null;
                store.Save(l);
                SunThemeState l2 = store.Load();
                Check(r, "Saving without backup clears backup fields", l2 != null && l2.Backup == null, "");
                SunThemeState customA = new SunThemeState { Mode = SunThemeMode.Custom, LightStartMinutes = 420, LightEndMinutes = 1320 };
                SunThemeState customB = new SunThemeState { Mode = SunThemeMode.Custom, LightStartMinutes = 420, LightEndMinutes = 1321 };
                SunThemeState solarA = new SunThemeState { Mode = SunThemeMode.Solar, Latitude = 31.2304, Longitude = 121.4737 };
                SunThemeState solarB = new SunThemeState { Mode = SunThemeMode.Solar, Latitude = 31.2305, Longitude = 121.4737 };
                Check(r, "SameConfiguration distinguishes changed custom window / location / mode",
                    customA.SameConfiguration(customA.Clone()) && !customA.SameConfiguration(customB) &&
                    solarA.SameConfiguration(solarA.Clone()) && !solarA.SameConfiguration(solarB) &&
                    !customA.SameConfiguration(solarA), "");
                store.Clear();
                Check(r, "State Clear removes the key", store.Load() == null, "");
            }
            catch (Exception ex)
            {
                r.Fail("State test threw", ex.ToString());
            }
            finally
            {
                try { Registry.CurrentUser.DeleteSubKeyTree(root, false); } catch { }
                try
                {
                    using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\SunThemeSelfTest", false))
                        if (k != null && k.SubKeyCount == 0 && k.ValueCount == 0) Registry.CurrentUser.DeleteSubKey(@"Software\SunThemeSelfTest", false);
                }
                catch { }
            }
        }

        private static void ThemeRegistryTests(Report r)
        {
            string root = @"Software\SunThemeSelfTest\" + Guid.NewGuid().ToString("N");
            string personalize = root + @"\Personalize";
            try
            {
                using (Registry.CurrentUser.CreateSubKey(personalize)) { }
                ThemeService service = new ThemeService(personalize, false);
                ThemeBackup missing = service.CaptureBackup();
                Check(r, "Capture marks both values absent", !missing.Apps.Exists && !missing.System.Exists, "");
                service.ApplyTheme(false);
                ThemeSnapshot dark = service.ReadSnapshot();
                Check(r, "Apply dark writes both values", dark.IsDark &&
                    ReadDword(personalize, "AppsUseLightTheme") == 0 && ReadDword(personalize, "SystemUsesLightTheme") == 0, "");
                service.ApplyTheme(true);
                ThemeSnapshot light = service.ReadSnapshot();
                Check(r, "Apply light writes both values", light.IsLight &&
                    ReadDword(personalize, "AppsUseLightTheme") == 1 && ReadDword(personalize, "SystemUsesLightTheme") == 1, "");
                service.RestoreBackup(missing);
                Check(r, "Restore removes values that did not exist originally",
                    !ValueExists(personalize, "AppsUseLightTheme") && !ValueExists(personalize, "SystemUsesLightTheme"), "");
                Check(r, "Missing values resolve to Windows default light", service.ReadSnapshot().IsLight, "");

                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(personalize, true))
                {
                    key.SetValue("AppsUseLightTheme", 0, RegistryValueKind.DWord);
                    key.SetValue("SystemUsesLightTheme", 1, RegistryValueKind.DWord);
                    key.SetValue("ColorPrevalence", 1, RegistryValueKind.DWord);
                }
                ThemeBackup mixed = service.CaptureBackup();
                Check(r, "Mixed original values are captured individually",
                    mixed.Apps.Exists && mixed.Apps.Value == 0 && mixed.System.Exists && mixed.System.Value == 1, "");
                Check(r, "Mixed original reads as 混合模式", service.ReadSnapshot().Label == "混合模式", service.ReadSnapshot().Label);
                service.ApplyTheme(false);
                service.ApplyTheme(true);
                Check(r, "Apply overrides a mixed state consistently", service.ReadSnapshot().IsLight, "");
                service.RestoreBackup(mixed);
                Check(r, "Restore returns mixed original: apps dark, system light",
                    ReadDword(personalize, "AppsUseLightTheme") == 0 && ReadDword(personalize, "SystemUsesLightTheme") == 1 &&
                    service.ReadSnapshot().Label == "混合模式", "");
                Check(r, "Unrelated ColorPrevalence value is untouched", ReadDword(personalize, "ColorPrevalence") == 1, "");

                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(personalize, true))
                {
                    key.SetValue("AppsUseLightTheme", 0, RegistryValueKind.DWord);
                    key.DeleteValue("SystemUsesLightTheme", false);
                }
                ThemeBackup partial = service.CaptureBackup();
                Check(r, "Capture distinguishes present and missing individual values",
                    partial.Apps.Exists && partial.Apps.Value == 0 && !partial.System.Exists, "");
                service.ApplyTheme(true);
                service.RestoreBackup(partial);
                Check(r, "Restore keeps present value and removes missing one",
                    ReadDword(personalize, "AppsUseLightTheme") == 0 && !ValueExists(personalize, "SystemUsesLightTheme"), "");
            }
            catch (Exception ex)
            {
                r.Fail("Theme registry test threw", ex.ToString());
            }
            finally
            {
                try { Registry.CurrentUser.DeleteSubKeyTree(root, false); } catch { }
                try
                {
                    using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\SunThemeSelfTest", false))
                        if (k != null && k.SubKeyCount == 0 && k.ValueCount == 0) Registry.CurrentUser.DeleteSubKey(@"Software\SunThemeSelfTest", false);
                }
                catch { }
            }
        }

        private static void RunnerTemplateTests(Report r)
        {
            try
            {
                string template = RunnerScriptFactory.Template;
                Check(r, "Embedded runner template is present", template != null && template.Length > 1000,
                    template == null ? "null" : template.Length + " chars");
                SunThemeState s = new SunThemeState();
                s.Mode = SunThemeMode.Solar;
                s.Latitude = 31.2304;
                s.Longitude = 121.4737;
                string solar = RunnerScriptFactory.Build(s, "SunTheme.Solar.Test-Suffix");
                Check(r, "Solar runner fills every placeholder",
                    !solar.Contains("__") && solar.Contains("$Mode = 'Solar'") &&
                    solar.Contains("$Latitude = 31.2304") && solar.Contains("$Longitude = 121.4737") &&
                    solar.Contains("$TaskName = 'SunTheme.Solar.Test-Suffix'"), "");
                s.Mode = SunThemeMode.Custom;
                s.LightStartMinutes = 390;
                s.LightEndMinutes = 1395;
                string custom = RunnerScriptFactory.Build(s, "SunTheme.Custom.Test-Suffix");
                Check(r, "Custom runner fills every placeholder",
                    !custom.Contains("__") && custom.Contains("$Mode = 'Custom'") &&
                    custom.Contains("$LightStart = 390") && custom.Contains("$LightEnd = 1395"), "");
                bool ascii = true;
                foreach (char ch in template) if (ch > 127) ascii = false;
                Check(r, "Runner template is pure ASCII (safe for Windows PowerShell 5.1)", ascii, "");
                Check(r, "Runner self-reschedules by updating its own triggers",
                    template.Contains("Set-ScheduledTask") && template.Contains("New-ScheduledTaskTrigger") &&
                    template.Contains("ImmersiveColorSet") && template.Contains("Get-SolarDecision") &&
                    template.Contains("Get-CustomDecision"), "");
            }
            catch (Exception ex)
            {
                r.Fail("Runner template test threw", ex.ToString());
            }
        }

        private static void SchedulerTests(Report r)
        {
            string suffix = "SelfTest-" + Guid.NewGuid().ToString("N").Substring(0, 10);
            string dir = Path.Combine(Path.GetTempPath(), "SunThemeSchedulerTest-" + Guid.NewGuid().ToString("N"));
            SunThemeScheduler scheduler = null;
            try
            {
                Directory.CreateDirectory(dir);
                string runner = Path.Combine(dir, "runner-test.ps1");
                File.WriteAllText(runner, "exit 0\r\n", Encoding.ASCII);
                scheduler = new SunThemeScheduler(suffix);
                Check(r, "Per-user task names include the unique suffix",
                    scheduler.SolarTaskName == "SunTheme.Solar." + suffix &&
                    scheduler.CustomTaskName == "SunTheme.Custom." + suffix &&
                    !string.IsNullOrEmpty(scheduler.UserSid), scheduler.SolarTaskName);
                Check(r, "Temporary task names start absent", !scheduler.SolarExists && !scheduler.CustomExists, "");
                DateTime now = DateTime.Now;
                scheduler.RegisterCustom(runner, 420, 1320, now);
                Check(r, "Custom daily task registers via COM", scheduler.CustomExists && !scheduler.SolarExists, "");
                scheduler.RegisterSolar(runner, now.AddHours(2));
                Check(r, "Solar task registers via COM", scheduler.SolarExists && scheduler.CustomExists, "");
                scheduler.DeleteCustom();
                Check(r, "Custom task can be removed while solar task stays", !scheduler.CustomExists && scheduler.SolarExists, "");
                scheduler.DeleteSolar();
                Check(r, "Solar task can be removed too", !scheduler.SolarExists && !scheduler.CustomExists, "");
                scheduler.Refresh();
                Check(r, "Refresh after deletion reports nothing installed", !scheduler.AnyInstalled, "");
            }
            catch (Exception ex)
            {
                r.Fail("Task Scheduler COM test threw", ex.ToString());
            }
            finally
            {
                try { if (scheduler != null) scheduler.DeleteAll(); } catch { }
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        private static void GeographyTests(Report r)
        {
            Check(r, "At least 50 built-in cities", GeoLocator.Cities.Length >= 50, GeoLocator.Cities.Length + " cities");
            Check(r, "Translate Shanghai/Xi'an/Hong Kong/北京市",
                GeoLocator.TranslateCity("Shanghai") == "上海" && GeoLocator.TranslateCity("Xi'an") == "西安" &&
                GeoLocator.TranslateCity("Hong Kong") == "香港" && GeoLocator.TranslateCity("北京市") == "北京", "");
            Check(r, "Unknown city name stays unknown", GeoLocator.TranslateCity("Atlantis") == null, "");
            CityInfo nearest = GeoLocator.FindNearest(31.2304, 121.4737, 160);
            Check(r, "Nearest city to Shanghai coordinates is Shanghai", nearest != null && nearest.Name == "上海",
                nearest == null ? "null" : nearest.Name);
            Check(r, "Friendly name for a non-China city", GeoLocator.FriendlyName("Singapore", "Singapore", "SG", 1.28, 103.85) == "新加坡", "");
            bool rangesOk = true;
            foreach (CityInfo c in GeoLocator.Cities)
                if (c.Latitude < -90 || c.Latitude > 90 || c.Longitude < -180 || c.Longitude > 180) rangesOk = false;
            Check(r, "All city coordinates are in valid ranges", rangesOk, "");
        }

        private static void LanguageTests(Report r)
        {
            Check(r, "English location names: built-in city, foreign city, nearby, custom",
                GeoLocator.LocalizeLocationName("上海", UiLanguage.English) == "Shanghai" &&
                GeoLocator.LocalizeLocationName("新加坡", UiLanguage.English) == "Singapore" &&
                GeoLocator.LocalizeLocationName("上海附近", UiLanguage.English) == "Near Shanghai" &&
                GeoLocator.LocalizeLocationName("自定义位置", UiLanguage.English) == "Custom location", "");
            Check(r, "Chinese location names translate English stored names back",
                GeoLocator.LocalizeLocationName("Shanghai", UiLanguage.Chinese) == "上海" &&
                GeoLocator.LocalizeLocationName("Singapore", UiLanguage.Chinese) == "新加坡", "");
            string root = @"Software\SunThemeSelfTest\" + Guid.NewGuid().ToString("N");
            try
            {
                LanguagePreference pref = new LanguagePreference(root + @"\UI");
                Check(r, "Language preference defaults to Chinese when absent", pref.Load() == UiLanguage.Chinese, "");
                pref.Save(UiLanguage.English);
                LanguagePreference reader = new LanguagePreference(root + @"\UI");
                Check(r, "Language preference persists English and reloads it", reader.Load() == UiLanguage.English, "");
                pref.Save(UiLanguage.Chinese);
                Check(r, "Language preference persists Chinese again", reader.Load() == UiLanguage.Chinese, "");
            }
            catch (Exception ex)
            {
                r.Fail("Language preference test threw", ex.ToString());
            }
            finally
            {
                try { Registry.CurrentUser.DeleteSubKeyTree(root, false); } catch { }
                try
                {
                    using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\SunThemeSelfTest", false))
                        if (k != null && k.SubKeyCount == 0 && k.ValueCount == 0) Registry.CurrentUser.DeleteSubKey(@"Software\SunThemeSelfTest", false);
                }
                catch { }
            }
        }

        private static bool ValueExists(string path, string name)
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(path, false))
            {
                if (key == null) return false;
                return key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames) != null;
            }
        }

        private static int ReadDword(string path, string name)
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(path, false))
            {
                if (key == null) return -1;
                object raw = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                if (raw == null) return -1;
                return Convert.ToInt32(raw, CultureInfo.InvariantCulture);
            }
        }
    }
}
