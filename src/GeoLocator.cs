using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;

namespace SunTheme
{
    internal sealed class CityInfo
    {
        public string Name;
        public double Latitude;
        public double Longitude;
        public string Aliases;

        public string EnglishName
        {
            get
            {
                string[] parts = Aliases.Split(',');
                return parts[0].Trim();
            }
        }

        public CityInfo(string name, double latitude, double longitude, string aliases)
        {
            Name = name;
            Latitude = latitude;
            Longitude = longitude;
            Aliases = aliases;
        }
    }

    internal sealed class PlaceSuggestion
    {
        public string Name;
        public double Latitude;
        public double Longitude;
        public string Provider;
        public int? OffsetMinutes;
        public string RawCity;
        public string RawRegion;
        public string CountryCode;
    }

    /// <summary>
    /// Optional convenience: a coarse city from the public IP, using public HTTPS JSON endpoints.
    /// Failure is always non-fatal — the user can pick a nearby city or enter coordinates manually.
    /// </summary>
    internal static class GeoLocator
    {
        private const double EarthRadiusKm = 6371.0;
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
        private static readonly Dictionary<string, string> NameAliases;
        private static readonly Dictionary<string, string> ChineseToForeignEnglish;

        // Curated list of Chinese cities with approximate city-centre coordinates.
        public static readonly CityInfo[] Cities = new CityInfo[]
        {
            new CityInfo("北京", 39.9042, 116.4074, "Beijing"),
            new CityInfo("上海", 31.2304, 121.4737, "Shanghai"),
            new CityInfo("天津", 39.0842, 117.2009, "Tianjin"),
            new CityInfo("重庆", 29.5630, 106.5516, "Chongqing"),
            new CityInfo("广州", 23.1291, 113.2644, "Guangzhou,Canton"),
            new CityInfo("深圳", 22.5431, 114.0579, "Shenzhen"),
            new CityInfo("哈尔滨", 45.8038, 126.5349, "Harbin"),
            new CityInfo("长春", 43.8171, 125.3235, "Changchun"),
            new CityInfo("沈阳", 41.8057, 123.4315, "Shenyang"),
            new CityInfo("呼和浩特", 40.8424, 111.7490, "Hohhot,Huhehaote"),
            new CityInfo("石家庄", 38.0428, 114.5149, "Shijiazhuang"),
            new CityInfo("太原", 37.8706, 112.5489, "Taiyuan"),
            new CityInfo("济南", 36.6512, 117.1201, "Jinan"),
            new CityInfo("郑州", 34.7466, 113.6253, "Zhengzhou"),
            new CityInfo("西安", 34.3416, 108.9398, "Xi'an,Xian"),
            new CityInfo("兰州", 36.0611, 103.8343, "Lanzhou"),
            new CityInfo("西宁", 36.6171, 101.7782, "Xining"),
            new CityInfo("银川", 38.4872, 106.2309, "Yinchuan"),
            new CityInfo("乌鲁木齐", 43.8256, 87.6168, "Urumqi,Ürümqi"),
            new CityInfo("拉萨", 29.6500, 91.1000, "Lhasa"),
            new CityInfo("成都", 30.5728, 104.0668, "Chengdu"),
            new CityInfo("昆明", 25.0389, 102.7183, "Kunming"),
            new CityInfo("贵阳", 26.6470, 106.6302, "Guiyang"),
            new CityInfo("南宁", 22.8170, 108.3665, "Nanning"),
            new CityInfo("海口", 20.0440, 110.3417, "Haikou"),
            new CityInfo("长沙", 28.2282, 112.9388, "Changsha"),
            new CityInfo("武汉", 30.5928, 114.3055, "Wuhan"),
            new CityInfo("南昌", 28.6820, 115.8579, "Nanchang"),
            new CityInfo("合肥", 31.8206, 117.2272, "Hefei"),
            new CityInfo("南京", 32.0603, 118.7969, "Nanjing"),
            new CityInfo("杭州", 30.2741, 120.1551, "Hangzhou"),
            new CityInfo("福州", 26.0745, 119.2965, "Fuzhou"),
            new CityInfo("台北", 25.0330, 121.5654, "Taipei"),
            new CityInfo("香港", 22.3193, 114.1694, "Hong Kong,HongKong"),
            new CityInfo("澳门", 22.1987, 113.5439, "Macau,Macao"),
            new CityInfo("青岛", 36.0671, 120.3826, "Qingdao"),
            new CityInfo("大连", 38.9140, 121.6147, "Dalian"),
            new CityInfo("厦门", 24.4798, 118.0894, "Xiamen,Amoy"),
            new CityInfo("苏州", 31.2989, 120.5853, "Suzhou"),
            new CityInfo("宁波", 29.8683, 121.5440, "Ningbo"),
            new CityInfo("无锡", 31.4912, 120.3119, "Wuxi"),
            new CityInfo("温州", 28.0010, 120.6994, "Wenzhou"),
            new CityInfo("佛山", 23.0215, 113.1214, "Foshan"),
            new CityInfo("东莞", 23.0207, 113.7518, "Dongguan"),
            new CityInfo("珠海", 22.2707, 113.5767, "Zhuhai"),
            new CityInfo("三亚", 18.2528, 109.5120, "Sanya"),
            new CityInfo("桂林", 25.2742, 110.2991, "Guilin"),
            new CityInfo("丽江", 26.8721, 100.2299, "Lijiang"),
            new CityInfo("喀什", 39.4704, 75.9898, "Kashgar,Kashi"),
            new CityInfo("漠河", 52.9720, 122.5372, "Mohe"),
            new CityInfo("满洲里", 49.5978, 117.3786, "Manzhouli"),
            new CityInfo("延吉", 42.8913, 129.5089, "Yanji"),
            new CityInfo("敦煌", 40.1421, 94.6620, "Dunhuang")
        };

