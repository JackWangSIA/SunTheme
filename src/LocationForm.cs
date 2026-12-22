using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace SunTheme
{
    /// <summary>Modal place picker: city list or manual latitude/longitude.</summary>
    internal sealed class LocationForm : Form
    {
        private const float LogicalW = 440f;
        private const float LogicalH = 402f;

        private readonly PlaceSuggestion _start;
        private readonly UiLanguage _language;
        private float _scale = 1f;
        private bool _built;
        private bool _sync;
        private readonly List<Font> _fonts = new List<Font>();
        private Font _fTitle, _fBody, _fLabel, _fHint, _fInput, _fCombo, _fButton;
        private ComboBox _cities;
        private TextBox _latBox;
        private TextBox _lonBox;
        private FlatButton _save;
        private FlatButton _cancel;
        private Label _lblCity;
        private Label _lblLat;
        private Label _lblLon;
        private Label _hint;
        private Label _privacy;
        private Label _title;
        private Label _desc;

        public double ResultLatitude { get; private set; }
        public double ResultLongitude { get; private set; }
        public string ResultName { get; private set; }

        public LocationForm(PlaceSuggestion start) : this(start, UiLanguage.Chinese) { }

        public LocationForm(PlaceSuggestion start, UiLanguage language)
        {
            _start = start;
            _language = language;
            ResultLatitude = start != null ? start.Latitude : 0;
            ResultLongitude = start != null ? start.Longitude : 0;
            ResultName = "";

            Text = T("选择位置 · SunTheme", "Choose location · SunTheme");
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Color.FromArgb(0xF5, 0xF1, 0xE8);
            KeyPreview = false;
        }

        private string T(string zh, string en)
        {
            return _language == UiLanguage.English ? en : zh;
        }

        private float S(float logical) { return logical * _scale; }
        private int SI(float logical) { return (int)Math.Round(logical * _scale); }

        private Font AddFont(string family, float px, FontStyle style)
        {
            Font f = new Font(family, px * _scale, style, GraphicsUnit.Pixel);
            _fonts.Add(f);
            return f;
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            if (_built) return;
            _built = true;
            int dpi = 96;
            try { dpi = DeviceDpi; } catch { dpi = 96; }
            if (dpi <= 0) dpi = 96;
            _scale = dpi / 96f;
            ClientSize = new Size(SI(LogicalW), SI(LogicalH));
            BuildUi();
            PopulateFields();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            NativeMethods.SendMessage(_latBox.Handle, NativeMethods.EM_SETCUEBANNER, new IntPtr(1), T("例如 31.2304", "e.g. 31.2304"));
            NativeMethods.SendMessage(_lonBox.Handle, NativeMethods.EM_SETCUEBANNER, new IntPtr(1), T("例如 121.4737", "e.g. 121.4737"));
        }

        private void BuildUi()
        {
            string ui = UiFonts.Pick("Microsoft YaHei UI", "Microsoft YaHei", "Segoe UI", "SimSun");
            _fTitle = AddFont(ui, 22f, FontStyle.Bold);
            _fBody = AddFont(ui, 12.5f, FontStyle.Regular);
            _fLabel = AddFont(ui, 12.5f, FontStyle.Bold);
            _fHint = AddFont(ui, 11.5f, FontStyle.Regular);
            _fInput = AddFont(ui, 14f, FontStyle.Regular);
            _fCombo = AddFont(ui, 13f, FontStyle.Regular);
            _fButton = AddFont(ui, 13.5f, FontStyle.Bold);

            Color ink = Color.FromArgb(0x27, 0x25, 0x20);
            Color soft = Color.FromArgb(0x6E, 0x67, 0x5B);
            Color faint = Color.FromArgb(0x96, 0x8E, 0x80);
            Color card = Color.FromArgb(0xFF, 0xFD, 0xF8);
            Color paper = Color.FromArgb(0xF5, 0xF1, 0xE8);

            _title = MakeLabel(T("选择位置", "Choose a location"), _fTitle, ink, 26f, 20f, 388f, 34f);
            _desc = MakeLabel(T("日出日落时间会因城市略有不同。选择离你最近的城市，\r\n或直接输入经纬度。",
                "Sunrise and sunset vary by city. Pick the nearest city,\r\nor enter latitude and longitude."), _fBody, soft, 26f, 58f, 388f, 42f);
            _lblCity = MakeLabel(T("城市", "City"), _fLabel, soft, 26f, 108f, 388f, 20f);

            _cities = new ComboBox();
            _cities.DropDownStyle = ComboBoxStyle.DropDownList;
            _cities.FlatStyle = FlatStyle.Flat;
            _cities.Font = _fCombo;
            _cities.ForeColor = ink;
            _cities.BackColor = card;
            _cities.IntegralHeight = false;
            _cities.MaxDropDownItems = 14;
            _cities.DropDownHeight = SI(310f);
            _cities.Bounds = new Rectangle(SI(26f), SI(131f), SI(388f), SI(34f));
            _cities.Items.Add(T("自定义经纬度", "Custom latitude / longitude"));
            foreach (CityInfo city in GeoLocator.Cities) _cities.Items.Add(GeoLocator.CityDisplayName(city, _language));
            _cities.SelectedIndexChanged += OnCityChanged;
            _cities.AccessibleName = T("城市", "City");

            _lblLat = MakeLabel(T("纬度（-90 ~ 90）", "Latitude (-90 to 90)"), _fLabel, soft, 26f, 177f, 188f, 20f);
            _lblLon = MakeLabel(T("经度（-180 ~ 180）", "Longitude (-180 to 180)"), _fLabel, soft, 226f, 177f, 188f, 20f);

            _latBox = MakeTextBox(26f, 200f, 188f);
            _lonBox = MakeTextBox(226f, 200f, 188f);
            _latBox.AccessibleName = T("纬度", "Latitude");
            _lonBox.AccessibleName = T("经度", "Longitude");
            _latBox.TextChanged += OnCoordinateChanged;
            _lonBox.TextChanged += OnCoordinateChanged;

            _hint = MakeLabel(T("北纬、东经为正；例如北京约为 39.90, 116.41。",
                "North and east are positive. Beijing: about 39.90, 116.41."), _fHint, faint, 26f, 239f, 388f, 20f);
            _privacy = MakeLabel(T("自动定位只会把你的 IP 发给公共定位服务，用于粗略判断城市；\r\n手动选择城市完全在本机完成，不会联网。",
                "Auto-location sends your IP to a public service for a rough city.\r\nManual choice stays on this PC; no network is used."),
                _fHint, faint, 26f, 268f, 388f, 34f);

            _cancel = MakeDialogButton(T("取消", "Cancel"), false, 190f, 337f, 92f);
            _cancel.DialogResult = DialogResult.Cancel;
            _cancel.Click += delegate { Close(); };
            _save = MakeDialogButton(T("保存位置", "Save location"), true, 294f, 337f, 120f);
            _save.Click += OnSaveClicked;
            _save.AccessibleName = T("保存位置", "Save location");
            _cancel.AccessibleName = T("取消", "Cancel");

            AcceptButton = _save;
            CancelButton = _cancel;

            Controls.Add(_title);
            Controls.Add(_desc);
            Controls.Add(_lblCity);
            Controls.Add(_cities);
            Controls.Add(_lblLat);
            Controls.Add(_lblLon);
            Controls.Add(_latBox);
            Controls.Add(_lonBox);
            Controls.Add(_hint);
            Controls.Add(_privacy);
            Controls.Add(_cancel);
            Controls.Add(_save);
        }

        private Label MakeLabel(string text, Font font, Color color, float x, float y, float w, float h)
        {
            Label label = new Label();
            label.AutoSize = false;
            label.BackColor = Color.Transparent;
            label.ForeColor = color;
            label.Font = font;
            label.Text = text;
            label.UseMnemonic = false;
            label.Bounds = new Rectangle(SI(x), SI(y), SI(w), SI(h));
            return label;
        }

        private TextBox MakeTextBox(float x, float y, float w)
        {
            TextBox box = new TextBox();
            box.BorderStyle = BorderStyle.FixedSingle;
            box.BackColor = Color.FromArgb(0xFF, 0xFD, 0xF8);
            box.ForeColor = Color.FromArgb(0x27, 0x25, 0x20);
            box.Font = _fInput;
            box.AutoSize = false;
            box.MaxLength = 20;
            box.Bounds = new Rectangle(SI(x), SI(y), SI(w), SI(32f));
            return box;
        }

        private FlatButton MakeDialogButton(string text, bool primary, float x, float y, float w)
        {
            FlatButton b = new FlatButton();
            b.SurfaceColor = Color.FromArgb(0xF5, 0xF1, 0xE8);
            b.Text = text;
            b.Font = _fButton;
            b.CornerRadius = S(12f);
            b.Bounds = new Rectangle(SI(x), SI(y), SI(w), SI(42f));
            if (primary)
            {
                b.NormalFill = Color.FromArgb(0x20, 0x3D, 0x34);
                b.HoverFill = Color.FromArgb(0x2A, 0x4D, 0x42);
                b.PressedFill = Color.FromArgb(0x18, 0x2F, 0x28);
                b.DisabledFill = Color.FromArgb(0x79, 0x90, 0x87);
                b.NormalTextColor = Color.FromArgb(0xFF, 0xFA, 0xF1);
                b.DisabledTextColor = Color.FromArgb(0xFF, 0xFA, 0xF1);
                b.Glyph = ButtonGlyph.None;
            }
            else
            {
                b.BorderWidth = Math.Max(1f, S(1f));
                b.NormalFill = Color.FromArgb(0xFF, 0xFE, 0xFA);
                b.HoverFill = Color.FromArgb(0xF6, 0xF0, 0xE5);
                b.PressedFill = Color.FromArgb(0xEE, 0xE6, 0xD7);
                b.DisabledFill = Color.FromArgb(0xFB, 0xF8, 0xF2);
                b.NormalTextColor = Color.FromArgb(0x27, 0x25, 0x20);
                b.DisabledTextColor = Color.FromArgb(0xBA, 0xB1, 0xA3);
                b.BorderColor = Color.FromArgb(0xDC, 0xD3, 0xC3);
                b.HoverBorderColor = Color.FromArgb(0xCF, 0xC3, 0xB1);
                b.DisabledBorderColor = Color.FromArgb(0xEC, 0xE6, 0xDC);
            }
            return b;
        }

        private void PopulateFields()
        {
            _sync = true;
            try
            {
                if (_start != null &&
                    (Math.Abs(_start.Latitude) > 0.000001 || Math.Abs(_start.Longitude) > 0.000001))
                {
                    int cityIndex = -1;
                    for (int i = 0; i < GeoLocator.Cities.Length; i++)
                    {
                        CityInfo c = GeoLocator.Cities[i];
                        bool near = Math.Abs(c.Latitude - _start.Latitude) < 0.0001 &&
                                    Math.Abs(c.Longitude - _start.Longitude) < 0.0001;
                        if (near || string.Equals(_start.Name, c.Name, StringComparison.Ordinal))
                        {
                            cityIndex = i;
                            break;
                        }
                    }
                    if (cityIndex >= 0)
                    {
                        CityInfo city = GeoLocator.Cities[cityIndex];
                        _cities.SelectedIndex = cityIndex + 1;
                        _latBox.Text = FormatCoordinate(city.Latitude);
                        _lonBox.Text = FormatCoordinate(city.Longitude);
                    }
                    else
                    {
                        _cities.SelectedIndex = 0;
                        _latBox.Text = FormatCoordinate(_start.Latitude);
                        _lonBox.Text = FormatCoordinate(_start.Longitude);
                    }
                }
                else
                {
                    _cities.SelectedIndex = 0;
                    _latBox.Text = "";
                    _lonBox.Text = "";
                }
            }
            finally
            {
                _sync = false;
            }
        }

        private static string FormatCoordinate(double value)
        {
            return value.ToString("0.######", CultureInfo.InvariantCulture);
        }

        private void OnCityChanged(object sender, EventArgs e)
        {
            if (_sync || !_built) return;
            int index = _cities.SelectedIndex;
            if (index <= 0) return;
            CityInfo city = GeoLocator.Cities[index - 1];
            _sync = true;
            try
            {
                _latBox.Text = FormatCoordinate(city.Latitude);
                _lonBox.Text = FormatCoordinate(city.Longitude);
            }
            finally
            {
                _sync = false;
            }
        }

        private void OnCoordinateChanged(object sender, EventArgs e)
        {
            if (_sync || !_built) return;
            if (_cities.SelectedIndex != 0)
            {
                _sync = true;
                try { _cities.SelectedIndex = 0; }
                finally { _sync = false; }
            }
        }

        private void OnSaveClicked(object sender, EventArgs e)
        {
            double latitude, longitude;
            if (!TryParseCoordinate(_latBox.Text, out latitude) || latitude < -90.0 || latitude > 90.0)
            {
                MessageBox.Show(this, T("请输入有效的纬度：-90 到 90 之间的数字。", "Enter a valid latitude: a number from -90 to 90."),
                    T("选择位置", "Choose location"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                _latBox.Focus();
                _latBox.SelectAll();
                return;
            }
            if (!TryParseCoordinate(_lonBox.Text, out longitude) || longitude < -180.0 || longitude > 180.0)
            {
                MessageBox.Show(this, T("请输入有效的经度：-180 到 180 之间的数字。", "Enter a valid longitude: a number from -180 to 180."),
                    T("选择位置", "Choose location"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                _lonBox.Focus();
                _lonBox.SelectAll();
                return;
            }

            int index = _cities.SelectedIndex;
            if (index > 0)
            {
                CityInfo city = GeoLocator.Cities[index - 1];
                ResultName = city.Name;
                ResultLatitude = city.Latitude;
                ResultLongitude = city.Longitude;
            }
            else
            {
                ResultName = "自定义位置";
                ResultLatitude = latitude;
                ResultLongitude = longitude;
            }
            DialogResult = DialogResult.OK;
            Close();
        }

        private static bool TryParseCoordinate(string text, out double value)
        {
            value = 0;
            if (string.IsNullOrEmpty(text)) return false;
            string cleaned = text.Trim().Replace('，', '.').Replace(',', '.').Replace('°', ' ');
            cleaned = cleaned.Replace("北纬", "").Replace("南纬", "").Replace("东经", "").Replace("西经", "");
            cleaned = cleaned.Trim();
            return double.TryParse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
                   !double.IsNaN(value) && !double.IsInfinity(value);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                foreach (Font f in _fonts)
                {
                    try { f.Dispose(); } catch { }
                }
                _fonts.Clear();
            }
            base.Dispose(disposing);
        }
    }
}
