using System;
using Microsoft.Win32;

namespace SunTheme
{
    internal enum UiLanguage
    {
        Chinese = 0,
        English = 1
    }

    /// <summary>Remembers only the interface language. Missing value means Chinese (the default).</summary>
    internal sealed class LanguagePreference
    {
        public const string DefaultSubKey = @"Software\SunTheme.UI";
        private readonly string _subKey;

        public LanguagePreference(string subKey = DefaultSubKey)
        {
            _subKey = subKey;
        }

        public UiLanguage Load()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(_subKey, false))
                {
                    if (key == null) return UiLanguage.Chinese;
                    string value = key.GetValue("Language") as string;
                    return string.Equals(value, "en", StringComparison.OrdinalIgnoreCase)
                        ? UiLanguage.English : UiLanguage.Chinese;
                }
            }
            catch
            {
                return UiLanguage.Chinese;
            }
        }

        public void Save(UiLanguage language)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(_subKey))
            {
                if (key == null) return;
                key.SetValue("Language", language == UiLanguage.English ? "en" : "zh-CN", RegistryValueKind.String);
            }
        }
    }
}
