using System;
using System.Windows;

namespace MentumLauncher
{
    public static class ThemeManager
    {
        private static bool _isDark = true;
        public static bool IsDark => _isDark;

        private const string DarkFile = "ThemeDark.xaml";
        private const string LightFile = "ThemeLight.xaml";

        public static void Apply(bool dark)
        {
            _isDark = dark;
            var uri = new Uri(dark ? DarkFile : LightFile, UriKind.Relative);
            var dict = new ResourceDictionary { Source = uri };

            var merged = Application.Current.Resources.MergedDictionaries;
            for (int i = merged.Count - 1; i >= 0; i--)
            {
                var src = merged[i].Source?.OriginalString ?? "";
                if (src.EndsWith(DarkFile, StringComparison.OrdinalIgnoreCase) ||
                    src.EndsWith(LightFile, StringComparison.OrdinalIgnoreCase))
                {
                    merged.RemoveAt(i);
                    break;
                }
            }
            merged.Add(dict);

            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(
                    @"SOFTWARE\MentumLauncher");
                key?.SetValue("Theme", dark ? "dark" : "light");
            }
            catch { }
        }

        public static bool LoadSavedTheme()
        {
            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                    @"SOFTWARE\MentumLauncher");
                return key?.GetValue("Theme")?.ToString() != "light";
            }
            catch { return true; }
        }

        public static void Toggle() => Apply(!_isDark);
    }
}