        private static readonly Dictionary<string, string> ExtraTranslations = new Dictionary<string, string>
        {
            { "singapore", "新加坡" }, { "tokyo", "东京" }, { "osaka", "大阪" }, { "seoul", "首尔" },
            { "london", "伦敦" }, { "paris", "巴黎" }, { "newyork", "纽约" }, { "losangeles", "洛杉矶" },
            { "sanfrancisco", "旧金山" }, { "seattle", "西雅图" }, { "sydney", "悉尼" }, { "melbourne", "墨尔本" },
            { "vancouver", "温哥华" }, { "toronto", "多伦多" }, { "berlin", "柏林" }, { "frankfurt", "法兰克福" },
            { "amsterdam", "阿姆斯特丹" }, { "zurich", "苏黎世" }, { "moscow", "莫斯科" }, { "bangkok", "曼谷" },
            { "kualalumpur", "吉隆坡" }, { "jakarta", "雅加达" }, { "manila", "马尼拉" }, { "hanoi", "河内" },
            { "hochiminh", "胡志明市" }, { "hochiminhcity", "胡志明市" }, { "dubai", "迪拜" },
            { "newdelhi", "新德里" }, { "mumbai", "孟买" }, { "rome", "罗马" }, { "madrid", "马德里" },
            { "chicago", "芝加哥" }, { "boston", "波士顿" }, { "washington", "华盛顿" }, { "auckland", "奥克兰" }
        };

