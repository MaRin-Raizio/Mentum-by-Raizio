using System;
using System.Linq;
using System.Windows;

namespace MentumLauncher
{
    public enum ThemeKind
    {
        Dark,
        Light,
        Christmas
    }

    public static class ThemeManager
    {
        private static ThemeKind _current = ThemeKind.Dark;

        public static ThemeKind Current => _current;

        /// <summary>
        /// Compatibilidad con código existente. En Christmas devuelve false.
        /// </summary>
        public static bool IsDark => _current == ThemeKind.Dark;

        private const string DarkFile = "ThemeDark.xaml";
        private const string LightFile = "ThemeLight.xaml";
        private const string ChristmasFile = "ThemeChristmas.xaml";

        private static readonly string[] AllThemeFiles = { DarkFile, LightFile, ChristmasFile };

        public static void Apply(ThemeKind kind)
        {
            _current = kind;

            string file = kind switch
            {
                ThemeKind.Dark => DarkFile,
                ThemeKind.Light => LightFile,
                ThemeKind.Christmas => ChristmasFile,
                _ => DarkFile
            };

            var dict = new ResourceDictionary { Source = new Uri(file, UriKind.Relative) };

            var merged = Application.Current.Resources.MergedDictionaries;
            for (int i = merged.Count - 1; i >= 0; i--)
            {
                var src = merged[i].Source?.OriginalString ?? "";
                if (AllThemeFiles.Any(t => src.EndsWith(t, StringComparison.OrdinalIgnoreCase)))
                {
                    merged.RemoveAt(i);
                    break;
                }
            }
            merged.Add(dict);

            SaveToRegistry(kind);
        }

        /// <summary>Compatibilidad con llamadas existentes Apply(bool).</summary>
        public static void Apply(bool dark) =>
            Apply(dark ? ThemeKind.Dark : ThemeKind.Light);

        public static ThemeKind LoadSavedTheme()
        {
            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                    @"SOFTWARE\MentumLauncher");
                string? val = key?.GetValue("Theme")?.ToString();

                return val switch
                {
                    "light" => ThemeKind.Light,
                    "christmas" => ThemeKind.Christmas,
                    _ => ThemeKind.Dark
                };
            }
            catch
            {
                return ThemeKind.Dark;
            }
        }

        private static void SaveToRegistry(ThemeKind kind)
        {
            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(
                    @"SOFTWARE\MentumLauncher");
                key?.SetValue("Theme", kind switch
                {
                    ThemeKind.Dark => "dark",
                    ThemeKind.Light => "light",
                    ThemeKind.Christmas => "christmas",
                    _ => "dark"
                });
            }
            catch { }
        }

        public static ThemeKind NextTheme(ThemeKind current) => current switch
        {
            ThemeKind.Dark => ThemeKind.Light,
            ThemeKind.Light => ThemeKind.Christmas,
            ThemeKind.Christmas => ThemeKind.Dark,
            _ => ThemeKind.Dark
        };

        public static void Toggle() => Apply(NextTheme(_current));
    }
}