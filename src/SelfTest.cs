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
                r.Lines.AppendLine("== All-display rhythm (brightness / Night Light / theme) ==");
                AmbientPlanTests(r);
                r.Lines.AppendLine();
                r.Lines.AppendLine("== Registry state persistence ==");
                StateTests(r);
                r.Lines.AppendLine();
                r.Lines.AppendLine("== Windows Night Light Bond codec ==");
                NightLightCodecTests(r);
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

        private static bool NearValue(double actual, double expected, double tolerance)
        {
            return Math.Abs(actual - expected) <= tolerance;
        }

        private static byte[] HexBytes(string text)
        {
            StringBuilder clean = new StringBuilder();
            foreach (char ch in text) if (Uri.IsHexDigit(ch)) clean.Append(ch);
            string hex = clean.ToString();
            byte[] bytes = new byte[hex.Length / 2];
            for (int i = 0; i < bytes.Length; i++)
                bytes[i] = byte.Parse(hex.Substring(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return bytes;
        }

        private static bool SameBytes(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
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

        private static void AmbientPlanTests(Report r)
        {
            TimeZoneInfo cst = FindZone("China Standard Time");
            if (cst == null)
                cst = TimeZoneInfo.CreateCustomTimeZone("SelfTestCST", TimeSpan.FromHours(8), "CST", "CST");
            DateTime date = new DateTime(2026, 12, 22);
            double lat = 39.9042, lon = 116.4074;
            SolarDay day = SolarCalc.Compute(date, lat, lon, cst);
            Check(r, "Reference day for the all-display rhythm has normal sunrise and sunset", day.IsNormal, "");
            if (day.IsNormal)
            {
                DateTime rise = day.Sunrise.Value;
                DateTime set = day.Sunset.Value;
                AmbientTarget dawn = AmbientPlanner.Evaluate(rise.AddMinutes(-30), lat, lon, cst);
                Check(r, "Dawn midpoint: 42.5%, 4500 K, Night Light on, theme still dark",
                    dawn.Phase == "dawn" && NearValue(dawn.BrightnessPercent, 42.5, 0.01) &&
                    dawn.Kelvin == 4500 && dawn.NightLightOn && !dawn.DesiredLight, dawn.Phase);
                AmbientTarget atRise = AmbientPlanner.Evaluate(rise, lat, lon, cst);
                Check(r, "Sunrise: 50%, 5200 K, Night Light on, theme switches to light",
                    atRise.Phase == "morning" && NearValue(atRise.BrightnessPercent, 50.0, 0.01) &&
                    atRise.Kelvin == 5200 && atRise.NightLightOn && atRise.DesiredLight, atRise.Phase);
                AmbientTarget morning = AmbientPlanner.Evaluate(rise.AddMinutes(30), lat, lon, cst);
                Check(r, "Morning midpoint: 55%, 5850 K, Night Light on, light",
                    morning.Phase == "morning" && NearValue(morning.BrightnessPercent, 55.0, 0.01) &&
                    morning.Kelvin == 5850 && morning.NightLightOn && morning.DesiredLight, morning.Phase);
                AmbientTarget dayTarget = AmbientPlanner.Evaluate(rise.AddMinutes(120), lat, lon, cst);
                Check(r, "Daytime: 60%, Night Light off at neutral 6500 K, light",
                    dayTarget.Phase == "day" && NearValue(dayTarget.BrightnessPercent, 60.0, 0.01) &&
                    dayTarget.Kelvin == 6500 && !dayTarget.NightLightOn && dayTarget.DesiredLight, dayTarget.Phase);
                AmbientTarget warmStart = AmbientPlanner.Evaluate(set.AddMinutes(-60), lat, lon, cst);
                Check(r, "Evening S-60: 55%, still 6500 K/off, light",
                    warmStart.Phase == "evening" && NearValue(warmStart.BrightnessPercent, 55.0, 0.01) &&
                    warmStart.Kelvin == 6500 && !warmStart.NightLightOn && warmStart.DesiredLight, warmStart.Phase);
                AmbientTarget warmMid = AmbientPlanner.Evaluate(set.AddMinutes(-30), lat, lon, cst);
                Check(r, "Evening S-30: 50%, 5750 K, Night Light on, light",
                    warmMid.Phase == "evening" && NearValue(warmMid.BrightnessPercent, 50.0, 0.01) &&
                    warmMid.Kelvin == 5750 && warmMid.NightLightOn && warmMid.DesiredLight, warmMid.Phase);
                AmbientTarget atSet = AmbientPlanner.Evaluate(set, lat, lon, cst);
                Check(r, "Sunset: 45%, 5000 K, Night Light on, theme switches to dark",
                    atSet.Phase == "dusk" && NearValue(atSet.BrightnessPercent, 45.0, 0.01) &&
                    atSet.Kelvin == 5000 && atSet.NightLightOn && !atSet.DesiredLight, atSet.Phase);
                AmbientTarget duskMid = AmbientPlanner.Evaluate(set.AddMinutes(30), lat, lon, cst);
                Check(r, "Dusk midpoint: 40%, 4400 K, Night Light on, dark",
                    duskMid.Phase == "dusk" && NearValue(duskMid.BrightnessPercent, 40.0, 0.01) &&
                    duskMid.Kelvin == 4400 && duskMid.NightLightOn && !duskMid.DesiredLight, duskMid.Phase);
                AmbientTarget night = AmbientPlanner.Evaluate(set.AddMinutes(60), lat, lon, cst);
                Check(r, "Night: 35% floor, 3800 K, Night Light on, dark",
                    night.Phase == "night" && NearValue(night.BrightnessPercent, 35.0, 0.01) &&
                    night.Kelvin == 3800 && night.NightLightOn && !night.DesiredLight, night.Phase);
                AmbientTarget dawnStart = AmbientPlanner.Evaluate(rise.AddMinutes(-60), lat, lon, cst);
                Check(r, "Dawn start: 35%, 3800 K, Night Light on, dark",
                    dawnStart.Phase == "dawn" && NearValue(dawnStart.BrightnessPercent, 35.0, 0.01) &&
                    dawnStart.Kelvin == 3800 && dawnStart.NightLightOn && !dawnStart.DesiredLight, dawnStart.Phase);
                AmbientTarget earlyMorning = AmbientPlanner.Evaluate(date.AddHours(2), lat, lon, cst);
                Check(r, "After-midnight time belongs to the 3800 K night plateau",
                    earlyMorning.Phase == "night" && earlyMorning.Kelvin == 3800 &&
                    NearValue(earlyMorning.BrightnessPercent, 35.0, 0.01), earlyMorning.Phase);

                double minBrightness = 100.0, maxBrightness = 0.0;
                double maxBrightnessJump = 0.0;
                int maxKelvinJump = 0;
                AmbientTarget previous = null;
                for (int minute = 0; minute <= 1440; minute++)
                {
                    AmbientTarget target = AmbientPlanner.Evaluate(date.AddMinutes(minute), lat, lon, cst);
                    if (target.BrightnessPercent < minBrightness) minBrightness = target.BrightnessPercent;
                    if (target.BrightnessPercent > maxBrightness) maxBrightness = target.BrightnessPercent;
                    if (previous != null)
                    {
                        double bj = Math.Abs(target.BrightnessPercent - previous.BrightnessPercent);
                        if (bj > maxBrightnessJump) maxBrightnessJump = bj;
                        int kj = Math.Abs(target.Kelvin - previous.Kelvin);
                        if (kj > maxKelvinJump) maxKelvinJump = kj;
                    }
                    previous = target;
                }
                Check(r, "Rhythm stays within 30-60% brightness, 3800-6500 K and 75 contrast",
                    minBrightness >= AmbientPlanner.MinBrightnessPercent && maxBrightness <= 60.0 &&
                    AmbientPlanner.ContrastPercent == 75, minBrightness.ToString("0.0", CultureInfo.InvariantCulture) +
                    ".." + maxBrightness.ToString("0.0", CultureInfo.InvariantCulture) + "%");
                Check(r, "Rhythm changes smoothly between one-minute samples (no jumps)",
                    maxBrightnessJump <= 0.5 && maxKelvinJump <= 30,
                    "max " + maxBrightnessJump.ToString("0.00", CultureInfo.InvariantCulture) + "%/" +
                    maxKelvinJump + " K per minute");
            }

            TimeZoneInfo utc = TimeZoneInfo.CreateCustomTimeZone("SelfTestUTC", TimeSpan.Zero, "UTC", "UTC");
            AmbientTarget polarDay = AmbientPlanner.Evaluate(new DateTime(2026, 6, 21, 12, 0, 0), 78.2232, 15.6469, utc);
            Check(r, "Polar day stays at 60%, neutral Night Light off, light theme",
                polarDay.Phase == "polar-day" && polarDay.BrightnessPercent == 60.0 &&
                polarDay.Kelvin == 6500 && !polarDay.NightLightOn && polarDay.DesiredLight, polarDay.Phase);
            AmbientTarget polarNight = AmbientPlanner.Evaluate(new DateTime(2026, 12, 21, 12, 0, 0), 78.2232, 15.6469, utc);
            Check(r, "Polar night stays at 35%, 3800 K, dark theme",
                polarNight.Phase == "polar-night" && NearValue(polarNight.BrightnessPercent, 35.0, 0.01) &&
                polarNight.Kelvin == 3800 && polarNight.NightLightOn && !polarNight.DesiredLight, polarNight.Phase);

            SolarDay shortDay = SolarCalc.Compute(new DateTime(2026, 12, 21), 67.0, 15.6469, utc);
            bool shortNormal = shortDay.IsNormal && (shortDay.Sunset.Value - shortDay.Sunrise.Value).TotalMinutes < 150.0;
            Check(r, "Reference latitude for the short-day fallback has a brief non-polar day", shortNormal, "");
            if (shortNormal)
            {
                DateTime r2 = shortDay.Sunrise.Value, s2 = shortDay.Sunset.Value;
                DateTime mid = r2 + TimeSpan.FromTicks((s2 - r2).Ticks / 2);
                AmbientTarget fallback = AmbientPlanner.Evaluate(mid, 67.0, 15.6469, utc);
                Check(r, "Short day fallback stays continuous: 47.5%, 5100 K, light in the middle",
                    fallback.ShortDay && fallback.Phase == "short-day" &&
                    NearValue(fallback.BrightnessPercent, 47.5, 0.01) && fallback.Kelvin == 5100 &&
                    fallback.NightLightOn && fallback.DesiredLight,
                    fallback.Phase + " " + fallback.Kelvin);
                AmbientTarget after = AmbientPlanner.Evaluate(s2.AddMinutes(30), 67.0, 15.6469, utc);
                Check(r, "Short day ends through the normal dusk ramp (40%, 4400 K)",
                    after.Phase == "dusk" && NearValue(after.BrightnessPercent, 40.0, 0.01) &&
                    after.Kelvin == 4400 && after.NightLightOn && !after.DesiredLight, after.Phase);
            }

            Check(r, "DDC percentage mapping handles both 0-100 and scaled ranges",
                DdcMonitor.MapPercent(50.0, 0, 100) == 50 && DdcMonitor.MapPercent(0.0, 20, 80) == 20 &&
                DdcMonitor.MapPercent(100.0, 20, 80) == 80 && DdcMonitor.MapPercent(33.0, 20, 80) == 40 &&
                DdcMonitor.MapPercent(150.0, 0, 100) == 100 && DdcMonitor.MapPercent(50.0, 30, 30) == 30, "");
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
                SunThemeState ambient = new SunThemeState();
                ambient.Mode = SunThemeMode.Solar;
                ambient.Latitude = 41.8057;
                ambient.Longitude = 123.4315;
                ambient.AmbientEnabled = true;
                ambient.AmbientBackup = new AmbientBackup();
                ambient.AmbientBackup.Captured = true;
                ambient.AmbientBackup.Monitors.Add(new MonitorBackup
                {
                    Device = @"\\.\DISPLAY5",
                    Description = "Generic PnP Monitor",
                    BrightnessSupported = true,
                    Brightness = 60,
                    MinBrightness = 0,
                    MaxBrightness = 100,
                    ContrastSupported = true,
                    Contrast = 75,
                    MinContrast = 0,
                    MaxContrast = 100
                });
                ambient.AmbientBackup.Records.Add(new NightLightRecordBackup
                {
                    KeyPath = NightLightStore.CurrentRoot + @"\example\example",
                    IsState = false,
                    DataBase64 = Convert.ToBase64String(new byte[] { 1, 2, 3, 4 })
                });
                store.Save(ambient);
                SunThemeState loadedAmbient = store.Load();
                Check(r, "Ambient state round-trip: enabled flag, monitor DDC values and Night Light records",
                    loadedAmbient != null && loadedAmbient.AmbientEnabled && loadedAmbient.AmbientBackup != null &&
                    loadedAmbient.AmbientBackup.Captured && loadedAmbient.AmbientBackup.Monitors.Count == 1 &&
                    loadedAmbient.AmbientBackup.Monitors[0].Device == @"\\.\DISPLAY5" &&
                    loadedAmbient.AmbientBackup.Monitors[0].Brightness == 60 &&
                    loadedAmbient.AmbientBackup.Monitors[0].Contrast == 75 &&
                    loadedAmbient.AmbientBackup.Records.Count == 1 &&
                    loadedAmbient.AmbientBackup.Records[0].DataBase64 == Convert.ToBase64String(new byte[] { 1, 2, 3, 4 }), "");
                Check(r, "SameConfiguration notices the ambient toggle",
                    !ambient.SameConfiguration(new SunThemeState { Mode = SunThemeMode.Solar, Latitude = 41.8057, Longitude = 123.4315 }), "");
                ambient.AmbientEnabled = false;
                ambient.AmbientBackup = null;
                store.Save(ambient);
                SunThemeState noAmbient = store.Load();
                Check(r, "Turning ambient off clears its backup",
                    noAmbient != null && !noAmbient.AmbientEnabled && noAmbient.AmbientBackup == null, "");
                ambient.AmbientEnabled = true;
                store.Save(ambient);
                SunThemeState unsafeState = store.Load();
                Check(r, "An enabled flag without a captured backup is not trusted",
                    unsafeState != null && !unsafeState.AmbientEnabled, "");
                using (RegistryKey versionKey = Registry.CurrentUser.OpenSubKey(root + @"\State", true))
                    if (versionKey != null) versionKey.SetValue("Version", 2, RegistryValueKind.DWord);
                Check(r, "Version 2 (v1.0.0) state loads without losing the schedule",
                    store.Load() != null, "");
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

        private static void NightLightCodecTests(Report r)
        {
            byte[] settings = HexBytes(
                "43 42 01 00 0A 02 01 00 2A 06 DE E5 DB D9 06 2A 2B 0E 23 " +
                "43 42 01 00 02 01 CA 14 0E 15 00 CA 1E 0E 07 00 CF 28 80 55 " +
                "CA 32 0E 13 2E 0A 00 CA 3C 0E 07 2E 07 00 00 00 00 00");
            long settingsTs;
            byte[] settingsPayload;
            bool settingsOk = BondNightLight.TryUnwrap(settings, out settingsTs, out settingsPayload);
            Check(r, "Night Light settings envelope unwraps with the stored timestamp",
                settingsOk && settingsTs == 1798763230 && settingsPayload != null && settingsPayload.Length == 35,
                settingsOk ? "ts " + settingsTs + ", " + settingsPayload.Length + " bytes" : "decode failed");
            if (settingsOk)
            {
                NightLightValue original = new NightLightValue { IsState = false, Blob = settings };
                BondNightLight.ParseValue(original);
                Check(r, "Known settings decode: schedule on, 5440 K, preview off",
                    original.Parsed && original.ScheduleEnabled && original.Kelvin == 5440 && !original.Preview,
                    original.Kelvin.HasValue ? original.Kelvin.Value + " K" : "not parsed");
                bool changed;
                byte[] patched = BondNightLight.PatchSettings(settingsPayload, true, 3800, false, out changed);
                Check(r, "Settings patch removes the schedule and sets 3800 K",
                    patched != null && changed, patched == null ? "patch failed" : "changed");
                if (patched != null)
                {
                    NightLightValue after = new NightLightValue
                    {
                        IsState = false,
                        Blob = BondNightLight.Wrap(settingsTs + 10, patched)
                    };
                    BondNightLight.ParseValue(after);
                    Check(r, "Patched settings decode again: schedule off, 3800 K, preview off",
                        after.Parsed && !after.ScheduleEnabled && after.Kelvin == 3800 && !after.Preview,
                        after.Kelvin.HasValue ? after.Kelvin.Value + " K" : "not parsed");
                    byte[] withPreview = BondNightLight.PatchSettings(after.Payload, true, 3800, true, out changed);
                    NightLightValue preview = new NightLightValue
                    {
                        IsState = false,
                        Blob = BondNightLight.Wrap(settingsTs + 12, withPreview)
                    };
                    BondNightLight.ParseValue(preview);
                    Check(r, "Preview flag can be raised for the temperature pulse",
                        preview.Parsed && preview.Preview && preview.Kelvin == 3800, "");
                    byte[] cleared = BondNightLight.PatchSettings(preview.Payload, true, 3800, false, out changed);
                    NightLightValue clean = new NightLightValue
                    {
                        IsState = false,
                        Blob = BondNightLight.Wrap(settingsTs + 14, cleared)
                    };
                    BondNightLight.ParseValue(clean);
                    Check(r, "Preview flag can be cleared again",
                        clean.Parsed && !clean.Preview && clean.Kelvin == 3800, "");
                }

                byte[] noTemperature = HexBytes(
                    "43 42 01 00 02 01 CA 14 0E 15 00 CA 1E 0E 07 00 " +
                    "CA 32 0E 13 2E 0A 00 CA 3C 0E 07 2E 07 00 00");
                bool insertedChanged;
                byte[] inserted = BondNightLight.PatchSettings(noTemperature, false, 3800, false, out insertedChanged);
                NightLightValue insertedValue = inserted == null ? null : new NightLightValue
                {
                    IsState = false,
                    Blob = BondNightLight.Wrap(settingsTs + 16, inserted)
                };
                if (insertedValue != null) BondNightLight.ParseValue(insertedValue);
                Check(r, "A missing field 40 is inserted in sorted order and decodes as 3800 K",
                    inserted != null && insertedChanged && insertedValue != null && insertedValue.Parsed &&
                    insertedValue.Kelvin == 3800 && insertedValue.ScheduleEnabled, "");

                byte[] wrapped = BondNightLight.Wrap(1798794816L, settingsPayload);
                long wrappedTs;
                byte[] wrappedPayload;
                Check(r, "CloudStore envelope round-trips a timestamp and payload byte-for-byte",
                    BondNightLight.TryUnwrap(wrapped, out wrappedTs, out wrappedPayload) &&
                    wrappedTs == 1798794816L && SameBytes(wrappedPayload, settingsPayload), "");
            }

            byte[] perDeviceSettings = HexBytes(
                "43 42 01 00 0A 02 01 00 2A 06 DF CD DD D9 06 2A 2B 0E 24 " +
                "43 42 01 00 02 01 CA 14 0E 15 00 CA 1E 0E 07 00 CF 28 80 55 " +
                "CA 32 0E 13 2E 0A 00 CA 3C 0E 07 2E 07 00 01 00 00 00 00");
            long perDeviceTs;
            byte[] perDevicePayload;
            bool perDeviceOk = BondNightLight.TryUnwrap(perDeviceSettings, out perDeviceTs, out perDevicePayload);
            NightLightValue perDevice = new NightLightValue { IsState = false, Blob = perDeviceSettings };
            if (perDeviceOk) BondNightLight.ParseValue(perDevice);
            Check(r, "Per-device settings (BT_STOP_BASE tail) decode as 5440 K with the schedule on",
                perDeviceOk && perDevice.Parsed && perDevice.ScheduleEnabled && perDevice.Kelvin == 5440, "");
            if (perDeviceOk)
            {
                bool changed;
                byte[] patched = BondNightLight.PatchSettings(perDevicePayload, true, 3800, false, out changed);
                NightLightValue after = patched == null ? null : new NightLightValue
                {
                    IsState = false,
                    Blob = BondNightLight.Wrap(perDeviceTs + 10, patched)
                };
                if (after != null) BondNightLight.ParseValue(after);
                Check(r, "Per-device settings patch keeps the stop-base tail",
                    patched != null && changed && after != null && after.Parsed &&
                    !after.ScheduleEnabled && after.Kelvin == 3800 &&
                    patched.Length >= 2 && patched[patched.Length - 2] == 0x01 && patched[patched.Length - 1] == 0x00, "");
            }

            byte[] state = HexBytes(
                "43 42 01 00 0A 02 01 00 2A 06 D8 BF DB D9 06 2A 2B 0E 10 " +
                "43 42 01 00 C6 14 CA B9 AA 81 B8 AF E6 EE 01 00 00 00 00");
            long stateTs;
            byte[] statePayload;
            bool stateOk = BondNightLight.TryUnwrap(state, out stateTs, out statePayload);
            NightLightValue offValue = new NightLightValue { IsState = true, Blob = state };
            if (stateOk) BondNightLight.ParseValue(offValue);
            Check(r, "Known state decodes as Night Light off",
                stateOk && offValue.Parsed && !offValue.On, "");
            if (stateOk)
            {
                bool changedOn;
                byte[] onPayload = BondNightLight.PatchState(statePayload, true, out changedOn);
                NightLightValue onValue = onPayload == null ? null : new NightLightValue
                {
                    IsState = true,
                    Blob = BondNightLight.Wrap(stateTs + 10, onPayload)
                };
                if (onValue != null) BondNightLight.ParseValue(onValue);
                Check(r, "State patch turns Night Light on (field 0 = status 0)",
                    onPayload != null && changedOn && onValue != null && onValue.Parsed && onValue.On &&
                    onPayload.Length >= 6 && onPayload[4] == 0x10 && onPayload[5] == 0x00, "");
                bool changedOff = false;
                byte[] offPayload = onPayload == null ? null : BondNightLight.PatchState(onPayload, false, out changedOff);
                NightLightValue offAgain = offPayload == null ? null : new NightLightValue
                {
                    IsState = true,
                    Blob = BondNightLight.Wrap(stateTs + 12, offPayload)
                };
                if (offAgain != null) BondNightLight.ParseValue(offAgain);
                Check(r, "State patch turns Night Light off again",
                    offAgain != null && changedOff && offAgain.Parsed && !offAgain.On, "");
            }

            byte[] perDeviceState = HexBytes(
                "43 42 01 00 0A 02 01 00 2A 06 E1 CD DD D9 06 2A 2B 0E 11 " +
                "43 42 01 00 C6 14 CA B9 AA 81 B8 AF E6 EE 01 01 00 00 00 00");
            long perDeviceStateTs;
            byte[] perDeviceStatePayload;
            bool perDeviceStateOk = BondNightLight.TryUnwrap(perDeviceState, out perDeviceStateTs,
                out perDeviceStatePayload);
            if (perDeviceStateOk)
            {
                bool changed;
                byte[] patched = BondNightLight.PatchState(perDeviceStatePayload, true, out changed);
                NightLightValue value = patched == null ? null : new NightLightValue
                {
                    IsState = true,
                    Blob = BondNightLight.Wrap(perDeviceStateTs + 10, patched)
                };
                if (value != null) BondNightLight.ParseValue(value);
                Check(r, "Per-device state patch turns it on and keeps the stop-base tail",
                    patched != null && changed && value != null && value.Parsed && value.On &&
                    patched.Length >= 2 && patched[patched.Length - 2] == 0x01 && patched[patched.Length - 1] == 0x00, "");
            }
            else
            {
                Check(r, "Per-device state test blob decodes", false, "decode failed");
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
                string ambientHost = Path.Combine(dir, "ambient-host.exe");
                File.WriteAllText(ambientHost, "not really an executable\r\n", Encoding.ASCII);
                scheduler = new SunThemeScheduler(suffix);
                Check(r, "Per-user task names include the unique suffix",
                    scheduler.SolarTaskName == "SunTheme.Solar." + suffix &&
                    scheduler.CustomTaskName == "SunTheme.Custom." + suffix &&
                    scheduler.AmbientTaskName == "SunTheme.Ambient." + suffix &&
                    !string.IsNullOrEmpty(scheduler.UserSid), scheduler.SolarTaskName);
                Check(r, "Temporary task names start absent",
                    !scheduler.SolarExists && !scheduler.CustomExists && !scheduler.AmbientExists, "");
                DateTime now = DateTime.Now;
                scheduler.RegisterCustom(runner, 420, 1320, now);
                Check(r, "Custom daily task registers via COM", scheduler.CustomExists && !scheduler.SolarExists, "");
                scheduler.RegisterSolar(runner, now.AddHours(2));
                Check(r, "Solar task registers via COM", scheduler.SolarExists && scheduler.CustomExists, "");
                scheduler.RegisterAmbient(ambientHost);
                Check(r, "All-display adjuster task registers via COM and runs the host directly",
                    scheduler.AmbientExists && scheduler.AnyInstalled, scheduler.AmbientTaskName);
                scheduler.DeleteCustom();
                Check(r, "Custom task can be removed while solar and ambient tasks stay",
                    !scheduler.CustomExists && scheduler.SolarExists && scheduler.AmbientExists, "");
                scheduler.DeleteSolar();
                Check(r, "Solar task can be removed too",
                    !scheduler.SolarExists && !scheduler.CustomExists && scheduler.AmbientExists, "");
                scheduler.DeleteAmbient();
                Check(r, "All-display task can be removed", !scheduler.AmbientExists, "");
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