        static GeoLocator()
        {
            // Run after all static field initializers (Cities must exist before aliases are built).
            NameAliases = BuildAliases();
            ChineseToForeignEnglish = new Dictionary<string, string>
            {
                { "新加坡", "Singapore" }, { "东京", "Tokyo" }, { "大阪", "Osaka" }, { "首尔", "Seoul" },
                { "伦敦", "London" }, { "巴黎", "Paris" }, { "纽约", "New York" }, { "洛杉矶", "Los Angeles" },
                { "旧金山", "San Francisco" }, { "西雅图", "Seattle" }, { "悉尼", "Sydney" }, { "墨尔本", "Melbourne" },
                { "温哥华", "Vancouver" }, { "多伦多", "Toronto" }, { "柏林", "Berlin" }, { "法兰克福", "Frankfurt" },
                { "阿姆斯特丹", "Amsterdam" }, { "苏黎世", "Zurich" }, { "莫斯科", "Moscow" }, { "曼谷", "Bangkok" },
                { "吉隆坡", "Kuala Lumpur" }, { "雅加达", "Jakarta" }, { "马尼拉", "Manila" }, { "河内", "Hanoi" },
                { "胡志明市", "Ho Chi Minh City" }, { "迪拜", "Dubai" }, { "新德里", "New Delhi" },
                { "孟买", "Mumbai" }, { "罗马", "Rome" }, { "马德里", "Madrid" }, { "芝加哥", "Chicago" },
                { "波士顿", "Boston" }, { "华盛顿", "Washington" }, { "奥克兰", "Auckland" }
            };
        }

        private static Dictionary<string, string> BuildAliases()
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (CityInfo city in Cities)
            {
                map[Key(city.Name)] = city.Name;
                map[Key(city.Name + "市")] = city.Name;
                foreach (string alias in city.Aliases.Split(','))
                    map[Key(alias)] = city.Name;
            }
            foreach (KeyValuePair<string, string> pair in ExtraTranslations)
                map[pair.Key] = pair.Value;
            return map;
        }

        private static string Key(string value)
        {
            if (value == null) return "";
            StringBuilder sb = new StringBuilder();
            foreach (char ch in value.Trim().ToLowerInvariant())
            {
                if (char.IsWhiteSpace(ch) || ch == '\'' || ch == '’' || ch == '-' || ch == '.') continue;
                sb.Append(ch);
            }
            return sb.ToString();
        }

        public static string TranslateCity(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return null;
            string result;
            if (NameAliases.TryGetValue(Key(raw), out result)) return result;
            return null;
        }

        public static string CityDisplayName(CityInfo city, UiLanguage language)
        {
            if (city == null) return "";
            return language == UiLanguage.English ? city.EnglishName : city.Name;
        }

        /// <summary>Converts stored location names between the Chinese canonical form and English display names.</summary>
        public static string LocalizeLocationName(string name, UiLanguage language)
        {
            if (string.IsNullOrEmpty(name)) return "";
            if (language == UiLanguage.Chinese)
            {
                string translated = TranslateCity(name);
                if (!string.IsNullOrEmpty(translated)) return translated;
                if (name.EndsWith("附近", StringComparison.Ordinal))
                {
                    string baseName = name.Substring(0, name.Length - 2);
                    string baseZh = TranslateCity(baseName);
                    if (!string.IsNullOrEmpty(baseZh)) return baseZh + "附近";
                }
                return name;
            }

            if (name == "自定义位置") return "Custom location";
            if (name.EndsWith("附近", StringComparison.Ordinal))
            {
                string baseName = name.Substring(0, name.Length - 2);
                string englishBase = EnglishForChinesePlace(baseName);
                if (englishBase != null) return "Near " + englishBase;
            }
            string english = EnglishForChinesePlace(name);
            if (english != null) return english;
            return name;
        }

        private static string EnglishForChinesePlace(string name)
        {
            foreach (CityInfo city in Cities)
                if (string.Equals(city.Name, name, StringComparison.Ordinal)) return city.EnglishName;
            string english;
            if (ChineseToForeignEnglish.TryGetValue(name, out english)) return english;
            return null;
        }

