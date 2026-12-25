// What the user chose in Windows: light or dark, high contrast, animations; and the fonts that come with it.
using System;
using System.Collections.Generic;
using System.Security;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace Suzul
{
    public sealed partial class Theme
    {
        public static readonly FontFamily TextFont = new FontFamily("Segoe UI Variable Text, Segoe UI, Microsoft YaHei UI");
        public static readonly FontFamily DisplayFont = new FontFamily("Segoe UI Variable Display, Segoe UI, Microsoft YaHei UI");

        static bool watching;
        static bool SystemMotion { get { return SystemParameters.ClientAreaAnimation; } }

        /// <summary>Starts following Windows. Call once from the UI thread; Unwatch at exit.</summary>
        public static void Watch()
        {
            lock (gate) { if (watching) return; watching = true; }
            SystemEvents.UserPreferenceChanged += OnPreference;
        }

        public static void Unwatch()
        {
            lock (gate) { if (!watching) return; watching = false; }
            SystemEvents.UserPreferenceChanged -= OnPreference;
        }

        static void OnPreference(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category != UserPreferenceCategory.General && e.Category != UserPreferenceCategory.Color && e.Category != UserPreferenceCategory.Accessibility && e.Category != UserPreferenceCategory.VisualStyle) return;
            lock (gate)
            {
                ThemeKind now = forced ?? Detect();
                if (current != null && current.Kind == now && now != ThemeKind.HighContrast) return;
                current = null;
            }
            Raise();
        }

        static ThemeKind Detect()
        {
            if (System.Windows.Forms.SystemInformation.HighContrast) return ThemeKind.HighContrast;
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    object v = k == null ? null : k.GetValue("AppsUseLightTheme");
                    return v is int && (int)v == 0 ? ThemeKind.Dark : ThemeKind.Light;
                }
            }
            catch (SecurityException) { return ThemeKind.Light; }
        }

        public static Theme Make(ThemeKind kind) { return kind == ThemeKind.HighContrast ? Contrasting(UiNative.SystemColor(5), UiNative.SystemColor(8), UiNative.SystemColor(13), UiNative.SystemColor(14)) : Own(kind); }

        /// <summary>Puts the brushes where XAML finds them with DynamicResource.</summary>
        public void Apply(ResourceDictionary target)
        {
            foreach (KeyValuePair<string, Brush> b in brushes) target[b.Key] = b.Value;
            target["TextFont"] = TextFont; target["DisplayFont"] = DisplayFont;
        }
    }
}
