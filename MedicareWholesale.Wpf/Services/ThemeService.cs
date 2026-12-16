using System;
using System.Linq;
using System.Windows;
using Microsoft.Win32;

namespace MedicareWholesale.Wpf.Services
{
    public enum AppTheme
    {
        Light,
        Dark,
        System
    }

    /// <summary>
    /// Presentation-only theme switching. No business or database state is touched.
    /// </summary>
    public static class ThemeService
    {
        private const string LightDictionary = "Styles/Theme.Light.xaml";
        private const string DarkDictionary = "Styles/Theme.Dark.xaml";

        public static AppTheme Current { get; private set; } = AppTheme.System;

        public static void InitializeFromSystem()
        {
            Apply(AppTheme.System);
        }

        public static void Apply(AppTheme theme)
        {
            Current = theme;
            var dictionaries = Application.Current?.Resources?.MergedDictionaries;
            if (dictionaries is null)
            {
                return;
            }

            foreach (var dictionary in dictionaries.Where(d => IsThemeDictionary(d.Source?.OriginalString)).ToList())
            {
                dictionaries.Remove(dictionary);
            }

            var source = Resolve(theme) == AppTheme.Dark ? DarkDictionary : LightDictionary;
            dictionaries.Insert(0, new ResourceDictionary { Source = new Uri(source, UriKind.Relative) });
        }

        public static void Toggle()
        {
            Apply(Resolve(Current) == AppTheme.Dark ? AppTheme.Light : AppTheme.Dark);
        }

        public static bool IsDark => Resolve(Current) == AppTheme.Dark;

        private static AppTheme Resolve(AppTheme theme)
        {
            if (theme != AppTheme.System)
            {
                return theme;
            }

            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                var value = key?.GetValue("AppsUseLightTheme");
                return value is int light && light == 0 ? AppTheme.Dark : AppTheme.Light;
            }
            catch
            {
                return AppTheme.Light;
            }
        }

        private static bool IsThemeDictionary(string? source)
        {
            if (string.IsNullOrWhiteSpace(source))
            {
                return false;
            }

            return source.EndsWith("Theme.Light.xaml", StringComparison.OrdinalIgnoreCase)
                || source.EndsWith("Theme.Dark.xaml", StringComparison.OrdinalIgnoreCase);
        }
    }
}