        public static CityInfo FindNearest(double latitude, double longitude, double maxKm)
        {
            CityInfo best = null;
            double bestDistance = double.MaxValue;
            foreach (CityInfo city in Cities)
            {
                double d = DistanceKm(latitude, longitude, city.Latitude, city.Longitude);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = city;
                }
            }
            if (best != null && bestDistance <= maxKm) return best;
            return null;
        }

        private static double DistanceKm(double lat1, double lon1, double lat2, double lon2)
        {
            double dLat = (lat2 - lat1) * Math.PI / 180.0;
            double dLon = (lon2 - lon1) * Math.PI / 180.0;
            double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                       Math.Cos(lat1 * Math.PI / 180.0) * Math.Cos(lat2 * Math.PI / 180.0) *
                       Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
            double c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(Math.Max(0.0, 1 - a)));
            return EarthRadiusKm * c;
        }

        public static string FriendlyName(string rawCity, string rawRegion, string countryCode, double latitude, double longitude)
        {
            string raw = (rawCity ?? "").Trim();
            string translated = TranslateCity(raw);
            if (!string.IsNullOrEmpty(translated)) return translated;

            if (string.Equals(countryCode, "CN", StringComparison.OrdinalIgnoreCase))
            {
                CityInfo nearest = FindNearest(latitude, longitude, 160.0);
                if (nearest != null) return nearest.Name + "附近";
                if (raw.Length > 0) return raw;
                translated = TranslateCity(rawRegion);
                if (!string.IsNullOrEmpty(translated)) return translated;
                return "中国";
            }

            if (raw.Length > 0) return raw;
            translated = TranslateCity(rawRegion);
            if (!string.IsNullOrEmpty(translated)) return translated;
            return "自动定位位置";
        }

        private static int LocalOffsetMinutes()
        {
            return (int)TimeZoneInfo.Local.GetUtcOffset(DateTime.Now).TotalMinutes;
        }

        public static PlaceSuggestion LocateByIp(out string error)
        {
            List<string> errors = new List<string>();
            string[] names = new string[] { "ipapi.co", "get.geojs.io", "ipwho.is" };
            for (int i = 0; i < names.Length; i++)
            {
                try
                {
                    PlaceSuggestion p;
                    if (i == 0) p = FromIpApi();
                    else if (i == 1) p = FromGeoJs();
                    else p = FromIpWho();

                    if (p == null)
                    {
                        errors.Add(names[i] + ": 返回的数据不完整");
                        continue;
                    }
                    if (p.OffsetMinutes.HasValue &&
                        Math.Abs(p.OffsetMinutes.Value - LocalOffsetMinutes()) > 90)
                    {
                        errors.Add(names[i] + ": 时区与本机不一致（可能使用了代理）");
                        continue;
                    }
                    p.Name = FriendlyName(p.RawCity, p.RawRegion, p.CountryCode, p.Latitude, p.Longitude);
                    error = null;
                    return p;
                }
                catch (Exception ex)
                {
                    errors.Add(names[i] + ": " + ShortError(ex));
                }
            }
            error = string.Join("；", errors.ToArray());
            return null;
        }

        private static string ShortError(Exception ex)
        {
            WebException we = ex as WebException;
            if (we != null && we.Response != null)
            {
                HttpWebResponse response = we.Response as HttpWebResponse;
                if (response != null) return "HTTP " + (int)response.StatusCode;
            }
            return ex.Message;
        }

        private static PlaceSuggestion FromIpApi()
        {
            Dictionary<string, object> d = FetchJson("https://ipapi.co/json/", 4500);
            if (d == null) return null;
            double? lat = Number(d, "latitude");
            double? lon = Number(d, "longitude");
            if (!lat.HasValue || !lon.HasValue) return null;
            PlaceSuggestion p = new PlaceSuggestion();
            p.Latitude = lat.Value;
            p.Longitude = lon.Value;
            p.RawCity = Text(d, "city");
            p.RawRegion = Text(d, "region");
            p.CountryCode = Text(d, "country_code");
            p.Provider = "ipapi.co";
            p.OffsetMinutes = ParseOffset(Text(d, "utc_offset"));
            return Valid(p);
        }

        private static PlaceSuggestion FromGeoJs()
        {
            Dictionary<string, object> d = FetchJson("https://get.geojs.io/v1/ip/geo.json", 4500);
            if (d == null) return null;
            double? lat = Number(d, "latitude");
            double? lon = Number(d, "longitude");
            if (!lat.HasValue || !lon.HasValue) return null;
            PlaceSuggestion p = new PlaceSuggestion();
            p.Latitude = lat.Value;
            p.Longitude = lon.Value;
            p.RawCity = Text(d, "city");
            p.RawRegion = Text(d, "region");
            p.CountryCode = Text(d, "country_code");
            p.Provider = "get.geojs.io";
            return Valid(p);
        }

        private static PlaceSuggestion FromIpWho()
        {
            Dictionary<string, object> d = FetchJson("https://ipwho.is/?lang=zh-CN", 4500);
            if (d == null) return null;
            object success;
            if (d.TryGetValue("success", out success) && success is bool && !(bool)success) return null;
            double? lat = Number(d, "latitude");
            double? lon = Number(d, "longitude");
            if (!lat.HasValue || !lon.HasValue) return null;
            PlaceSuggestion p = new PlaceSuggestion();
            p.Latitude = lat.Value;
            p.Longitude = lon.Value;
            p.RawCity = Text(d, "city");
            p.RawRegion = Text(d, "region");
            p.CountryCode = Text(d, "country_code");
            p.Provider = "ipwho.is";
            Dictionary<string, object> timezone;
            d.TryGetValue("timezone", out success);
            timezone = success as Dictionary<string, object>;
            if (timezone != null)
            {
                double? seconds = Number(timezone, "offset");
                if (seconds.HasValue) p.OffsetMinutes = (int)Math.Round(seconds.Value / 60.0);
            }
            return Valid(p);
        }

        private static PlaceSuggestion Valid(PlaceSuggestion p)
        {
            if (double.IsNaN(p.Latitude) || double.IsInfinity(p.Latitude) ||
                double.IsNaN(p.Longitude) || double.IsInfinity(p.Longitude) ||
                p.Latitude < -90.0 || p.Latitude > 90.0 ||
                p.Longitude < -180.0 || p.Longitude > 180.0) return null;
            if (Math.Abs(p.Latitude) < 0.000001 && Math.Abs(p.Longitude) < 0.000001) return null;
            return p;
        }

        private static int? ParseOffset(string value)
        {
            if (string.IsNullOrEmpty(value)) return null;
            string v = value.Trim();
            if (v.Length == 5 && (v[0] == '+' || v[0] == '-'))
            {
                int hours;
                int minutes;
                if (int.TryParse(v.Substring(1, 2), NumberStyles.Integer, CultureInfo.InvariantCulture, out hours) &&
                    int.TryParse(v.Substring(3, 2), NumberStyles.Integer, CultureInfo.InvariantCulture, out minutes))
                {
                    int sign = v[0] == '-' ? -1 : 1;
                    return sign * (hours * 60 + minutes);
                }
            }
            return null;
        }

        private static Dictionary<string, object> FetchJson(string url, int timeoutMs)
        {
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
            request.Method = "GET";
            request.UserAgent = "SunTheme/1.0 (Windows desktop theme scheduler)";
            request.Accept = "application/json";
            request.Timeout = timeoutMs;
            request.ReadWriteTimeout = timeoutMs;
            request.KeepAlive = false;
            request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            using (WebResponse response = request.GetResponse())
            using (Stream stream = response.GetResponseStream())
            using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
            {
                string text = reader.ReadToEnd();
                if (text.Length > 262144) throw new InvalidDataException("响应内容过长。");
                return Json.DeserializeObject(text) as Dictionary<string, object>;
            }
        }

        private static string Text(Dictionary<string, object> d, string key)
        {
            object value;
            if (d == null || !d.TryGetValue(key, out value) || value == null) return "";
            return Convert.ToString(value, CultureInfo.InvariantCulture).Trim();
        }

        private static double? Number(Dictionary<string, object> d, string key)
        {
            object value;
            if (d == null || !d.TryGetValue(key, out value) || value == null) return null;
            try
            {
                double number = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                if (double.IsNaN(number) || double.IsInfinity(number)) return null;
                return number;
            }
            catch
            {
                return null;
            }
        }
    }
}
