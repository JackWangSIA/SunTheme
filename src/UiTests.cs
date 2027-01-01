using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace SunTheme
{
    /// <summary>
    /// Off-screen UI state-machine + rendered image checks. Uses the real MainForm and real Task
    /// Scheduler COM calls, but every registry read/write goes to temporary HKCU subtrees, task
    /// names carry a test-only suffix, and test tasks are removed before returning.
    /// Invoked with: SunTheme.exe --uishot &lt;output-directory&gt;
    /// </summary>
    internal static class UiTests
    {
        private static readonly List<string> Report = new List<string>();
        private static int _passed;
        private static int _failed;

        private static void Check(string name, bool condition, string detail)
        {
            if (condition) { _passed++; Report.Add("[PASS] " + name + (detail == "" ? "" : " — " + detail)); }
            else { _failed++; Report.Add("[FAIL] " + name + (detail == "" ? "" : " — " + detail)); }
        }

        private static object Field(object instance, string name)
        {
            FieldInfo fi = instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            if (fi == null) throw new InvalidOperationException("Field not found: " + name);
            return fi.GetValue(instance);
        }

        private static void SetField(object instance, string name, object value)
        {
            FieldInfo fi = instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            if (fi == null) throw new InvalidOperationException("Field not found: " + name);
            fi.SetValue(instance, value);
        }

        private static void Pump(int milliseconds)
        {
            Stopwatch sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < milliseconds)
            {
                Application.DoEvents();
                Thread.Sleep(15);
            }
            Application.DoEvents();
        }

        private static void Shot(Control control, string path)
        {
            Application.DoEvents();
            using (Bitmap bmp = new Bitmap(control.Width, control.Height, PixelFormat.Format32bppArgb))
            {
                control.DrawToBitmap(bmp, new Rectangle(0, 0, control.Width, control.Height));
                bmp.Save(path, ImageFormat.Png);
            }
        }

        private static void MoveOffscreen(Form form)
        {
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(-7000, -7000);
            form.ShowInTaskbar = false;
        }

        private static int ReadDword(string path, string name)
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(path, false))
            {
                if (key == null) return -999;
                object raw = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                if (raw == null) return -999;
                return Convert.ToInt32(raw, CultureInfo.InvariantCulture);
            }
        }

        private static string ReadString(string path, string name)
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(path, false))
            {
                if (key == null) return null;
                return key.GetValue(name) as string;
            }
        }

        public static int Run(string outDir)
        {
            Directory.CreateDirectory(outDir);
            string reportPath = Path.Combine(outDir, "ui_report.txt");
            string root = @"Software\SunThemeUiTest\" + Guid.NewGuid().ToString("N");
            string stateKey = root + @"\State";
            string personalize = root + @"\Personalize";
            string languageKey = root + @"\UI";
            string runnerDir = Path.Combine(Path.GetTempPath(), "SunThemeUiRunners-" + Guid.NewGuid().ToString("N"));
            string suffix = "UiTest-" + Guid.NewGuid().ToString("N").Substring(0, 10);
            SunThemeScheduler scheduler = null;
            MainForm form = null;
            Report.Clear();
            _passed = 0;
            _failed = 0;
            Report.Add("SunTheme off-screen UI + real Task Scheduler registration test");
            Report.Add("Time: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture));
            Report.Add("Output: " + outDir);
            Report.Add("");

            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                const double lat = 31.2304, lon = 121.4737;
                ThemeService theme = new ThemeService(personalize, false);
                bool solarNowLight = PlanBuilder.Solar(DateTime.Now, lat, lon).DesiredLight;
                int initialValue = solarNowLight ? 0 : 1; // start opposite so installation must make a visible change
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(personalize))
                {
                    key.SetValue("AppsUseLightTheme", initialValue, RegistryValueKind.DWord);
                    key.SetValue("SystemUsesLightTheme", initialValue, RegistryValueKind.DWord);
                    key.SetValue("ColorPrevalence", 1, RegistryValueKind.DWord);
                }

                StateStore store = new StateStore(stateKey);
                SunThemeState seed = new SunThemeState();
                seed.Mode = SunThemeMode.Solar;
                seed.Latitude = lat;
                seed.Longitude = lon;
                seed.LocationName = "上海";
                store.Save(seed);
                scheduler = new SunThemeScheduler(suffix);
                Check("Test scheduler names carry a unique suffix", scheduler.SolarTaskName.EndsWith(suffix) &&
                    scheduler.CustomTaskName.EndsWith(suffix) && !scheduler.AnyInstalled, suffix);
                ScheduleInstaller installer = new ScheduleInstaller(store, scheduler, theme, runnerDir);
                form = new MainForm(installer, languageKey);
                form.SuppressMessageBoxes = true;
                MoveOffscreen(form);
                form.Show();
                Pump(350);

                double scale = form.DeviceDpi / 96.0;
                Size expectedClient = new Size((int)Math.Round(560 * scale), (int)Math.Round(916 * scale));
                Check("Main window is exactly 560x916 logical pixels, scaled for DPI",
                    form.ClientSize == expectedClient && form.Width == expectedClient.Width && form.Height == expectedClient.Height,
                    form.Width + "x" + form.Height + " px, client " + form.ClientSize + ", scale " + scale.ToString("0.000"));

                Button install = (Button)Field(form, "_btnInstall");
                Button restore = (Button)Field(form, "_btnRestore");
                Button light = (Button)Field(form, "_btnLight");
                Button modeSolar = (Button)Field(form, "_btnModeSolar");
                Button modeCustom = (Button)Field(form, "_btnModeCustom");
                Button ambient = (Button)Field(form, "_btnAmbient");
                LinkButton locationLink = (LinkButton)Field(form, "_btnLocation");
                DateTimePicker timeStart = (DateTimePicker)Field(form, "_timeStart");
                DateTimePicker timeEnd = (DateTimePicker)Field(form, "_timeEnd");
                Button langZh = (Button)Field(form, "_btnLangZh");
                Button langEn = (Button)Field(form, "_btnLangEn");

                ThemeSnapshot initial = theme.ReadSnapshot();
                Check("Idle: initial theme shown; no task yet; install button offered",
                    initial.IsLight == (initialValue == 1) && !scheduler.AnyInstalled && install.Enabled &&
                    install.Text == "写入系统定时任务" && !restore.Enabled && light.Enabled,
                    initial.Label + " / " + install.Text);
                Check("Idle: solar mode selected with location link",
                    modeSolar.Enabled && modeCustom.Enabled && locationLink.Visible && locationLink.Text == "更改" &&
                    !timeStart.Visible && !timeEnd.Visible, "link=" + locationLink.Text);
                Check("Ambient toggle: present, enabled and off by default in solar mode",
                    ambient.Visible && ambient.Enabled && ambient.Text == "关闭" &&
                    !(bool)Field(form, "_ambientChoice") && !scheduler.AmbientExists &&
                    !((SunThemeState)CallPrivate(form, "MakeDraft")).AmbientEnabled, ambient.Text);
                Shot(form, Path.Combine(outDir, "01_solar_idle.png"));
                ambient.PerformClick();
                Pump(140);
                Check("Ambient toggle: arming the draft creates no task and touches no display",
                    (bool)Field(form, "_ambientChoice") && ambient.Text == "开启" &&
                    ((SunThemeState)CallPrivate(form, "MakeDraft")).AmbientEnabled &&
                    !scheduler.AmbientExists &&
                    ((string)Field(form, "_installDescription")).Contains("轻量调节器"),
                    ambient.Text + " / " + (string)Field(form, "_installDescription"));
                Shot(form, Path.Combine(outDir, "14_solar_ambient_armed.png"));
                ambient.PerformClick();
                Pump(140);
                Check("Ambient toggle: clicking again returns to the zero-background draft",
                    !(bool)Field(form, "_ambientChoice") && ambient.Text == "关闭" &&
                    !((SunThemeState)CallPrivate(form, "MakeDraft")).AmbientEnabled, ambient.Text);
                Check("Language: a fresh profile starts in Chinese with no saved preference yet",
                    (UiLanguage)Field(form, "_language") == UiLanguage.Chinese &&
                    ReadString(languageKey, "Language") == null, "");

                // ---- Install the solar schedule ----
                install.PerformClick();
                Pump(450);
                if (!string.IsNullOrEmpty(form.LastUiError)) throw new InvalidOperationException("Install failed: " + form.LastUiError);
                string[] runners = Directory.Exists(runnerDir) ? Directory.GetFiles(runnerDir, "runner-*.ps1") : new string[0];
                string solarScript = runners.Length == 1 ? File.ReadAllText(runners[0], Encoding.UTF8) : "";
                Check("Solar install: real per-user task exists, custom task does not",
                    scheduler.SolarExists && !scheduler.CustomExists, scheduler.SolarTaskName);
                Check("Solar install: exactly one readable runner file with solar parameters and correct task name",
                    runners.Length == 1 && solarScript.Contains("$Mode = 'Solar'") &&
                    solarScript.Contains("$Latitude = 31.2304") && solarScript.Contains("$Longitude = 121.4737") &&
                    solarScript.Contains("$TaskName = '" + scheduler.SolarTaskName + "'"), runners.Length + " file(s)");
                Check("Solar install: theme changed immediately to daytime decision",
                    theme.ReadSnapshot().IsLight == solarNowLight, theme.ReadSnapshot().Label);
                Check("Solar install: original values captured before writing",
                    installer.Saved != null && installer.Saved.Backup != null &&
                    installer.Saved.Backup.Apps.Exists && installer.Saved.Backup.Apps.Value == initialValue &&
                    installer.Saved.Backup.System.Exists && installer.Saved.Backup.System.Value == initialValue, "");
                Check("Solar install: unrelated registry value untouched", ReadDword(personalize, "ColorPrevalence") == 1, "");
                Check("Solar install: UI becomes 'written' state with success notice",
                    install.Text == "系统定时已写入" && install.Enabled &&
                    installer.SavedMatches((SunThemeState)CallPrivate(form, "MakeDraft")) &&
                    Field(form, "_notice") != null &&
                    ((string)Field(form, "_installDescription")).Contains("可以关闭并删除"), install.Text);
                Check("Solar install: restore-original becomes available", restore.Enabled, "");
                Shot(form, Path.Combine(outDir, "02_solar_installed.png"));

                langEn.PerformClick();
                Pump(200);
                Check("Language: switching to English while installed updates dynamic installed state",
                    install.Text == "Schedule installed" &&
                      ((string)Field(form, "_installDescription")).Contains("Saved in Windows Task Scheduler") &&
                      modeSolar.Text == "Sunrise & sunset" && restore.Enabled &&
                      ambient.Text == "Off" && ambient.Enabled &&
                      ((string)Field(form, "_notice")) == null, install.Text);
                Shot(form, Path.Combine(outDir, "13_english_installed.png"));
                langZh.PerformClick();
                Pump(200);
                Check("Language: switching back to Chinese keeps the installed task and Chinese status",
                    install.Text == "系统定时已写入" && restore.Enabled &&
                    ((string)Field(form, "_installDescription")).Contains("可以关闭并删除"), install.Text);

                // ---- Switch to a custom daily window ----
                modeCustom.PerformClick();
                Pump(180);
                Check("Custom tab: time pickers appear and preview belongs to the custom plan",
                    timeStart.Visible && timeEnd.Visible && locationLink.Visible == false &&
                    ((PlanPreview)Field(form, "_plan")).IsSolar == false && install.Text == "更新系统定时任务",
                    install.Text);
                Check("Ambient toggle: disabled in custom-hours mode",
                    !ambient.Enabled && ambient.Text == "仅日出日落" &&
                    !((SunThemeState)CallPrivate(form, "MakeDraft")).AmbientEnabled, ambient.Text);
                Shot(form, Path.Combine(outDir, "03_custom_edit.png"));

                timeStart.Value = new DateTime(2000, 1, 1, 6, 30, 0);
                Pump(80);
                timeEnd.Value = new DateTime(2000, 1, 1, 23, 15, 0);
                Pump(180);
                PlanPreview customPlan = (PlanPreview)Field(form, "_plan");
                Check("Custom pickers update preview to 06:30–23:15",
                    (int)Field(form, "_startMinutes") == 390 && (int)Field(form, "_endMinutes") == 1395 &&
                    customPlan.Markers[0].Label == "浅色 06:30" && customPlan.Markers[1].Label == "深色 23:15" &&
                    customPlan.NextKind == "深色开始", customPlan.NextKind);

                install.PerformClick();
                Pump(450);
                if (!string.IsNullOrEmpty(form.LastUiError)) throw new InvalidOperationException("Custom install failed: " + form.LastUiError);
                runners = Directory.Exists(runnerDir) ? Directory.GetFiles(runnerDir, "runner-*.ps1") : new string[0];
                string customScript = runners.Length == 1 ? File.ReadAllText(runners[0], Encoding.UTF8) : "";
                Check("Custom install replaces the solar task with the custom task",
                    scheduler.CustomExists && !scheduler.SolarExists &&
                    installer.Saved.Mode == SunThemeMode.Custom && installer.Saved.LightStartMinutes == 390 &&
                    installer.Saved.LightEndMinutes == 1395, scheduler.CustomTaskName);
                Check("Custom install: old runner removed; new file has custom parameters",
                    runners.Length == 1 && customScript.Contains("$Mode = 'Custom'") &&
                    customScript.Contains("$LightStart = 390") && customScript.Contains("$LightEnd = 1395") &&
                    customScript.Contains("$TaskName = '" + scheduler.CustomTaskName + "'"), runners.Length + " file(s)");
                Check("Custom install: backup captured on first install is preserved across updates",
                    installer.Saved.Backup != null && installer.Saved.Backup.Apps.Value == initialValue, "");
                Check("Custom install: immediate theme follows current window", theme.ReadSnapshot().IsLight ==
                    PlanBuilder.Custom(DateTime.Now, 390, 1395).DesiredLight, theme.ReadSnapshot().Label);
                Check("Custom install: UI shows written state", install.Text == "系统定时已写入" && restore.Enabled, install.Text);
                Shot(form, Path.Combine(outDir, "04_custom_installed.png"));

                // ---- Update back to solar: mode switch shows update is needed until clicked ----
                modeSolar.PerformClick();
                Pump(140);
                Check("Switching installed mode back to solar marks draft as not yet written",
                    install.Text == "更新系统定时任务" && ((string)Field(form, "_installDescription")).Contains("尚未写入"), install.Text);
                install.PerformClick();
                Pump(450);
                if (!string.IsNullOrEmpty(form.LastUiError)) throw new InvalidOperationException("Solar update failed: " + form.LastUiError);
                Check("Updating back to solar swaps tasks and keeps exactly one runner file",
                    scheduler.SolarExists && !scheduler.CustomExists &&
                    Directory.GetFiles(runnerDir, "runner-*.ps1").Length == 1 &&
                    installer.Saved.Mode == SunThemeMode.Solar && install.Text == "系统定时已写入", install.Text);

                // ---- Restore original ----
                restore.PerformClick();
                Pump(280);
                if (!string.IsNullOrEmpty(form.LastUiError)) throw new InvalidOperationException("Restore failed: " + form.LastUiError);
                Check("Restore original: tasks removed, state cleared, runner directory removed",
                    !scheduler.AnyInstalled && store.Load() == null && !Directory.Exists(runnerDir), "");
                Check("Restore original: both original registry values restored exactly",
                    ReadDword(personalize, "AppsUseLightTheme") == initialValue &&
                    ReadDword(personalize, "SystemUsesLightTheme") == initialValue &&
                    ReadDword(personalize, "ColorPrevalence") == 1, "");
                Check("Restore original: UI back to idle with notice; restore button disabled",
                    install.Text == "写入系统定时任务" && install.Enabled && !restore.Enabled &&
                    ((ThemeSnapshot)Field(form, "_snapshot")).IsLight == (initialValue == 1) &&
                    Field(form, "_notice") != null, install.Text);
                Shot(form, Path.Combine(outDir, "05_restored.png"));

                // ---- Language toggle: default Chinese, switch to English, back to Chinese ----
                Check("Language: Chinese active again with saved Chinese preference and visible 中文 / EN toggle",
                    (UiLanguage)Field(form, "_language") == UiLanguage.Chinese &&
                    langZh.Text == "中文" && langEn.Text == "EN" &&
                    ReadString(languageKey, "Language") == "zh-CN" &&
                    modeSolar.Text == "日出日落" && modeCustom.Text == "自定义时段", "saved=zh-CN");
                langEn.PerformClick();
                Pump(220);
                Check("Language: EN toggle switches all main controls and the saved preference",
                    (UiLanguage)Field(form, "_language") == UiLanguage.English &&
                    install.Text == "Install Windows schedule" && modeSolar.Text == "Sunrise & sunset" &&
                    modeCustom.Text == "Custom hours" && restore.Text == "Restore original" &&
                      light.Text == "Windows default light" &&
                      ambient.Text == "Off" && ambient.Enabled &&
                      ((string)Field(form, "_installDescription")).Contains("Set it once") &&
                    form.Text.StartsWith("SunTheme · Hand") &&
                    ReadString(languageKey, "Language") == "en", form.Text);
                PlanPreview englishSolar = (PlanPreview)Field(form, "_plan");
                Check("Language: solar preview labels become English",
                    englishSolar != null && englishSolar.PhaseLabel != null && englishSolar.Markers.Count == 2 &&
                    englishSolar.Markers[0].Label.StartsWith("Sunrise ") && englishSolar.Markers[1].Label.StartsWith("Sunset "),
                    englishSolar == null ? "no plan" : englishSolar.Markers[0].Label);
                Shot(form, Path.Combine(outDir, "10_english_idle.png"));
                ambient.PerformClick();
                Pump(140);
                Check("Ambient toggle: English armed state explains the light background adjuster",
                    (bool)Field(form, "_ambientChoice") && ambient.Text == "On" &&
                    ((string)Field(form, "_installDescription")).Contains("light adjuster") &&
                    !scheduler.AmbientExists, ambient.Text + " / " + (string)Field(form, "_installDescription"));
                Shot(form, Path.Combine(outDir, "15_english_ambient_armed.png"));
                ambient.PerformClick();
                Pump(140);
                Check("Ambient toggle: English toggle can be turned back off before installing",
                    !(bool)Field(form, "_ambientChoice") && ambient.Text == "Off" &&
                    !scheduler.AmbientExists, ambient.Text);

                modeCustom.PerformClick();
                Pump(180);
                PlanPreview englishCustom = (PlanPreview)Field(form, "_plan");
                Check("Language: English custom tab shows English plan labels and controls",
                      (UiLanguage)Field(form, "_language") == UiLanguage.English && timeStart.Visible &&
                      englishCustom != null && !englishCustom.IsSolar &&
                      ambient.Text == "Solar only" && !ambient.Enabled &&
                    englishCustom.Markers[0].Label == "Light 06:30" &&
                    englishCustom.Markers[1].Label == "Dark 23:15" &&
                    englishCustom.NextKind == "Dark starts" &&
                    install.Text == "Install Windows schedule", englishCustom == null ? "no plan" : englishCustom.NextKind);
                Shot(form, Path.Combine(outDir, "11_english_custom.png"));

                timeStart.Value = new DateTime(2000, 1, 1, 8, 0, 0);
                timeEnd.Value = new DateTime(2000, 1, 1, 8, 0, 0);
                Pump(160);
                PlanPreview englishInvalid = (PlanPreview)Field(form, "_plan");
                Check("Language: English validation message and disabled install button",
                    !englishInvalid.Valid && englishInvalid.ErrorText == "Start and end cannot be the same" &&
                    !install.Enabled, englishInvalid.ErrorText);
                timeEnd.Value = new DateTime(2000, 1, 1, 22, 0, 0);
                Pump(160);
                modeSolar.PerformClick();
                Pump(120);
                langZh.PerformClick();
                Pump(220);
                Check("Language: 中文 toggle switches back and remembers Chinese",
                    (UiLanguage)Field(form, "_language") == UiLanguage.Chinese &&
                      install.Text == "写入系统定时任务" && modeSolar.Text == "日出日落" &&
                      ambient.Text == "关闭" && ambient.Enabled &&
                      restore.Text == "恢复原设置" && light.Text == "改为 Windows 默认浅色" &&
                    form.Text.StartsWith("SunTheme · 把") &&
                    ReadString(languageKey, "Language") == "zh-CN", form.Text);

                // ---- Install again, then choose Windows default light ----
                install.PerformClick();
                Pump(400);
                if (!string.IsNullOrEmpty(form.LastUiError)) throw new InvalidOperationException("Reinstall failed: " + form.LastUiError);
                Check("Reinstall after restore succeeds", scheduler.SolarExists && installer.Saved != null && installer.Saved.Backup != null, "");
                light.PerformClick();
                Pump(280);
                if (!string.IsNullOrEmpty(form.LastUiError)) throw new InvalidOperationException("Default light failed: " + form.LastUiError);
                Check("Default light: both test values become light, tasks/state/runner removed",
                    ReadDword(personalize, "AppsUseLightTheme") == 1 && ReadDword(personalize, "SystemUsesLightTheme") == 1 &&
                    !scheduler.AnyInstalled && store.Load() == null && !Directory.Exists(runnerDir), "");
                Check("Default light: UI shows idle/light and notice", install.Text == "写入系统定时任务" &&
                    ((ThemeSnapshot)Field(form, "_snapshot")).IsLight && Field(form, "_notice") != null, "");
                Shot(form, Path.Combine(outDir, "06_default_light.png"));

                // ---- Invalid equal-time state ----
                modeCustom.PerformClick();
                Pump(150);
                timeStart.Value = new DateTime(2000, 1, 1, 8, 0, 0);
                timeEnd.Value = new DateTime(2000, 1, 1, 8, 0, 0);
                Pump(160);
                PlanPreview invalid = (PlanPreview)Field(form, "_plan");
                Check("Custom equal times: plan invalid, install button disabled, error text explains",
                    !invalid.Valid && !string.IsNullOrEmpty(invalid.ErrorText) && !install.Enabled,
                    invalid.ErrorText);
                Shot(form, Path.Combine(outDir, "07_custom_invalid.png"));
                timeEnd.Value = new DateTime(2000, 1, 1, 22, 0, 0);
                Pump(160);

                // ---- Locating draft state (manual escape, stale result protection) ----
                modeSolar.PerformClick();
                Pump(120);
                string savedName = (string)Field(form, "_locationName");
                double savedLat = (double)Field(form, "_latitude");
                double savedLon = (double)Field(form, "_longitude");
                SetField(form, "_locationName", "");
                SetField(form, "_locating", true);
                SetField(form, "_locateGeneration", 1000);
                CallPrivate(form, "UpdateUi", DateTime.Now);
                Pump(100);
                Check("Locating: install button shows progress and is unavailable; manual link offered",
                    !install.Enabled && install.Text == "正在获取位置…" && locationLink.Visible &&
                    locationLink.Text == "手动选择" && ((PlanPreview)Field(form, "_plan")) == null,
                    install.Text + " / " + locationLink.Text);
                Shot(form, Path.Combine(outDir, "08_locating.png"));
                CallPrivate(form, "CancelAutoLocate");
                CallPrivate(form, "UpdateUi", DateTime.Now);
                Check("Locating: manual escape clears the in-flight lookup and restores controls",
                    !(bool)Field(form, "_locating") && install.Enabled && locationLink.Text == "选择位置", locationLink.Text);
                PlaceSuggestion stale = new PlaceSuggestion { Name = "不应出现的旧结果", Latitude = 1, Longitude = 2 };
                CallPrivate(form, "OnLocateFinished", 1000, stale, null);
                Check("Locating: late result from an abandoned lookup is ignored", (string)Field(form, "_locationName") == "", "");
                SetField(form, "_locationName", savedName);
                SetField(form, "_latitude", savedLat);
                SetField(form, "_longitude", savedLon);
                CallPrivate(form, "UpdateUi", DateTime.Now);

                form.Close();
                Pump(100);
                Check("Closing the window ends the UI (no tray, no daemon)", form.IsDisposed, "");
                form = null;

                // ---- Location dialog still works ----
                PlaceSuggestion start = new PlaceSuggestion { Name = "上海", Latitude = 31.2304, Longitude = 121.4737 };
                LocationForm dlg = new LocationForm(start);
                MoveOffscreen(dlg);
                dlg.Show();
                Pump(250);
                ComboBox cities = (ComboBox)Field(dlg, "_cities");
                TextBox latBox = (TextBox)Field(dlg, "_latBox");
                TextBox lonBox = (TextBox)Field(dlg, "_lonBox");
                Button save = (Button)Field(dlg, "_save");
                int bj = -1, sh = -1;
                for (int i = 0; i < cities.Items.Count; i++)
                {
                    if ((string)cities.Items[i] == "北京") bj = i;
                    if ((string)cities.Items[i] == "上海") sh = i;
                }
                Check("Location dialog: opens on current city with coordinates filled",
                    cities.Items.Count == 54 && sh > 0 && cities.SelectedIndex == sh &&
                    latBox.Text == "31.2304" && lonBox.Text == "121.4737", cities.SelectedIndex.ToString());
                Shot(dlg, Path.Combine(outDir, "09_location.png"));
                cities.SelectedIndex = bj;
                Pump(80);
                Check("Location dialog: choosing Beijing fills its coordinates", latBox.Text == "39.9042" && lonBox.Text == "116.4074", latBox.Text);
                latBox.Text = "31.5";
                Pump(80);
                Check("Location dialog: editing coordinates switches to custom", cities.SelectedIndex == 0, cities.SelectedIndex.ToString());
                save.PerformClick();
                Pump(120);
                Check("Location dialog: saves custom coordinates and name",
                    dlg.ResultName == "自定义位置" && Math.Abs(dlg.ResultLatitude - 31.5) < 1e-9 &&
                    Math.Abs(dlg.ResultLongitude - 116.4074) < 1e-9, dlg.ResultName);
                if (!dlg.IsDisposed) dlg.Dispose();

                // ---- English location dialog ----
                PlaceSuggestion startEn = new PlaceSuggestion { Name = "上海", Latitude = 31.2304, Longitude = 121.4737 };
                LocationForm dlgEn = new LocationForm(startEn, UiLanguage.English);
                MoveOffscreen(dlgEn);
                dlgEn.Show();
                Pump(250);
                ComboBox citiesEn = (ComboBox)Field(dlgEn, "_cities");
                Label cityLabelEn = (Label)Field(dlgEn, "_lblCity");
                Button saveEn = (Button)Field(dlgEn, "_save");
                Button cancelEn = (Button)Field(dlgEn, "_cancel");
                bool hasBeijing = false, hasShanghai = false;
                foreach (object item in citiesEn.Items)
                {
                    if ((string)item == "Beijing") hasBeijing = true;
                    if ((string)item == "Shanghai") hasShanghai = true;
                }
                Check("English location dialog: title, labels, buttons and English city names",
                    dlgEn.Text == "Choose location · SunTheme" && cityLabelEn.Text == "City" &&
                    cancelEn.Text == "Cancel" && saveEn.Text == "Save location" &&
                    citiesEn.Items.Count == 54 && (string)citiesEn.Items[0] == "Custom latitude / longitude" &&
                    hasBeijing && hasShanghai && citiesEn.SelectedIndex == 2, dlgEn.Text);
                Shot(dlgEn, Path.Combine(outDir, "12_location_en.png"));
                saveEn.PerformClick();
                Pump(120);
                Check("English location dialog: saved name stays canonical Chinese for mode-independent display",
                    dlgEn.ResultName == "上海" && dlgEn.ResultLatitude == 31.2304 && dlgEn.ResultLongitude == 121.4737, dlgEn.ResultName);
                if (!dlgEn.IsDisposed) dlgEn.Dispose();
                Check("Location name localizer supports city, foreign, nearby and custom names",
                    GeoLocator.LocalizeLocationName("上海", UiLanguage.English) == "Shanghai" &&
                    GeoLocator.LocalizeLocationName("新加坡", UiLanguage.English) == "Singapore" &&
                    GeoLocator.LocalizeLocationName("上海附近", UiLanguage.English) == "Near Shanghai" &&
                    GeoLocator.LocalizeLocationName("自定义位置", UiLanguage.English) == "Custom location" &&
                    GeoLocator.LocalizeLocationName("Shanghai", UiLanguage.Chinese) == "上海", "");
            }
            catch (Exception ex)
            {
                _failed++;
                Report.Add("[FAIL] UI test threw — " + ex);
            }
            finally
            {
                try { if (form != null && !form.IsDisposed) form.Dispose(); } catch { }
                try { if (scheduler != null) scheduler.DeleteAll(); } catch { }
                try { Registry.CurrentUser.DeleteSubKeyTree(root, false); } catch { }
                try { if (Directory.Exists(runnerDir)) Directory.Delete(runnerDir, true); } catch { }
                try
                {
                    using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\SunThemeUiTest", false))
                        if (k != null && k.SubKeyCount == 0 && k.ValueCount == 0) Registry.CurrentUser.DeleteSubKey(@"Software\SunThemeUiTest", false);
                }
                catch { }
            }

            Report.Add("");
            Report.Add("RESULT: " + _passed + " passed, " + _failed + " failed");
            Report.Add(_failed == 0 ? "ALL UI CHECKS PASSED" : "UI CHECKS FAILED");
            File.WriteAllLines(reportPath, Report.ToArray(), new UTF8Encoding(false));
            return _failed == 0 ? 0 : 1;
        }

        private static object CallPrivate(object instance, string method, params object[] arguments)
        {
            MethodInfo mi = instance.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic);
            if (mi == null) throw new InvalidOperationException("Method not found: " + method);
            return mi.Invoke(instance, arguments);
        }
    }
}
