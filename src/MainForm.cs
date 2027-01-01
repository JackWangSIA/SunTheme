using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SunTheme
{
    internal static class UiFonts
    {
        public static string Pick(params string[] names)
        {
            HashSet<string> installed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (FontFamily family in FontFamily.Families) installed.Add(family.Name);
            }
            catch
            {
                // Fall through to the first requested family if enumeration is unavailable.
            }
            foreach (string name in names)
            {
                if (installed.Count == 0 || installed.Contains(name)) return name;
            }
            return names[names.Length - 1];
        }
    }

    /// <summary>
    /// The one-time installer / remover UI. Closing this window ends the process; nothing of
    /// SunTheme stays running. Windows Task Scheduler holds the persistent schedule instead.
    /// </summary>
    internal sealed class MainForm : Form
    {
        // ---------- Palette ----------
        private static readonly Color Paper = Color.FromArgb(0xF5, 0xF1, 0xE8);
        private static readonly Color Card = Color.FromArgb(0xFF, 0xFC, 0xF6);
        private static readonly Color CardBorder = Color.FromArgb(0xE8, 0xDF, 0xD0);
        private static readonly Color Ink = Color.FromArgb(0x27, 0x25, 0x20);
        private static readonly Color InkSoft = Color.FromArgb(0x6E, 0x67, 0x5B);
        private static readonly Color InkFaint = Color.FromArgb(0x96, 0x8E, 0x80);
        private static readonly Color InkGhost = Color.FromArgb(0xBC, 0xB3, 0xA4);
        private static readonly Color Accent = Color.FromArgb(0xD2, 0x7E, 0x38);
        private static readonly Color AccentDark = Color.FromArgb(0xA2, 0x55, 0x1C);
        private static readonly Color AccentWarmBg = Color.FromArgb(0xFB, 0xED, 0xD7);
        private static readonly Color DeepGreen = Color.FromArgb(0x20, 0x3D, 0x34);
        private static readonly Color DeepGreenHover = Color.FromArgb(0x2A, 0x4D, 0x42);
        private static readonly Color DeepGreenPressed = Color.FromArgb(0x18, 0x2F, 0x28);
        private static readonly Color DeepGreenLocating = Color.FromArgb(0x79, 0x90, 0x87);
        private static readonly Color WarmWhite = Color.FromArgb(0xFF, 0xFA, 0xF1);
        private static readonly Color Success = Color.FromArgb(0x27, 0x74, 0x54);
        private static readonly Color SuccessBg = Color.FromArgb(0xE7, 0xF0, 0xE9);
        private static readonly Color NightBg = Color.FromArgb(0xEA, 0xEE, 0xF6);
        private static readonly Color NightInk = Color.FromArgb(0x3F, 0x52, 0x77);
        private static readonly Color NightGlyph = Color.FromArgb(0x5B, 0x70, 0x99);
        private static readonly Color NeutralBg = Color.FromArgb(0xF1, 0xEC, 0xE1);
        private static readonly Color SegmentBg = Color.FromArgb(0xE9, 0xE3, 0xD7);
        private static readonly Color SecondaryFill = Color.FromArgb(0xFF, 0xFE, 0xFA);
        private static readonly Color SecondaryHover = Color.FromArgb(0xF6, 0xF0, 0xE5);
        private static readonly Color SecondaryPressed = Color.FromArgb(0xEE, 0xE6, 0xD7);
        private static readonly Color SecondaryBorder = Color.FromArgb(0xDC, 0xD3, 0xC3);
        private static readonly Color SecondaryDisabledFill = Color.FromArgb(0xFB, 0xF8, 0xF2);
        private static readonly Color SecondaryDisabledBorder = Color.FromArgb(0xEC, 0xE6, 0xDC);
        private static readonly Color InfoBg = Color.FromArgb(0xEC, 0xF2, 0xEB);
        private static readonly Color InfoBorder = Color.FromArgb(0xDA, 0xE5, 0xDB);

        // ---------- Logical layout (96-DPI pixels, scaled by _scale) ----------
        private const float WinW = 560f;
        private const float WinH = 916f;
        private const float HeroX = 24f;
        private const float HeroY = 50f;
        private const float HeroW = 512f;
        private const float HeroH = 228f;
        private const float InnerL = HeroX + 24f;
        private const float InnerR = HeroX + HeroW - 24f;
        private const float SegY = 288f;
        private const float OptionsY = 342f;
        private const float OptionsH = 100f;
        private const float AmbientY = 450f;
        private const float AmbientH = 92f;
        private const float InstallY = 552f;
        private const float DescY = 612f;
        private const float InfoY = 636f;
        private const float InfoH = 86f;
        private const float StopHeadY = 734f;
        private const float StopCardX = 24f;
        private const float StopCardY = 760f;
        private const float StopCardW = 512f;
        private const float StopCardH = 116f;
        private const float StopRow1Y = 773f;
        private const float StopRow2Y = 821f;
        private const float StopRowH = 40f;
        private const float StopBtnX = 42f;
        private const float StopBtnW = 214f;
        private const float StopTextX = 270f;
        private const float StopTextW = 246f;
        private const float FooterY = 888f;

        private readonly ScheduleInstaller _installer;
        private readonly ThemeService _theme;
        private readonly LanguagePreference _languagePreference;
        private UiLanguage _language;
        internal bool SuppressMessageBoxes;
        internal string LastUiError;

        private float _scale = 1f;
        private bool _uiReady;
        private bool _resourcesDisposed;
        private Icon _appIcon;
        private readonly List<Font> _fonts = new List<Font>();
        private string _uiFamily;
        private string _brandFamily;
        private string _clockFamily;
        private Font _fBrand, _fBrandSub, _fMeta, _fHeroTitle, _fClock, _fPill, _fBandLabel, _fTick;
        private Font _fSmallLabel, _fValue, _fDesc, _fFieldLabel, _fHint, _fOptValue, _fLink, _fSeg;
        private Font _fStopBtn, _fStopTitle, _fStopDesc, _fFooter, _fInput, _fInfoTitle, _fLang;

        private FlatButton _btnInstall, _btnRestore, _btnLight, _btnClose, _btnMin;
        private FlatButton _btnAmbient;
        private FlatButton _btnModeSolar, _btnModeCustom;
        private FlatButton _btnLangZh, _btnLangEn;
        private LinkButton _btnLocation;
        private DateTimePicker _timeStart, _timeEnd;
        private ToolTip _tips;
        private System.Windows.Forms.Timer _timer;

        private SunThemeMode _mode;
        private double _latitude;
        private double _longitude;
        private string _locationName = "";
        private int _startMinutes = 7 * 60;
        private int _endMinutes = 22 * 60;
        private bool _ambientChoice;

        private ThemeSnapshot _snapshot;
        private PlanPreview _plan;
        private DateTime _lastTick;
        private bool _locating;
        private int _locateGeneration;
        private string _locateError;
        private bool _suppressTimeEvents;

        private string _notice;
        private DateTime _noticeUntil;
        private string _installDescription = "";
        private string _optionLocText = "";
        private bool _optionLocTruncated;

        public MainForm(ScheduleInstaller installer, string languagePreferenceSubKey = null)
        {
            _installer = installer;
            _theme = installer.Theme;
            _languagePreference = new LanguagePreference(languagePreferenceSubKey ?? LanguagePreference.DefaultSubKey);
            _language = _languagePreference.Load();

            SunThemeState saved = installer.Saved;
            if (saved != null)
            {
                _mode = saved.Mode;
                _latitude = saved.Latitude;
                _longitude = saved.Longitude;
                _locationName = saved.LocationName ?? "";
                _startMinutes = saved.LightStartMinutes;
                _endMinutes = saved.LightEndMinutes;
                _ambientChoice = saved.AmbientEnabled;
            }

            // If Task Scheduler has exactly one of our tasks, start the controls on that mode.
            if (installer.Scheduler.SolarExists && !installer.Scheduler.CustomExists) _mode = SunThemeMode.Solar;
            else if (installer.Scheduler.CustomExists && !installer.Scheduler.SolarExists) _mode = SunThemeMode.Custom;
            if (_startMinutes == _endMinutes) _endMinutes = (_startMinutes + 60) % 1440;

            Text = T("SunTheme · 把日出日落或自定义时段交给 Windows",
                "SunTheme · Hand your daily theme schedule to Windows");
            FormBorderStyle = FormBorderStyle.None;
            MaximizeBox = false;
            MinimizeBox = true;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = true;
            AutoScaleMode = AutoScaleMode.None;
            AutoSize = false;
            BackColor = Paper;
            DoubleBuffered = true;
            try { _appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { _appIcon = null; }
            if (_appIcon != null) Icon = _appIcon;
            AccessibleName = T("SunTheme 系统定时主题设置", "SunTheme scheduled theme settings");
            AccessibleRole = AccessibleRole.Dialog;
        }

        // ---------- Small helpers ----------
        private float S(float logical) { return logical * _scale; }
        private int SI(float logical) { return (int)Math.Round(logical * _scale); }
        private RectangleF R(float x, float y, float w, float h) { return new RectangleF(S(x), S(y), S(w), S(h)); }
        private bool HasLocationDraft { get { return !string.IsNullOrEmpty(_locationName); } }

        private string T(string zh, string en)
        {
            return _language == UiLanguage.English ? en : zh;
        }

        private string SnapshotLabel()
        {
            if (_snapshot == null || _snapshot.IsMixed) return T("混合模式", "Mixed mode");
            return _snapshot.IsLight ? T("浅色模式", "Light mode") : T("深色模式", "Dark mode");
        }

        private Font AddFont(string family, float px, FontStyle style)
        {
            Font f = new Font(family, px * _scale, style, GraphicsUnit.Pixel);
            _fonts.Add(f);
            return f;
        }

        private static int MeasureW(string text, Font font)
        {
            TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            Size s = TextRenderer.MeasureText(text, font, new Size(10000, 1000), flags);
            return s.Width;
        }

        private static string WeekdayName(DayOfWeek day)
        {
            switch (day)
            {
                case DayOfWeek.Monday: return "一";
                case DayOfWeek.Tuesday: return "二";
                case DayOfWeek.Wednesday: return "三";
                case DayOfWeek.Thursday: return "四";
                case DayOfWeek.Friday: return "五";
                case DayOfWeek.Saturday: return "六";
                default: return "日";
            }
        }

        private SunThemeState MakeDraft()
        {
            SunThemeState draft = new SunThemeState();
            draft.Mode = _mode;
            draft.Latitude = _latitude;
            draft.Longitude = _longitude;
            draft.LocationName = _locationName ?? "";
            draft.LightStartMinutes = _startMinutes;
            draft.LightEndMinutes = _endMinutes;
            draft.AmbientEnabled = _mode == SunThemeMode.Solar && _ambientChoice;
            return draft;
        }

        // ---------- Initialisation ----------
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (_uiReady) return;
            NativeMethods.ApplyRoundedWindowCorners(Handle);
            int dpi = 96;
            try { dpi = DeviceDpi; } catch { dpi = 96; }
            if (dpi <= 0) dpi = 96;
            _scale = dpi / 96f;
            CreateFonts();
            ClientSize = new Size(SI(WinW), SI(WinH));
            BuildControls();
            LayoutControls();
            SyncTimePickers();
            _snapshot = new ThemeSnapshot { AppsLight = true, SystemLight = true };
            _uiReady = true;
            _lastTick = DateTime.Now;
            _timer = new System.Windows.Forms.Timer();
            _timer.Interval = 1000;
            _timer.Tick += OnTimerTick;
            _timer.Start();
            if (!HasLocationDraft) StartAutoLocate();
            UpdateUi(DateTime.Now);
        }

        private void CreateFonts()
        {
            _uiFamily = UiFonts.Pick("Microsoft YaHei UI", "Microsoft YaHei", "Segoe UI", "SimSun");
            _brandFamily = UiFonts.Pick("Segoe UI Semibold", "Segoe UI", _uiFamily);
            _clockFamily = UiFonts.Pick("Segoe UI Semilight", "Segoe UI", _uiFamily);
            _fBrand = AddFont(_brandFamily, 17.5f, FontStyle.Regular);
            _fBrandSub = AddFont(_uiFamily, 12.5f, FontStyle.Regular);
            _fMeta = AddFont(_uiFamily, 12.5f, FontStyle.Regular);
            _fHeroTitle = AddFont(_uiFamily, 27.5f, FontStyle.Bold);
            _fClock = AddFont(_clockFamily, 32f, FontStyle.Regular);
            _fPill = AddFont(_uiFamily, 12.5f, FontStyle.Regular);
            _fBandLabel = AddFont(_uiFamily, 12f, FontStyle.Regular);
            _fTick = AddFont(_uiFamily, 10.5f, FontStyle.Regular);
            _fSmallLabel = AddFont(_uiFamily, 11.5f, FontStyle.Regular);
            _fValue = AddFont(_uiFamily, 14f, FontStyle.Bold);
            _fDesc = AddFont(_uiFamily, 12f, FontStyle.Regular);
            _fFieldLabel = AddFont(_uiFamily, 12f, FontStyle.Bold);
            _fHint = AddFont(_uiFamily, 11.5f, FontStyle.Regular);
            _fOptValue = AddFont(_uiFamily, 16.5f, FontStyle.Bold);
            _fLink = AddFont(_uiFamily, 12.5f, FontStyle.Bold | FontStyle.Underline);
            _fSeg = AddFont(_uiFamily, 14f, FontStyle.Bold);
            _fStopBtn = AddFont(_uiFamily, 13.5f, FontStyle.Bold);
            _fStopTitle = AddFont(_uiFamily, 12.5f, FontStyle.Bold);
            _fStopDesc = AddFont(_uiFamily, 11.5f, FontStyle.Regular);
            _fFooter = AddFont(_uiFamily, 11.5f, FontStyle.Regular);
            _fInput = AddFont(_uiFamily, 14f, FontStyle.Regular);
            _fInfoTitle = AddFont(_uiFamily, 12.5f, FontStyle.Bold);
            _fLang = AddFont(_uiFamily, 11.5f, FontStyle.Bold);
        }

        private void BuildControls()
        {
            _btnInstall = new FlatButton();
            _btnInstall.SurfaceColor = Paper;
            _btnInstall.CornerRadius = S(16f);
            _btnInstall.Font = _fBtnInstall();
            _btnInstall.GlyphSize = S(20f);
            _btnInstall.IconGap = S(9f);
            _btnInstall.NormalFill = DeepGreen;
            _btnInstall.HoverFill = DeepGreenHover;
            _btnInstall.PressedFill = DeepGreenPressed;
            _btnInstall.DisabledFill = DeepGreenLocating;
            _btnInstall.NormalTextColor = WarmWhite;
            _btnInstall.DisabledTextColor = WarmWhite;
            _btnInstall.TabIndex = 5;
            _btnInstall.AccessibleName = T("写入或更新系统定时任务", "Install or update the Windows schedule");
            _btnInstall.Click += OnInstallClicked;

            _btnRestore = CreateSecondaryButton(T("恢复原设置", "Restore original"), ButtonGlyph.Restore, 6);
            _btnRestore.AccessibleName = T("移除系统定时任务并恢复启用前的原始设置",
                "Remove the Windows schedule and restore the original settings");
            _btnRestore.Click += OnRestoreClicked;

            _btnLight = CreateSecondaryButton(T("改为 Windows 默认浅色", "Windows default light"), ButtonGlyph.Sun, 7);
            _btnLight.AccessibleName = T("移除系统定时任务并恢复 Windows 默认浅色",
                "Remove the Windows schedule and apply the Windows default light mode");
            _btnLight.Click += OnLightClicked;

            _btnModeSolar = CreateModeButton(T("日出日落", "Sunrise & sunset"), ButtonGlyph.Sun, 0);
            _btnModeSolar.Click += delegate { if (_mode != SunThemeMode.Solar) { _mode = SunThemeMode.Solar; _notice = null; UpdateUi(DateTime.Now); } };
            _btnModeCustom = CreateModeButton(T("自定义时段", "Custom hours"), ButtonGlyph.Clock, 1);
            _btnModeCustom.Click += delegate { if (_mode != SunThemeMode.Custom) { _mode = SunThemeMode.Custom; _notice = null; UpdateUi(DateTime.Now); } };

            _btnLocation = new LinkButton();
            _btnLocation.SurfaceColor = Card;
            _btnLocation.LinkColor = AccentDark;
            _btnLocation.HoverFill = Color.FromArgb(0xF3, 0xEA, 0xDD);
            _btnLocation.CornerRadius = S(6f);
            _btnLocation.PadX = S(6f);
            _btnLocation.Font = _fLink;
            _btnLocation.TabIndex = 4;
            _btnLocation.AccessibleName = T("更改位置", "Change location");
            _btnLocation.Click += OnLocationLinkClicked;

            _btnAmbient = new FlatButton();
            _btnAmbient.SurfaceColor = Card;
            _btnAmbient.Font = _fInfoTitle;
            _btnAmbient.GlyphSize = S(13f);
            _btnAmbient.IconGap = S(5f);
            _btnAmbient.CornerRadius = S(10f);
            _btnAmbient.BorderWidth = Math.Max(1f, S(1f));
            _btnAmbient.NormalFill = SecondaryFill;
            _btnAmbient.HoverFill = SecondaryHover;
            _btnAmbient.PressedFill = SecondaryPressed;
            _btnAmbient.DisabledFill = SecondaryDisabledFill;
            _btnAmbient.NormalTextColor = InkSoft;
            _btnAmbient.DisabledTextColor = InkGhost;
            _btnAmbient.BorderColor = SecondaryBorder;
            _btnAmbient.HoverBorderColor = Color.FromArgb(0xCF, 0xC3, 0xB1);
            _btnAmbient.DisabledBorderColor = SecondaryDisabledBorder;
            _btnAmbient.AccessibleRole = AccessibleRole.CheckButton;
            _btnAmbient.TabIndex = 12;
            _btnAmbient.Click += OnAmbientClicked;

            _timeStart = CreateTimePicker(T("浅色时段开始时间", "Light hours start time"));
            _timeEnd = CreateTimePicker(T("浅色时段结束时间", "Light hours end time"));
            _timeStart.ValueChanged += OnTimeChanged;
            _timeEnd.ValueChanged += OnTimeChanged;
            _timeStart.Visible = false;
            _timeEnd.Visible = false;
            _timeStart.TabIndex = 2;
            _timeEnd.TabIndex = 3;

            _btnClose = new FlatButton();
            _btnClose.SurfaceColor = Paper;
            _btnClose.NormalFill = Paper;
            _btnClose.HoverFill = Color.FromArgb(0xF3, 0xDF, 0xD4);
            _btnClose.PressedFill = Color.FromArgb(0xEA, 0xCF, 0xC2);
            _btnClose.DisabledFill = Paper;
            _btnClose.NormalTextColor = InkSoft;
            _btnClose.DisabledTextColor = InkGhost;
            _btnClose.Glyph = ButtonGlyph.Close;
            _btnClose.GlyphSize = S(15f);
            _btnClose.IconGap = 0f;
            _btnClose.CornerRadius = S(8f);
            _btnClose.Font = _fMeta;
            _btnClose.TabIndex = 11;
            _btnClose.Text = T("关闭窗口", "Close window");
            _btnClose.HideText = true;
            _btnClose.AccessibleName = T("关闭窗口", "Close window");
            _btnClose.Click += delegate { Close(); };

            _btnMin = new FlatButton();
            _btnMin.SurfaceColor = Paper;
            _btnMin.NormalFill = Paper;
            _btnMin.HoverFill = Color.FromArgb(0xED, 0xE7, 0xDB);
            _btnMin.PressedFill = Color.FromArgb(0xE2, 0xD9, 0xC9);
            _btnMin.DisabledFill = Paper;
            _btnMin.NormalTextColor = InkSoft;
            _btnMin.DisabledTextColor = InkGhost;
            _btnMin.Glyph = ButtonGlyph.Minimize;
            _btnMin.GlyphSize = S(15f);
            _btnMin.IconGap = 0f;
            _btnMin.CornerRadius = S(8f);
            _btnMin.Font = _fMeta;
            _btnMin.TabIndex = 10;
            _btnMin.Text = T("最小化窗口", "Minimize window");
            _btnMin.HideText = true;
            _btnMin.AccessibleName = T("最小化", "Minimize");
            _btnMin.Click += delegate { WindowState = FormWindowState.Minimized; };

            _btnLangZh = CreateLanguageButton("中文", 8);
            _btnLangZh.Click += delegate { SwitchLanguage(UiLanguage.Chinese); };
            _btnLangEn = CreateLanguageButton("EN", 9);
            _btnLangEn.Click += delegate { SwitchLanguage(UiLanguage.English); };

            Controls.Add(_btnInstall);
            Controls.Add(_btnRestore);
            Controls.Add(_btnLight);
            Controls.Add(_btnModeSolar);
            Controls.Add(_btnModeCustom);
            Controls.Add(_btnAmbient);
            Controls.Add(_btnLocation);
            Controls.Add(_timeStart);
            Controls.Add(_timeEnd);
            Controls.Add(_btnLangZh);
            Controls.Add(_btnLangEn);
            Controls.Add(_btnMin);
            Controls.Add(_btnClose);

            _tips = new ToolTip();
            _tips.AutoPopDelay = 8000;
            _tips.InitialDelay = 450;
            _tips.ReshowDelay = 150;
            _tips.ShowAlways = true;
            ApplyLanguageToControls();
        }

        private void ApplyLanguageToControls()
        {
            Text = T("SunTheme · 把日出日落或自定义时段交给 Windows",
                "SunTheme · Hand your daily theme schedule to Windows");
            AccessibleName = T("SunTheme 系统定时主题设置", "SunTheme scheduled theme settings");
            _btnInstall.AccessibleName = T("写入或更新系统定时任务", "Install or update the Windows schedule");
            _btnRestore.Text = T("恢复原设置", "Restore original");
            _btnRestore.AccessibleName = T("移除系统定时任务并恢复启用前的原始设置",
                "Remove the Windows schedule and restore the original settings");
            _btnLight.Text = T("改为 Windows 默认浅色", "Windows default light");
            _btnLight.AccessibleName = T("移除系统定时任务并恢复 Windows 默认浅色",
                "Remove the Windows schedule and apply the Windows default light mode");
            _btnModeSolar.Text = T("日出日落", "Sunrise & sunset");
            _btnModeCustom.Text = T("自定义时段", "Custom hours");
            _btnModeSolar.AccessibleName = T("日出日落模式", "Sunrise and sunset mode");
            _btnModeCustom.AccessibleName = T("自定义时段模式", "Custom daily hours mode");
            _timeStart.AccessibleName = T("浅色时段开始时间", "Light hours start time");
            _timeEnd.AccessibleName = T("浅色时段结束时间", "Light hours end time");
            _btnClose.Text = T("关闭窗口", "Close window");
            _btnClose.AccessibleName = _btnClose.Text;
            _btnMin.Text = T("最小化窗口", "Minimize window");
            _btnMin.AccessibleName = T("最小化", "Minimize");
            _btnLangZh.AccessibleName = T("中文界面", "Chinese interface");
            _btnLangEn.AccessibleName = T("英文界面", "English interface");
            _tips.SetToolTip(_btnClose, T("关闭窗口（系统定时仍会由 Windows 执行）", "Close window (Windows keeps running the schedule)"));
            _tips.SetToolTip(_btnMin, T("最小化", "Minimize"));
            _tips.SetToolTip(_btnRestore, T("移除 SunTheme 的系统任务，并还原启用前的应用与系统外观",
                "Remove SunTheme's Windows tasks and restore the original app and system look"));
            _tips.SetToolTip(_btnLight, T("移除 SunTheme 的系统任务，并把应用与系统设为 Windows 默认浅色",
                "Remove SunTheme's Windows tasks and apply the Windows default light look"));
            _tips.SetToolTip(_btnLangZh, T("切换为中文界面", "Use Chinese"));
            _tips.SetToolTip(_btnLangEn, T("切换为英文界面", "Use English"));
            _btnAmbient.AccessibleName = T("所有显示器调节", "All-display rhythm");
            _tips.SetToolTip(_btnAmbient, T(
                "跟随日出日落同步调节所有显示器：亮度 35–60%、对比度 75，并用 Windows 夜览调节色温。开启后需要一个轻量后台调节器。",
                "Follow the sun to set every monitor's brightness (35–60%) and contrast (75) and Windows Night Light. This needs a light background adjuster."));
            _btnRestore.Invalidate();
            _btnLight.Invalidate();
            _btnModeSolar.Invalidate();
            _btnModeCustom.Invalidate();
        }

        private FlatButton CreateLanguageButton(string text, int tabIndex)
        {
            FlatButton button = new FlatButton();
            button.SurfaceColor = NeutralBg;
            button.Text = text;
            button.Font = _fLang;
            button.CornerRadius = S(8f);
            button.BorderWidth = Math.Max(1f, S(1f));
            button.NormalFill = NeutralBg;
            button.HoverFill = Color.FromArgb(0xF7, 0xF3, 0xEA);
            button.PressedFill = Color.FromArgb(0xE6, 0xDE, 0xD0);
            button.DisabledFill = NeutralBg;
            button.NormalTextColor = InkSoft;
            button.DisabledTextColor = InkGhost;
            button.BorderColor = NeutralBg;
            button.HoverBorderColor = Color.FromArgb(0xE1, 0xD9, 0xCB);
            button.DisabledBorderColor = NeutralBg;
            button.TabIndex = tabIndex;
            return button;
        }

        private Font _fBtnInstall()
        {
            // Install button uses its own slightly larger text.
            return AddFont(_uiFamily, 15.5f, FontStyle.Bold);
        }

        private FlatButton CreateModeButton(string text, ButtonGlyph glyph, int tabIndex)
        {
            FlatButton button = new FlatButton();
            button.SurfaceColor = SegmentBg;
            button.Text = text;
            button.Glyph = glyph;
            button.GlyphSize = S(18f);
            button.IconGap = S(7f);
            button.CornerRadius = S(12f);
            button.BorderWidth = Math.Max(1f, S(1f));
            button.Font = _fSeg;
            button.NormalFill = SegmentBg;
            button.HoverFill = Color.FromArgb(0xF0, 0xEA, 0xDF);
            button.PressedFill = Color.FromArgb(0xE6, 0xDE, 0xCF);
            button.DisabledFill = SegmentBg;
            button.NormalTextColor = InkSoft;
            button.DisabledTextColor = InkGhost;
            button.BorderColor = SegmentBg;
            button.HoverBorderColor = Color.FromArgb(0xDA, 0xD1, 0xC2);
            button.DisabledBorderColor = SegmentBg;
            button.TabIndex = tabIndex;
            return button;
        }

        private FlatButton CreateSecondaryButton(string text, ButtonGlyph glyph, int tabIndex)
        {
            FlatButton button = new FlatButton();
            button.SurfaceColor = Card;
            button.Text = text;
            button.Glyph = glyph;
            button.GlyphSize = S(16f);
            button.IconGap = S(7f);
            button.CornerRadius = S(12f);
            button.BorderWidth = Math.Max(1f, S(1f));
            button.Font = _fStopBtn;
            button.NormalFill = SecondaryFill;
            button.HoverFill = SecondaryHover;
            button.PressedFill = SecondaryPressed;
            button.DisabledFill = SecondaryDisabledFill;
            button.NormalTextColor = Ink;
            button.DisabledTextColor = Color.FromArgb(0xBA, 0xB1, 0xA3);
            button.BorderColor = SecondaryBorder;
            button.HoverBorderColor = Color.FromArgb(0xCF, 0xC3, 0xB1);
            button.DisabledBorderColor = SecondaryDisabledBorder;
            button.TabIndex = tabIndex;
            return button;
        }

        private DateTimePicker CreateTimePicker(string accessibleName)
        {
            DateTimePicker picker = new DateTimePicker();
            picker.Format = DateTimePickerFormat.Custom;
            picker.CustomFormat = "HH:mm";
            picker.ShowUpDown = true;
            picker.Font = _fInput;
            picker.BackColor = Color.FromArgb(0xFF, 0xFE, 0xFA);
            picker.ForeColor = Ink;
            picker.MinDate = new DateTime(2000, 1, 1);
            picker.MaxDate = new DateTime(2099, 12, 31);
            picker.AccessibleName = accessibleName;
            return picker;
        }

        private void LayoutControls()
        {
            _btnInstall.SetBounds(SI(24f), SI(InstallY), SI(512f), SI(52f));
            _btnRestore.SetBounds(SI(StopBtnX), SI(StopRow1Y), SI(StopBtnW), SI(StopRowH));
            _btnLight.SetBounds(SI(StopBtnX), SI(StopRow2Y), SI(StopBtnW), SI(StopRowH));
            _btnModeSolar.SetBounds(SI(29f), SI(293f), SI(246f), SI(34f));
            _btnModeCustom.SetBounds(SI(285f), SI(293f), SI(246f), SI(34f));
            _btnAmbient.SetBounds(SI(410f), SI(AmbientY + 10f), SI(108f), SI(30f));
            _timeStart.SetBounds(SI(44f), SI(OptionsY + 31f), SI(229f), SI(32f));
            _timeEnd.SetBounds(SI(285f), SI(OptionsY + 31f), SI(229f), SI(32f));
            _btnLangZh.SetBounds(SI(373f), SI(15f), SI(40f), SI(20f));
            _btnLangEn.SetBounds(SI(416f), SI(15f), SI(39f), SI(20f));
            _btnClose.SetBounds(SI(WinW - 24f - 32f), SI(9f), SI(32f), SI(32f));
            _btnMin.SetBounds(SI(WinW - 24f - 32f - 6f - 32f), SI(9f), SI(32f), SI(32f));
            _btnLocation.PadX = S(6f);
        }

        // ---------- Timer: display only (no background switching) ----------
        private void OnTimerTick(object sender, EventArgs e)
        {
            if (!_uiReady) return;
            DateTime now = DateTime.Now;
            if (_notice != null && now >= _noticeUntil) _notice = null;
            if (Visible) UpdateUi(now);
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            if (!_uiReady) return;
            try
            {
                _installer.RefreshTasks();
                UpdateUi(DateTime.Now);
            }
            catch { }
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            // WinForms re-measures non-client metrics just before the first Show and can enlarge
            // a borderless form; re-apply the intended client size once fully created.
            Size desired = new Size(SI(WinW), SI(WinH));
            if (ClientSize != desired) ClientSize = desired;
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible && _uiReady) UpdateUi(DateTime.Now);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && e.Y < SI(50f))
            {
                NativeMethods.ReleaseCapture();
                NativeMethods.SendMessage(Handle, NativeMethods.WM_NCLBUTTONDOWN, new IntPtr(NativeMethods.HTCAPTION), IntPtr.Zero);
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _uiReady = false;
            if (_timer != null)
            {
                _timer.Stop();
                _timer.Tick -= OnTimerTick;
                _timer.Dispose();
                _timer = null;
            }
            if (_tips != null) { _tips.Dispose(); _tips = null; }
            base.OnFormClosed(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !_resourcesDisposed)
            {
                _resourcesDisposed = true;
                if (_tips != null) { _tips.Dispose(); _tips = null; }
                foreach (Font f in _fonts) { try { f.Dispose(); } catch { } }
                _fonts.Clear();
                if (_appIcon != null) { try { _appIcon.Dispose(); } catch { } _appIcon = null; }
            }
            base.Dispose(disposing);
        }

        // ---------- Location (draft only until the task is written) ----------
        private void StartAutoLocate()
        {
            if (_locating) return;
            _locating = true;
            _locateError = null;
            _locateGeneration++;
            int generation = _locateGeneration;
            UpdateUi(DateTime.Now);
            Task.Factory.StartNew(delegate
            {
                string error;
                PlaceSuggestion place = GeoLocator.LocateByIp(out error);
                try
                {
                    if (!IsDisposed && IsHandleCreated)
                        BeginInvoke(new Action<int, PlaceSuggestion, string>(OnLocateFinished), generation, place, error);
                }
                catch
                {
                    // The window may have been closed while the request was in flight.
                }
            });
        }

        private void CancelAutoLocate()
        {
            if (!_locating) return;
            _locateGeneration++;
            _locating = false;
        }

        private void OnLocateFinished(int generation, PlaceSuggestion place, string error)
        {
            if (IsDisposed || generation != _locateGeneration) return;
            _locating = false;
            if (place != null)
            {
                _latitude = place.Latitude;
                _longitude = place.Longitude;
                _locationName = place.Name;
                _locateError = null;
            }
            else
            {
                _locateError = error ?? T("自动定位失败。", "Automatic location failed.");
            }
            if (_notice != null && _noticeUntil < DateTime.Now) _notice = null;
            UpdateUi(DateTime.Now);
            // A location is a draft setting. It becomes persistent only when the user writes
            // the schedule; closing this window leaves no new state behind.
        }

        private void OnLocationLinkClicked(object sender, EventArgs e)
        {
            if (_locating) CancelAutoLocate();
            EditLocation();
        }

        private void OnAmbientClicked(object sender, EventArgs e)
        {
            if (_mode != SunThemeMode.Solar) return;
            _ambientChoice = !_ambientChoice;
            _notice = null;
            UpdateUi(DateTime.Now);
        }

        private bool EditLocation()
        {
            _notice = null;
            PlaceSuggestion start = null;
            if (HasLocationDraft)
            {
                start = new PlaceSuggestion();
                start.Name = _locationName;
                start.Latitude = _latitude;
                start.Longitude = _longitude;
            }
            using (LocationForm dialog = new LocationForm(start, _language))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return false;
                _latitude = dialog.ResultLatitude;
                _longitude = dialog.ResultLongitude;
                _locationName = dialog.ResultName;
                _locateError = null;
                UpdateUi(DateTime.Now);
                SetNotice(T("位置已更新", "Location updated"));
                return true;
            }
        }

        // ---------- Time pickers ----------
        private void SyncTimePickers()
        {
            if (_timeStart == null) return;
            _suppressTimeEvents = true;
            try
            {
                DateTime b = new DateTime(2000, 1, 1);
                DateTime startValue = b.AddMinutes(_startMinutes);
                DateTime endValue = b.AddMinutes(_endMinutes);
                if (_timeStart.Value != startValue) _timeStart.Value = startValue;
                if (_timeEnd.Value != endValue) _timeEnd.Value = endValue;
            }
            finally
            {
                _suppressTimeEvents = false;
            }
        }

        private void OnTimeChanged(object sender, EventArgs e)
        {
            if (_suppressTimeEvents || !_uiReady) return;
            _startMinutes = _timeStart.Value.Hour * 60 + _timeStart.Value.Minute;
            _endMinutes = _timeEnd.Value.Hour * 60 + _timeEnd.Value.Minute;
            _notice = null;
            UpdateUi(DateTime.Now);
        }

        // ---------- Actions ----------
        private void OnInstallClicked(object sender, EventArgs e)
        {
            if (_mode == SunThemeMode.Solar && !HasLocationDraft)
            {
                if (_locating) return;
                if (EditLocation()) InstallNow();
                return;
            }
            InstallNow();
        }

        private void InstallNow()
        {
            LastUiError = null;
            SunThemeState draft = MakeDraft();
            try
            {
                ScheduleInstaller.Validate(draft, _language);
            }
            catch (Exception ex)
            {
                ShowWarning("SunTheme", ex.Message);
                return;
            }
            string warning = null;
            try
            {
                warning = _installer.Install(draft, DateTime.Now, _language);
            }
            catch (Exception ex)
            {
                try { _installer.RefreshTasks(); } catch { }
                UpdateUi(DateTime.Now);
                ShowWarning("SunTheme", T("无法写入系统定时任务：\n\n" + ex.Message +
                    "\n\n如果提示拒绝访问，请确认任务计划程序服务可用，并且没有被安全软件阻止。",
                    "Could not install the Windows schedule:\n\n" + ex.Message +
                    "\n\nIf access is denied, check that Task Scheduler is available and not blocked by security software."),
                    true);
                return;
            }
            UpdateUi(DateTime.Now);
            if (warning != null)
            {
                SetNotice(T("定时任务已写入系统，有需要注意的事项",
                    "Schedule installed with something to note"));
                ShowWarning("SunTheme", warning, true);
            }
            else
            {
                SetNotice(T("已写入 Windows 系统任务 · 现在可以关闭并删除本程序",
                    "Windows schedule installed · You can now close and delete this app"));
            }
        }

        private void OnRestoreClicked(object sender, EventArgs e)
        {
            LastUiError = null;
            try
            {
                string warning = _installer.RestoreOriginal(_language);
                UpdateUi(DateTime.Now);
                if (!string.IsNullOrEmpty(warning))
                {
                    SetNotice(T("已移除定时任务，但部分显示器设置未能恢复",
                        "Schedule removed, but some display settings were not restored"));
                    ShowWarning("SunTheme", warning, true);
                    return;
                }
            }
            catch (Exception ex)
            {
                try { _installer.RefreshTasks(); } catch { }
                UpdateUi(DateTime.Now);
                ShowWarning("SunTheme", T("无法恢复原设置：\n\n" + ex.Message,
                    "Could not restore the original settings:\n\n" + ex.Message), true);
                return;
            }
            SetNotice(T("已移除定时任务，并恢复启用前的设置",
                "Windows schedule removed · Original settings restored"));
        }

        private void OnLightClicked(object sender, EventArgs e)
        {
            LastUiError = null;
            try
            {
                string warning = _installer.RestoreDefaultLight(_language);
                UpdateUi(DateTime.Now);
                if (!string.IsNullOrEmpty(warning))
                {
                    SetNotice(T("已移除定时任务，但部分显示器设置未能恢复",
                        "Schedule removed, but some display settings were not restored"));
                    ShowWarning("SunTheme", warning, true);
                    return;
                }
            }
            catch (Exception ex)
            {
                try { _installer.RefreshTasks(); } catch { }
                UpdateUi(DateTime.Now);
                ShowWarning("SunTheme", T("无法恢复 Windows 默认浅色：\n\n" + ex.Message,
                    "Could not apply the Windows default light mode:\n\n" + ex.Message), true);
                return;
            }
            SetNotice(T("已移除定时任务，并设为 Windows 默认浅色",
                "Windows schedule removed · Windows default light applied"));
        }

        private void ShowWarning(string title, string text, bool warningIcon = false)
        {
            if (SuppressMessageBoxes)
            {
                LastUiError = text;
                return;
            }
            MessageBox.Show(this, text, title, MessageBoxButtons.OK,
                warningIcon ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
        }

        private void SetNotice(string text)
        {
            _notice = text;
            _noticeUntil = DateTime.Now.AddSeconds(7);
            UpdateUi(DateTime.Now);
        }

        // ---------- UI state ----------
        private float ComputeStatusPillWidth()
        {
            string text = _installer.AnyInstalled ? T("系统定时已生效", "Schedule active") : T("尚未写入系统", "Not scheduled");
            return S(22f) + S(6f) + S(6f) + MeasureW(text, _fPill);
        }

        private void SwitchLanguage(UiLanguage language)
        {
            if (_language == language)
            {
                UpdateUi(DateTime.Now);
                return;
            }
            _language = language;
            try { _languagePreference.Save(language); } catch { }
            _notice = null;
            ApplyLanguageToControls();
            UpdateUi(DateTime.Now);
        }

        private void UpdateUi(DateTime now)
        {
            if (!_uiReady || IsDisposed) return;
            try { _snapshot = _theme.ReadSnapshot(); } catch { }
            SunThemeState draft = MakeDraft();
            _plan = PlanBuilder.Build(now, draft, _language);
            bool installed = _installer.AnyInstalled;
            bool matched = installed && _installer.SavedMatches(draft) && _plan != null && _plan.Valid;
            bool locatingInstall = _mode == SunThemeMode.Solar && _locating && !HasLocationDraft;
            bool runningAmbient = _installer.Saved != null && _installer.Saved.AmbientEnabled;

            // ---- Install/update button ----
            string installText;
            ButtonGlyph glyph;
            bool canClick;
            if (locatingInstall)
            {
                installText = T("正在获取位置…", "Finding location…");
                glyph = ButtonGlyph.Clock;
                canClick = false;
            }
            else if (installed && matched)
            {
                installText = T("系统定时已写入", "Schedule installed");
                glyph = ButtonGlyph.Check;
                canClick = true;
            }
            else if (installed)
            {
                installText = T("更新系统定时任务", "Update Windows schedule");
                glyph = ButtonGlyph.Clock;
                canClick = _plan == null || _plan.Valid;
            }
            else
            {
                installText = T("写入系统定时任务", "Install Windows schedule");
                glyph = ButtonGlyph.Clock;
                canClick = _plan == null || _plan.Valid;
            }
            if (_btnInstall.Text != installText) _btnInstall.Text = installText;
            if (_btnInstall.Glyph != glyph) _btnInstall.Glyph = glyph;
            _btnInstall.DisabledFill = canClick ? DeepGreen : DeepGreenLocating;
            _btnInstall.Enabled = canClick;
            _btnInstall.Invalidate();

            _btnRestore.Enabled = _installer.CanRestoreOriginal;
            _btnLight.Enabled = true;

            // ---- Mode segmented buttons ----
            StyleModeButton(_btnModeSolar, _mode == SunThemeMode.Solar);
            StyleModeButton(_btnModeCustom, _mode == SunThemeMode.Custom);
            StyleLanguageButton(_btnLangZh, _language == UiLanguage.Chinese);
            StyleLanguageButton(_btnLangEn, _language == UiLanguage.English);

            // ---- All-display rhythm toggle (draft; applies on Install) ----
            bool solarMode = _mode == SunThemeMode.Solar;
            bool ambientOn = solarMode && _ambientChoice;
            _btnAmbient.Enabled = solarMode;
            _btnAmbient.Text = solarMode ? (ambientOn ? T("开启", "On") : T("关闭", "Off"))
                : T("仅日出日落", "Solar only");
            _btnAmbient.Glyph = ambientOn ? ButtonGlyph.Check : ButtonGlyph.None;
            _btnAmbient.NormalFill = ambientOn ? SuccessBg : SecondaryFill;
            _btnAmbient.HoverFill = ambientOn ? Color.FromArgb(0xDD, 0xEA, 0xDF) : SecondaryHover;
            _btnAmbient.PressedFill = ambientOn ? Color.FromArgb(0xD2, 0xE3, 0xD5) : SecondaryPressed;
            _btnAmbient.NormalTextColor = ambientOn ? Success : InkSoft;
            _btnAmbient.BorderColor = ambientOn ? Color.FromArgb(0xC8, 0xDC, 0xC8) : SecondaryBorder;
            _btnAmbient.HoverBorderColor = ambientOn ? Color.FromArgb(0xB8, 0xD0, 0xBA) : Color.FromArgb(0xCF, 0xC3, 0xB1);
            _btnAmbient.DisabledFill = SecondaryDisabledFill;
            _btnAmbient.DisabledTextColor = InkGhost;
            _btnAmbient.DisabledBorderColor = SecondaryDisabledBorder;
            _btnAmbient.AccessibleName = !solarMode
                ? T("全显示器调节仅支持日出日落模式，当前不可用", "All-display rhythm is available in sunrise/sunset mode only")
                : (ambientOn ? T("所有显示器调节：已选择开启，点击关闭", "All-display rhythm: selected on; activate to turn off")
                    : T("所有显示器调节：关闭，点击开启", "All-display rhythm: off; activate to turn on"));
            _btnAmbient.Invalidate();

            // ---- Time pickers ----
            bool custom = _mode == SunThemeMode.Custom;
            if (_timeStart.Visible != custom) _timeStart.Visible = custom;
            if (_timeEnd.Visible != custom) _timeEnd.Visible = custom;
            SyncTimePickers();

            // ---- Location draft / link inside the options card ----
            if (_mode == SunThemeMode.Solar)
            {
                _btnLocation.Visible = true;
                string linkText = HasLocationDraft ? T("更改", "Change")
                    : (_locating ? T("手动选择", "Choose manually") : T("选择位置", "Choose"));
                if (_btnLocation.Text != linkText)
                {
                    _btnLocation.Text = linkText;
                    _btnLocation.AccessibleName = HasLocationDraft ? T("更改位置", "Change location")
                        : (_locating ? T("手动选择位置", "Choose location manually") : T("选择位置", "Choose location"));
                }
                int linkW = _btnLocation.PreferredButtonWidth();
                _btnLocation.SetBounds(SI(InnerR) - linkW, SI(OptionsY + 27f), linkW, SI(26f));
                _optionLocText = HasLocationDraft ? GeoLocator.LocalizeLocationName(_locationName, _language)
                    : (_locating ? T("正在定位…", "Finding location…") : T("尚未设置位置", "No location yet"));
                int maxText = _btnLocation.Left - SI(10f) - SI(70f);
                _optionLocTruncated = MeasureW(_optionLocText, _fOptValue) > maxText;
            }
            else
            {
                _btnLocation.Visible = false;
            }

            // ---- Description under the main button ----
            if (locatingInstall)
                _installDescription = T("正在通过 IP 粗略定位所在城市，仅用于计算日出与日落时间",
                    "Finding your city from your IP address (for sunrise and sunset times only)");
            else if (!installed)
            {
                if (solarMode && _ambientChoice)
                    _installDescription = T("写入后：主题由 Windows 切换；亮度与夜览由轻量调节器每 8 秒调节。",
                        "After install: Windows theme + light adjuster for brightness/Night Light.");
                else
                    _installDescription = T("只需设置一次：到点由 Windows 自动切换，无需后台运行。",
                        "Set it once — Windows switches on time, no background app needed.");
            }
            else if (matched)
            {
                if (runningAmbient)
                    _installDescription = T("全显示器调节正在后台运行；本程序现在可以关闭并删除。",
                        "All-display rhythm is running in the background. You can now close and delete this app.");
                else
                    _installDescription = T("已写入 Windows 任务计划程序；本程序现在可以关闭并删除。",
                        "Saved in Windows Task Scheduler. You can now close and delete this app.");
            }
            else
                _installDescription = T("当前设置尚未写入；点击“更新系统定时任务”后生效（原任务仍在运行）。",
                    "Not applied yet. Click “Update Windows schedule” (the old schedule still runs).");

            string spoken = _installDescription + (_language == UiLanguage.English ? " Current: " : " 当前") + SnapshotLabel();
            if (_plan != null && _plan.Valid)
                spoken += (_language == UiLanguage.English ? ", " : "，") + _plan.PhaseLabel;
            AccessibleDescription = spoken + (_language == UiLanguage.English ? "." : "。");
            Invalidate();
        }

        private void StyleModeButton(FlatButton button, bool selected)
        {
            Color fill = selected ? Card : SegmentBg;
            button.NormalFill = fill;
            button.HoverFill = selected ? Card : Color.FromArgb(0xF0, 0xEA, 0xDF);
            button.PressedFill = selected ? Card : Color.FromArgb(0xE6, 0xDE, 0xCF);
            button.DisabledFill = fill;
            button.NormalTextColor = selected ? Ink : InkSoft;
            button.BorderColor = selected ? CardBorder : SegmentBg;
            button.HoverBorderColor = selected ? CardBorder : Color.FromArgb(0xDA, 0xD1, 0xC2);
            button.DisabledBorderColor = selected ? CardBorder : SegmentBg;
            button.Invalidate();
        }

        private void StyleLanguageButton(FlatButton button, bool selected)
        {
            Color fill = selected ? Card : NeutralBg;
            button.NormalFill = fill;
            button.HoverFill = fill;
            button.PressedFill = selected ? Card : Color.FromArgb(0xE6, 0xDE, 0xD0);
            button.DisabledFill = fill;
            button.NormalTextColor = selected ? Ink : InkSoft;
            button.BorderColor = selected ? CardBorder : NeutralBg;
            button.HoverBorderColor = selected ? CardBorder : Color.FromArgb(0xE1, 0xD9, 0xCB);
            button.DisabledBorderColor = selected ? CardBorder : NeutralBg;
            button.Invalidate();
        }

        // ---------- Painting ----------
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Paper);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (!_uiReady) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            DateTime now = DateTime.Now;
            if (_snapshot == null) _snapshot = new ThemeSnapshot { AppsLight = true, SystemLight = true };

            DrawTitleBar(g);
            DrawHero(g, now);
            DrawingUtil.FillRounded(g, R(24f, SegY, 512f, 44f), S(16f), SegmentBg);
            DrawOptionsCard(g);
            DrawAmbientCard(g);
            DrawInstallDescription(g);
            DrawInfoCard(g);
            DrawStopHeading(g);
            DrawStopCard(g);
            DrawFooter(g, now);
        }

        private void DrawTitleBar(Graphics g)
        {
            DrawBrandMark(g, new RectangleF(S(24f), S(12f), S(27f), S(27f)));
            float brandX = S(24f + 27f + 9f);
            RectangleF brandRect = new RectangleF(brandX, 0f, S(150f), S(51f));
            TextRenderer.DrawText(g, "SunTheme", _fBrand, Rectangle.Round(brandRect), Ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding |
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            float subX = brandX + MeasureW("SunTheme", _fBrand) + S(9f);
            RectangleF subRect = new RectangleF(subX, 0f, S(150f), S(51f));
            TextRenderer.DrawText(g, T("日光节律", "Daylight rhythm"), _fBrandSub, Rectangle.Round(subRect), InkFaint,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding |
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            // Backing pill for the two-option language toggle (the buttons are child controls).
            DrawingUtil.FillRounded(g, R(368f, 10f, 92f, 30f), S(15f), NeutralBg);
        }

        private void DrawBrandMark(Graphics g, RectangleF box)
        {
            GraphicsState state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath clip = DrawingUtil.RoundRect(box, box.Width * 0.27f))
            {
                g.SetClip(clip, CombineMode.Intersect);
                using (LinearGradientBrush bg = new LinearGradientBrush(box,
                    Color.FromArgb(0x2B, 0x4D, 0x42), Color.FromArgb(0x18, 0x32, 0x2B), LinearGradientMode.Vertical))
                    g.FillRectangle(bg, box);
                RectangleF sun = new RectangleF(box.X + box.Width * 0.23f, box.Y + box.Height * 0.24f,
                    box.Width * 0.54f, box.Height * 0.54f);
                using (LinearGradientBrush sb = new LinearGradientBrush(sun,
                    Color.FromArgb(0xFF, 0xE3, 0xA4), Color.FromArgb(0xF0, 0x9C, 0x46), LinearGradientMode.Vertical))
                    g.FillEllipse(sb, sun);
                float crest = box.Y + box.Height * 0.69f;
                using (SolidBrush hill = new SolidBrush(Color.FromArgb(0x1A, 0x37, 0x2F)))
                    g.FillRectangle(hill, box.X, crest + box.Height * 0.025f, box.Width, box.Height);
                using (Pen pen = new Pen(Color.FromArgb(0xFF, 0xEF, 0xCF), Math.Max(1.2f, box.Width * 0.052f)))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    g.DrawLine(pen, box.X + box.Width * 0.10f, crest + box.Height * 0.06f,
                        box.X + box.Width * 0.90f, crest - box.Height * 0.015f);
                }
            }
            g.Restore(state);
        }

        private void DrawHero(Graphics g, DateTime now)
        {
            RectangleF card = R(HeroX, HeroY, HeroW, HeroH);
            DrawingUtil.FillRounded(g, card, S(24f), Card);
            DrawCardBorder(g, card, S(24f));
            DrawHeaderRow(g, now);
            DrawHeroTitle(g, now);
            DrawTimeline(g, now);
            DrawNextRow(g, now);
        }

        private void DrawCardBorder(Graphics g, RectangleF rect, float radius)
        {
            RectangleF r = rect;
            r.Inflate(-0.5f, -0.5f);
            DrawingUtil.DrawRounded(g, r, radius, CardBorder, Math.Max(1f, S(1f)));
        }

        private void DrawHeaderRow(Graphics g, DateTime now)
        {
            string left;
            if (_language == UiLanguage.English)
                left = "Current appearance  ·  " + now.ToString("MMM d, ddd", CultureInfo.InvariantCulture);
            else
                left = "系统当前外观  ·  " + now.ToString("M月d日", CultureInfo.InvariantCulture) +
                       " 周" + WeekdayName(now.DayOfWeek);
            TextRenderer.DrawText(g, left, _fMeta,
                new Rectangle(SI(InnerL), SI(HeroY + 18f), SI(330f), SI(24f)), InkFaint,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);

            bool installed = _installer.AnyInstalled;
            string text = installed ? T("系统定时已生效", "Schedule active") : T("尚未写入系统", "Not scheduled");
            float pad = S(11f);
            float dot = S(6f);
            float gap = S(6f);
            float textW = MeasureW(text, _fPill);
            float pillW = pad * 2f + dot + gap + textW;
            RectangleF pill = new RectangleF(S(InnerR) - pillW, S(HeroY + 18f), pillW, S(24f));
            Color bg = installed ? SuccessBg : NeutralBg;
            Color fg = installed ? Success : InkSoft;
            Color dotColor = installed ? Color.FromArgb(0x2E, 0x97, 0x6A) : Color.FromArgb(0xAE, 0xA4, 0x94);
            DrawingUtil.FillRounded(g, pill, S(12f), bg);
            using (SolidBrush db = new SolidBrush(dotColor))
                g.FillEllipse(db, pill.X + pad, pill.Y + (pill.Height - dot) / 2f, dot, dot);
            RectangleF r = new RectangleF(pill.X + pad + dot + gap, pill.Y, textW + S(2f), pill.Height);
            TextRenderer.DrawText(g, text, _fPill, Rectangle.Round(r), fg,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        }

        private void DrawHeroTitle(Graphics g, DateTime now)
        {
            string label = SnapshotLabel();
            float titleTop = S(HeroY + 42f);
            float titleH = S(38f);
            RectangleF titleRect = new RectangleF(S(InnerL), titleTop, S(350f), titleH);
            TextRenderer.DrawText(g, label, _fHeroTitle, Rectangle.Round(titleRect), Ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            if (_plan != null && _plan.Valid && !string.IsNullOrEmpty(_plan.PhaseLabel))
            {
                string phase = _plan.PhaseLabel;
                bool day = _plan.DesiredLight;
                Color bg = day ? AccentWarmBg : NightBg;
                Color fg = day ? AccentDark : NightInk;
                Color glyphColor = day ? Accent : NightGlyph;
                float glyphW = S(13f);
                float pad = S(10f);
                float gap = S(5f);
                float textW = MeasureW(phase, _fPill);
                float pw = pad * 2f + glyphW + gap + textW;
                float ph = S(24f);
                float px = S(InnerL) + MeasureW(label, _fHeroTitle) + S(12f);
                float centerY = titleTop + titleH / 2f;
                RectangleF pill = new RectangleF(px, centerY - ph / 2f, pw, ph);
                DrawingUtil.FillRounded(g, pill, ph / 2f, bg);
                RectangleF gr = new RectangleF(pill.X + pad, pill.Y + (ph - glyphW) / 2f, glyphW, glyphW);
                if (day) GlyphPainter.Draw(g, ButtonGlyph.Sun, gr, glyphColor, Math.Max(1.2f, S(1.4f)));
                else GlyphPainter.DrawMoon(g, gr, glyphColor, bg);
                RectangleF tr = new RectangleF(gr.Right + gap, pill.Y, textW + S(2f), ph);
                TextRenderer.DrawText(g, phase, _fPill, Rectangle.Round(tr), fg,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            }
            RectangleF clockRect = new RectangleF(S(InnerR - 150f), titleTop, S(150f), titleH);
            TextRenderer.DrawText(g, now.ToString("HH:mm", CultureInfo.InvariantCulture), _fClock,
                Rectangle.Round(clockRect), Ink,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        }

        private void DrawTimeline(Graphics g, DateTime now)
        {
            RectangleF band = R(InnerL, HeroY + 108f, InnerR - InnerL, 17f);
            float labelTop = S(HeroY + 85f);
            float labelH = S(17f);
            float fNow = (float)((now.Hour * 3600 + now.Minute * 60 + now.Second) / 86400.0);

            if (_plan == null)
            {
                DrawSimpleBand(g, band, Color.FromArgb(0xEA, 0xE2, 0xD5), Color.FromArgb(0xE1, 0xD8, 0xC9));
                TextRenderer.DrawText(g, T("设置位置后显示日出与日落", "Set a location to see sunrise and sunset"), _fBandLabel,
                    new Rectangle((int)band.X, (int)labelTop, (int)band.Width, (int)labelH), InkFaint,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                DrawTimelineTicks(g, band);
                return;
            }
            if (!_plan.Valid)
            {
                DrawSimpleBand(g, band, Color.FromArgb(0xEA, 0xE2, 0xD5), Color.FromArgb(0xE1, 0xD8, 0xC9));
                TextRenderer.DrawText(g, T("请先调整浅色时段", "Adjust the light hours first"), _fBandLabel,
                    new Rectangle((int)band.X, (int)labelTop, (int)band.Width, (int)labelH), InkSoft,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                DrawTimelineTicks(g, band);
                return;
            }

            if (_plan.IsSolar)
            {
                if (_plan.IsPolar)
                {
                    if (_plan.DesiredLight)
                        DrawSimpleBand(g, band, Color.FromArgb(0xF8, 0xE1, 0xAE), Color.FromArgb(0xF2, 0xC7, 0x7A));
                    else
                        DrawSimpleBand(g, band, Color.FromArgb(0x1C, 0x24, 0x36), Color.FromArgb(0x2C, 0x39, 0x56));
                    TextRenderer.DrawText(g, _plan.DesiredLight
                            ? T("今日极昼 · 太阳全天不落", "Polar day · the sun stays up all day")
                            : T("今日极夜 · 太阳全天不升", "Polar night · the sun stays down all day"),
                        _fBandLabel, new Rectangle((int)band.X, (int)labelTop, (int)band.Width, (int)labelH), InkSoft,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                        TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                }
                else
                {
                    DrawBandGradient(g, band, _plan.Spans[0].Start, _plan.Spans[0].End);
                }
            }
            else
            {
                DrawCustomBand(g, band, _plan);
            }

            if (_plan.Markers.Count > 0) DrawEventMarkers(g, band, labelTop, labelH, _plan.Markers);
            DrawTimelineTicks(g, band);
            DrawCurrentMarker(g, band, fNow);
        }

        private void DrawEventMarkers(Graphics g, RectangleF band, float top, float height, List<TimelineMarker> markers)
        {
            List<TimelineMarker> sorted = new List<TimelineMarker>(markers);
            sorted.Sort(delegate(TimelineMarker a, TimelineMarker b) { return a.At.CompareTo(b.At); });
            float dot = S(6f);
            float gap = S(5f);
            float[] widths = new float[sorted.Count];
            float[] lefts = new float[sorted.Count];
            for (int i = 0; i < sorted.Count; i++)
            {
                widths[i] = dot + gap + MeasureW(sorted[i].Label, _fBandLabel);
                lefts[i] = band.X + band.Width * sorted[i].At - widths[i] / 2f;
                lefts[i] = ClampF(lefts[i], band.X, band.Right - widths[i]);
            }
            if (sorted.Count == 2 && lefts[0] + widths[0] + S(8f) > lefts[1])
            {
                lefts[0] = band.X;
                lefts[1] = band.Right - widths[1];
            }
            for (int i = 0; i < sorted.Count; i++)
            {
                Color dotColor = sorted[i].Kind == 0 ? Color.FromArgb(0xCF, 0x7E, 0x37) : Color.FromArgb(0x65, 0x77, 0x9B);
                using (SolidBrush db = new SolidBrush(dotColor))
                    g.FillEllipse(db, lefts[i], top + (height - dot) / 2f, dot, dot);
                RectangleF textRect = new RectangleF(lefts[i] + dot + gap, top, S(190f), height);
                TextRenderer.DrawText(g, sorted[i].Label, _fBandLabel, Rectangle.Round(textRect), InkSoft,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            }
        }

        private static void DrawSimpleBand(Graphics g, RectangleF band, Color c1, Color c2)
        {
            using (GraphicsPath path = DrawingUtil.RoundRect(band, band.Height / 2f))
            using (LinearGradientBrush b = new LinearGradientBrush(band, c1, c2, LinearGradientMode.Horizontal))
                g.FillPath(b, path);
        }

        private static void DrawBandGradient(Graphics g, RectangleF band, float fSun, float fSet)
        {
            Color nightA = Color.FromArgb(0x1B, 0x23, 0x34);
            Color nightB = Color.FromArgb(0x22, 0x2D, 0x44);
            Color sunrise = Color.FromArgb(0xE4, 0xA1, 0x58);
            Color morning = Color.FromArgb(0xF7, 0xDF, 0xAB);
            Color noon = Color.FromArgb(0xFC, 0xEB, 0xCB);
            Color afternoon = Color.FromArgb(0xF8, 0xE2, 0xB1);
            Color sunset = Color.FromArgb(0xE6, 0xA1, 0x5A);
            List<float> positions = new List<float>();
            List<Color> colors = new List<Color>();
            AddStop(positions, colors, 0f, nightA);
            AddStop(positions, colors, fSun - 0.045f, nightB);
            AddStop(positions, colors, fSun, sunrise);
            AddStop(positions, colors, fSun + 0.05f, morning);
            AddStop(positions, colors, (fSun + fSet) / 2f, noon);
            AddStop(positions, colors, fSet - 0.05f, afternoon);
            AddStop(positions, colors, fSet, sunset);
            AddStop(positions, colors, fSet + 0.045f, nightB);
            AddStop(positions, colors, 1f, nightA);
            if (positions[positions.Count - 1] < 0.999f)
            {
                positions.Add(1f);
                colors.Add(nightA);
            }
            FillColorBlendBand(g, band, positions, colors);
        }

        private static void FillColorBlendBand(Graphics g, RectangleF band, List<float> positions, List<Color> colors)
        {
            using (GraphicsPath clip = DrawingUtil.RoundRect(band, band.Height / 2f))
            using (LinearGradientBrush brush = new LinearGradientBrush(band, Color.Black, Color.White, LinearGradientMode.Horizontal))
            {
                ColorBlend blend = new ColorBlend();
                blend.Positions = positions.ToArray();
                blend.Colors = colors.ToArray();
                brush.InterpolationColors = blend;
                GraphicsState state = g.Save();
                g.SetClip(clip, CombineMode.Intersect);
                g.FillRectangle(brush, band);
                g.Restore(state);
            }
        }

        private static void AddStop(List<float> positions, List<Color> colors, float p, Color c)
        {
            if (float.IsNaN(p)) return;
            if (p < 0f) p = 0f;
            if (p > 1f) p = 1f;
            if (positions.Count > 0 && p <= positions[positions.Count - 1] + 0.0006f) return;
            positions.Add(p);
            colors.Add(c);
        }

        private static Color LerpColor(Color a, Color b, float t)
        {
            if (t < 0f) t = 0f;
            if (t > 1f) t = 1f;
            return Color.FromArgb(
                (int)Math.Round(a.A + (b.A - a.A) * t),
                (int)Math.Round(a.R + (b.R - a.R) * t),
                (int)Math.Round(a.G + (b.G - a.G) * t),
                (int)Math.Round(a.B + (b.B - a.B) * t));
        }

        /// <summary>Sampled warm-day/cool-night gradient for an arbitrary custom window (including overnight).</summary>
        private static void DrawCustomBand(Graphics g, RectangleF band, PlanPreview plan)
        {
            Color night = Color.FromArgb(0x1B, 0x23, 0x34);
            Color edge = Color.FromArgb(0xE6, 0xA2, 0x5A);
            Color mid = Color.FromArgb(0xFB, 0xEC, 0xC9);
            float start = plan.Markers[0].At;
            float end = plan.Markers[1].At;
            float length = end - start;
            if (length <= 0f) length += 1f;
            const int steps = 192;
            List<float> positions = new List<float>();
            List<Color> colors = new List<Color>();
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float q = t - start;
                if (q < 0f) q += 1f;
                q /= length;
                Color c;
                if (q <= 1f)
                {
                    float tri = 1f - Math.Abs(q * 2f - 1f);
                    c = LerpColor(edge, mid, tri);
                }
                else
                {
                    float gap = q - 1f; // 0 at the light->dark boundary, 1 at dark->light
                    float gapLength = 1f - length;
                    float dist = Math.Min(gap, 1f - gap) * gapLength;
                    if (dist < 0.045f)
                        c = LerpColor(night, edge, 1f - dist / 0.045f);
                    else
                        c = night;
                }
                positions.Add(t);
                colors.Add(c);
            }
            FillColorBlendBand(g, band, positions, colors);
        }

        private static void DrawCurrentMarker(Graphics g, RectangleF band, float fNow)
        {
            float markerR = 8.5f * (band.Height / 17f);
            float mx = band.X + band.Width * fNow;
            mx = Math.Max(band.X + markerR, Math.Min(band.Right - markerR, mx));
            float my = band.Y + band.Height / 2f;
            float outlineWidth = Math.Max(1.5f, band.Height * 0.10f);
            using (SolidBrush wb = new SolidBrush(Color.FromArgb(0xFF, 0xFA, 0xF1)))
                g.FillEllipse(wb, mx - markerR, my - markerR, markerR * 2f, markerR * 2f);
            using (Pen outline = new Pen(Color.FromArgb(0x2A, 0x28, 0x22), outlineWidth))
                g.DrawEllipse(outline, mx - markerR, my - markerR, markerR * 2f, markerR * 2f);
            float ir = markerR * 0.38f;
            using (SolidBrush ib = new SolidBrush(Color.FromArgb(0x2A, 0x28, 0x22)))
                g.FillEllipse(ib, mx - ir, my - ir, ir * 2f, ir * 2f);
        }

        private void DrawTimelineTicks(Graphics g, RectangleF band)
        {
            string[] labels = new string[] { "00:00", "06:00", "12:00", "18:00", "24:00" };
            float top = S(HeroY + 128f);
            float h = S(15f);
            for (int i = 0; i < labels.Length; i++)
            {
                float center = band.X + band.Width * (i / 4f);
                float w = S(48f);
                RectangleF r;
                TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine |
                                        TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter;
                if (i == 0) { r = new RectangleF(band.X, top, w, h); flags |= TextFormatFlags.Left; }
                else if (i == labels.Length - 1) { r = new RectangleF(band.Right - w, top, w, h); flags |= TextFormatFlags.Right; }
                else { r = new RectangleF(center - w / 2f, top, w, h); flags |= TextFormatFlags.HorizontalCenter; }
                TextRenderer.DrawText(g, labels[i], _fTick, Rectangle.Round(r), InkFaint, flags);
            }
        }

        private void DrawNextRow(Graphics g, DateTime now)
        {
            float dividerY = S(HeroY + 156f);
            using (Pen div = new Pen(Color.FromArgb(0xEC, 0xE5, 0xD9), Math.Max(1f, S(1f))))
                g.DrawLine(div, S(InnerL), dividerY, S(InnerR), dividerY);
            TextRenderer.DrawText(g, T("下一次切换", "Next switch"), _fSmallLabel,
                new Rectangle(SI(InnerL), SI(HeroY + 165f), SI(220f), SI(16f)), InkFaint,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);

            string value = "";
            string countdown = "";
            Color valueColor = Ink;
            bool showCountdown = true;
            if (_plan == null)
            {
                value = T("设置位置后显示日出与日落", "Set a location to see sunrise and sunset");
                valueColor = InkGhost;
                showCountdown = false;
            }
            else if (!_plan.Valid)
            {
                value = _plan.ErrorText;
                valueColor = AccentDark;
                showCountdown = false;
            }
            else if (!_plan.NextKnown)
            {
                if (_plan.IsPolar)
                    value = _plan.DesiredLight
                        ? T("极昼期间 · 全天保持浅色模式", "Polar day · light mode all day")
                        : T("极夜期间 · 全天保持深色模式", "Polar night · dark mode all day");
                else
                    value = T("暂无下一次切换", "No upcoming switch");
                countdown = "—";
                valueColor = InkSoft;
            }
            else if (_plan.NextAt.HasValue)
            {
                string mode = _plan.NextIsLight ? T("浅色模式", "Light mode") : T("深色模式", "Dark mode");
                string prefix = _plan.NextIsTomorrow ? T("明日", "Tomorrow ") : "";
                if (_plan.NextIsPolarBoundary)
                    value = prefix + _plan.NextKind + T("开始", " begins") + "  →  " + mode;
                else
                    value = prefix + _plan.NextKind + " " +
                            TimeText.RoundMinute(_plan.NextAt.Value).ToString("HH:mm", CultureInfo.InvariantCulture) +
                            "  →  " + mode;
                countdown = TimeText.FormatCountdown(_plan.NextAt.Value - now);
            }

            RectangleF valueRect = new RectangleF(S(InnerL), S(HeroY + 184f), S(325f), S(22f));
            TextRenderer.DrawText(g, value, _fValue, Rectangle.Round(valueRect), valueColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            if (showCountdown)
            {
                RectangleF countRect = new RectangleF(S(InnerR - 112f), S(HeroY + 184f), S(112f), S(22f));
                TextRenderer.DrawText(g, countdown, _fValue, Rectangle.Round(countRect), Ink,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            }
        }

        private void DrawOptionsCard(Graphics g)
        {
            RectangleF card = R(24f, OptionsY, 512f, OptionsH);
            DrawingUtil.FillRounded(g, card, S(20f), Card);
            DrawCardBorder(g, card, S(20f));
            if (_mode == SunThemeMode.Solar)
            {
                DrawPin(g, new RectangleF(S(44f), S(OptionsY + 23f), S(15f), S(15f)),
                    HasLocationDraft ? InkSoft : InkGhost, Card);
                TextRenderer.DrawText(g, T("所在位置", "Location"), _fFieldLabel,
                    new Rectangle(SI(70f), SI(OptionsY + 10f), SI(300f), SI(17f)), InkFaint,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                float valueX = S(70f);
                float valueRight = _btnLocation.Visible ? _btnLocation.Left - S(8f) : S(InnerR);
                RectangleF vr = new RectangleF(valueX, S(OptionsY + 26f), Math.Max(S(20f), valueRight - valueX), S(28f));
                TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                                        TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
                if (_optionLocTruncated) flags |= TextFormatFlags.EndEllipsis;
                TextRenderer.DrawText(g, _optionLocText, _fOptValue, Rectangle.Round(vr),
                    HasLocationDraft ? Ink : InkSoft, flags);
                TextRenderer.DrawText(g, T("日出日落按本机时区每天重算；自动定位只取大致城市。",
                    "Recalculated daily in local time · Auto-location is city-level only."), _fHint,
                    new Rectangle(SI(44f), SI(OptionsY + 68f), SI(472f), SI(18f)), InkFaint,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
            }
            else
            {
                TextRenderer.DrawText(g, T("浅色时段开始", "Light hours start"), _fFieldLabel,
                    new Rectangle(SI(44f), SI(OptionsY + 10f), SI(229f), SI(17f)), InkSoft,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, T("浅色时段结束", "Light hours end"), _fFieldLabel,
                    new Rectangle(SI(285f), SI(OptionsY + 10f), SI(229f), SI(17f)), InkSoft,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, T("此时段内为浅色，其余时间为深色；结束早于开始表示跨夜。",
                    "Light in this window, dark otherwise · End before start = overnight."), _fHint,
                    new Rectangle(SI(44f), SI(OptionsY + 71f), SI(472f), SI(18f)), InkFaint,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
            }
        }

        private void DrawAmbientCard(Graphics g)
        {
            bool solar = _mode == SunThemeMode.Solar;
            RectangleF card = R(24f, AmbientY, 512f, AmbientH);
            DrawingUtil.FillRounded(g, card, S(20f), Card);
            DrawCardBorder(g, card, S(20f));
            TextRenderer.DrawText(g, T("所有显示器调节", "All-display rhythm"), _fFieldLabel,
                new Rectangle(SI(44f), SI(AmbientY + 10f), SI(330f), SI(21f)), solar ? Ink : InkFaint,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            string line1, line2;
            if (solar)
            {
                line1 = T("亮度 35–60% · 对比度 75 · Windows 夜览 3800–6500K",
                    "Brightness 35–60% · Contrast 75 · Windows Night Light 3800–6500K");
                line2 = T("开启后需轻量后台调节器（每 8 秒检查）；显示器需支持 DDC/CI。",
                    "Needs a light background adjuster (8s checks) · DDC/CI monitors required.");
            }
            else
            {
                line1 = T("仅日出日落模式提供；自定义时段只切换 Windows 主题。",
                    "Available in sunrise/sunset mode only; custom hours switches the theme only.");
                line2 = T("切回“日出日落”即可启用亮度、对比度与夜览调节。",
                    "Switch back to Sunrise & sunset to enable brightness, contrast and Night Light.");
            }
            TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
            TextRenderer.DrawText(g, line1, _fHint,
                new Rectangle(SI(44f), SI(AmbientY + 43f), SI(472f), SI(18f)), InkSoft, flags);
            TextRenderer.DrawText(g, line2, _fHint,
                new Rectangle(SI(44f), SI(AmbientY + 62f), SI(472f), SI(18f)), InkFaint, flags);
        }

        private static void DrawPin(Graphics g, RectangleF b, Color color, Color hole)
        {
            float r = b.Width * 0.36f;
            float cx = b.X + b.Width / 2f;
            float cy = b.Y + b.Height * 0.40f;
            using (SolidBrush brush = new SolidBrush(color))
            {
                g.FillEllipse(brush, cx - r, cy - r, r * 2f, r * 2f);
                PointF[] tail = new PointF[]
                {
                    new PointF(cx - r * 0.62f, cy + r * 0.55f),
                    new PointF(cx + r * 0.62f, cy + r * 0.55f),
                    new PointF(cx, b.Bottom)
                };
                g.FillPolygon(brush, tail);
            }
            using (SolidBrush brush = new SolidBrush(hole))
            {
                float hr = r * 0.42f;
                g.FillEllipse(brush, cx - hr, cy - hr, hr * 2f, hr * 2f);
            }
        }

        private void DrawInstallDescription(Graphics g)
        {
            TextRenderer.DrawText(g, _installDescription, _fDesc,
                new Rectangle(SI(28f), SI(DescY), SI(506f), SI(18f)), InkSoft,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }

        private void DrawInfoCard(Graphics g)
        {
            RectangleF card = R(24f, InfoY, 512f, InfoH);
            DrawingUtil.FillRounded(g, card, S(18f), InfoBg);
            RectangleF border = card;
            border.Inflate(-0.5f, -0.5f);
            DrawingUtil.DrawRounded(g, border, S(18f), InfoBorder, Math.Max(1f, S(1f)));
            DrawInfoRow(g, S(InfoY + 10f), ButtonGlyph.Clock,
                T("到点没开机？不用管", "PC off at switch time?"),
                T("下次开机并登录后，会自动切到当时该用的浅色或深色。",
                    "Next time you turn on and sign in, it sets the mode that fits then."));
            bool ambientEnabled = _installer.Saved != null && _installer.Saved.AmbientEnabled;
            if (ambientEnabled)
            {
                DrawInfoRow(g, S(InfoY + 47f), ButtonGlyph.Clock,
                    T("全显示器调节已启用", "All-display rhythm is enabled"),
                    T("轻量调节器每 8 秒检查一次；关闭该功能并写入后自动移除。",
                        "A light adjuster checks every 8s; turn the feature off and update to remove it."));
            }
            else if (_mode == SunThemeMode.Solar && _ambientChoice)
            {
                DrawInfoRow(g, S(InfoY + 47f), ButtonGlyph.Clock,
                    T("全显示器调节需要轻量后台调节器", "All-display rhythm needs a background adjuster"),
                    T("写入后随登录启动；关闭该功能并更新后自动移除。",
                        "Starts at sign-in after install; turn it off and update to remove."));
            }
            else
            {
                DrawInfoRow(g, S(InfoY + 47f), ButtonGlyph.Check,
                    T("用一次就能删掉", "Use it once, then delete it"),
                    T("没有后台常驻程序，不占电脑性能，也不会拖慢电脑。",
                        "No background app stays running, so it won't slow down your PC."));
            }
        }

        private void DrawInfoRow(Graphics g, float titleTop, ButtonGlyph glyph, string title, string detail)
        {
            float icon = S(15f);
            GlyphPainter.Draw(g, glyph, new RectangleF(S(45f), titleTop + S(1f), icon, icon),
                Success, Math.Max(1.4f, S(1.6f)));
            TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
            TextRenderer.DrawText(g, title, _fInfoTitle,
                new Rectangle(SI(70f), (int)titleTop, SI(438f), SI(17f)), Ink, flags);
            TextRenderer.DrawText(g, detail, _fHint,
                new Rectangle(SI(70f), (int)(titleTop + S(17f)), SI(438f), SI(16f)), InkSoft, flags);
        }

        private void DrawStopHeading(Graphics g)
        {
            TextRenderer.DrawText(g, T("停止与恢复", "Stop & restore"), _fStopBtn,
                new Rectangle(SI(28f), SI(StopHeadY), SI(160f), SI(20f)), Ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, T("移除 Windows 定时任务，还原外观", "Remove tasks and restore your look"), _fHint,
                new Rectangle(SI(260f), SI(StopHeadY), SI(WinW - 260f - 28f), SI(20f)), InkFaint,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        }

        private void DrawStopCard(Graphics g)
        {
            RectangleF card = R(StopCardX, StopCardY, StopCardW, StopCardH);
            DrawingUtil.FillRounded(g, card, S(20f), Card);
            DrawCardBorder(g, card, S(20f));

            ThemeBackup backup = _installer.Saved != null ? _installer.Saved.Backup : null;
            bool ambientBackup = _installer.Saved != null && _installer.Saved.AmbientBackup != null;
            string title, detail;
            if (backup != null)
            {
                bool apps = ThemeService.BackupValueLight(backup.Apps);
                bool sys = ThemeService.BackupValueLight(backup.System);
                string summary;
                if (apps == sys)
                {
                    summary = apps ? T("浅色模式", "Light mode") : T("深色模式", "Dark mode");
                }
                else
                {
                    string appsText = apps ? T("浅色", "light") : T("深色", "dark");
                    string sysText = sys ? T("浅色", "light") : T("深色", "dark");
                    summary = T("应用" + appsText + " · 系统" + sysText, "Apps " + appsText + " · System " + sysText);
                }
                title = T("启用前：", "Before: ") + summary;
                detail = ambientBackup
                    ? T("恢复主题、亮度、对比度与夜览", "Restore theme, brightness, contrast & Night Light")
                    : T("恢复原来的应用与系统外观", "Restore the original app + system look");
            }
            else
            {
                title = T("尚无启用前备份", "No original backup yet");
                detail = T("首次写入系统定时后可用", "Available after you install a schedule");
            }
            DrawStopText(g, StopRow1Y, title, detail, backup != null);
            DrawStopText(g, StopRow2Y, T("Windows 默认浅色外观", "Windows default light"),
                ambientBackup ? T("移除任务，恢复显示器设置并设为浅色", "Remove tasks, restore displays, use light")
                    : T("移除定时任务，并把应用与系统设为浅色", "Remove the schedule and switch to light"), true);
        }

        private void DrawStopText(Graphics g, float rowY, string title, string detail, bool available)
        {
            Color titleColor = available ? Ink : InkFaint;
            TextRenderer.DrawText(g, title, _fStopTitle,
                new Rectangle(SI(StopTextX), SI(rowY + 2f), SI(StopTextW), SI(18f)), titleColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, detail, _fStopDesc,
                new Rectangle(SI(StopTextX), SI(rowY + 21f), SI(StopTextW), SI(17f)), InkFaint,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }

        private void DrawFooter(Graphics g, DateTime now)
        {
            float top = S(FooterY);
            if (_notice != null && now < _noticeUntil)
            {
                int textW = MeasureW(_notice, _fFooter);
                float glyph = S(14f);
                float gap = S(6f);
                float startX = (Width - (textW + glyph + gap)) / 2f;
                GlyphPainter.Draw(g, ButtonGlyph.Check, new RectangleF(startX, top + (S(18f) - glyph) / 2f, glyph, glyph),
                    Success, Math.Max(1.4f, S(1.6f)));
                TextRenderer.DrawText(g, _notice, _fFooter,
                    new Rectangle((int)(startX + glyph + gap), (int)top, textW + 4, SI(18f)), Success,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            }
            else
            {
                bool ambientEnabled = _installer.Saved != null && _installer.Saved.AmbientEnabled;
                bool ambientDraft = _mode == SunThemeMode.Solar && _ambientChoice;
                string footer;
                if (ambientEnabled)
                    footer = T("全显示器调节由轻量后台调节器执行 · 其余由 Windows 执行",
                        "All-display rhythm runs in a light background adjuster · Windows handles the rest");
                else if (ambientDraft)
                    footer = T("开启全显示器调节后需保留轻量后台调节器 · 关闭后自动移除",
                        "All-display rhythm needs a light background adjuster · turn it off to remove");
                else
                    footer = T("写入后无需后台运行 · 本程序可以关闭并删除",
                        "No background app · Close and delete this app after setup");
                TextRenderer.DrawText(g, footer, _fFooter,
                    new Rectangle(0, (int)top, Width, SI(18f)), InkFaint,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            }
        }

        private static float ClampF(float v, float min, float max)
        {
            if (max < min) return min;
            return Math.Max(min, Math.Min(max, v));
        }
    }
}
