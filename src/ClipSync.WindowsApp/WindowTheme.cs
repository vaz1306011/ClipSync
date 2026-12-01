using ClipSync.WindowsApp.Server;
using Microsoft.Win32;
using System.Windows;
using Wpf.Ui.Appearance;
using Wpf.Ui.Markup;

namespace ClipSync.WindowsApp;

/// <summary>The theme choice in settings. The values match the picker's order.</summary>
internal enum ThemeSetting
{
    System = 0,
    Light = 1,
    Dark = 2,
}

/// <summary>
/// The light/dark colors shared by the app's WPF windows. Each window merges
/// the theme dictionary first, since there is no WPF Application to hold it.
/// </summary>
internal static class WindowTheme
{
    private static readonly string ThemePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClipSync", "theme.txt");

    public static ThemeSetting Read(AppConfig config) => config.Theme switch
    {
        { } theme when Enum.IsDefined((ThemeSetting)theme) => (ThemeSetting)theme,
        // Older configs only stored light or dark.
        _ when config.DarkTheme is { } dark => dark ? ThemeSetting.Dark : ThemeSetting.Light,
        _ => ReadThemeFile() ?? ThemeSetting.System,
    };

    public static ApplicationTheme Resolve(ThemeSetting setting) => setting switch
    {
        ThemeSetting.Light => ApplicationTheme.Light,
        ThemeSetting.Dark => ApplicationTheme.Dark,
        _ => SystemUsesDarkTheme() ? ApplicationTheme.Dark : ApplicationTheme.Light,
    };

    /// <summary>
    /// Applies the window's theme now and again whenever the Windows app mode
    /// changes, so "follow system" keeps up while the window is open.
    /// </summary>
    public static void Track(Window window, Func<ThemeSetting> getSetting)
    {
        Apply(window.Resources, Resolve(getSetting()));

        UserPreferenceChangedEventHandler onChanged = (_, e) =>
        {
            if (e.Category != UserPreferenceCategory.General)
                return;
            window.Dispatcher.BeginInvoke(() =>
            {
                if (getSetting() == ThemeSetting.System)
                    Apply(window.Resources, Resolve(ThemeSetting.System));
            });
        };
        SystemEvents.UserPreferenceChanged += onChanged;
        window.Closed += (_, _) => SystemEvents.UserPreferenceChanged -= onChanged;
    }

    public static void Apply(ResourceDictionary resources, ApplicationTheme theme)
    {
        resources.MergedDictionaries[0] = new ThemesDictionary { Theme = theme };

        bool isDark = theme == ApplicationTheme.Dark;
        resources["SettingsBackgroundBrush"] = new System.Windows.Media.SolidColorBrush(isDark
            ? System.Windows.Media.Color.FromRgb(31, 31, 31)
            : System.Windows.Media.Color.FromRgb(247, 247, 247));
        resources["SettingsCardBrush"] = new System.Windows.Media.SolidColorBrush(isDark
            ? System.Windows.Media.Color.FromRgb(42, 42, 42)
            : System.Windows.Media.Colors.White);
        resources["SettingsCardBorderBrush"] = new System.Windows.Media.SolidColorBrush(isDark
            ? System.Windows.Media.Color.FromRgb(63, 63, 63)
            : System.Windows.Media.Color.FromRgb(225, 225, 225));
        ApplyAccent(resources, isDark);
    }

    /// <summary>
    /// WPF-UI only sets the accent colors through its accent manager, which needs a
    /// WPF Application that this WinForms app does not have. Without them a primary
    /// button has no background and a switch that is on turns transparent under the
    /// mouse. Hover and pressed are the accent at 90% and 80% opacity, as in Fluent.
    /// </summary>
    private static void ApplyAccent(ResourceDictionary resources, bool isDark)
    {
        var accent = AccentFill(isDark);
        var hover = System.Windows.Media.Color.FromArgb(0xE6, accent.R, accent.G, accent.B);
        var pressed = System.Windows.Media.Color.FromArgb(0xCC, accent.R, accent.G, accent.B);

        resources["AccentFillColorDefault"] = accent;
        resources["AccentFillColorSecondary"] = hover;
        resources["AccentFillColorTertiary"] = pressed;
        resources["AccentFillColorDefaultBrush"] = new System.Windows.Media.SolidColorBrush(accent);
        resources["AccentFillColorSecondaryBrush"] = new System.Windows.Media.SolidColorBrush(hover);
        resources["AccentFillColorTertiaryBrush"] = new System.Windows.Media.SolidColorBrush(pressed);
        resources["AccentButtonBackground"] = new System.Windows.Media.SolidColorBrush(accent);
        resources["AccentButtonBackgroundPointerOver"] = new System.Windows.Media.SolidColorBrush(hover);
        resources["AccentButtonBackgroundPressed"] = new System.Windows.Media.SolidColorBrush(pressed);
    }

    // Windows 11 fills accent controls with a darker shade of the accent in light
    // mode and a lighter one in dark mode, so the text on them stays readable.
    private static System.Windows.Media.Color AccentFill(bool isDark)
    {
        try
        {
            var color = new Windows.UI.ViewManagement.UISettings().GetColorValue(isDark
                ? Windows.UI.ViewManagement.UIColorType.AccentLight2
                : Windows.UI.ViewManagement.UIColorType.AccentDark1);
            return System.Windows.Media.Color.FromRgb(color.R, color.G, color.B);
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or PlatformNotSupportedException)
        {
            return isDark
                ? System.Windows.Media.Color.FromRgb(0x4C, 0xC2, 0xFF)
                : System.Windows.Media.Color.FromRgb(0x00, 0x5F, 0xB8);
        }
    }

    private static bool SystemUsesDarkTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int light && light == 0;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }

    private static ThemeSetting? ReadThemeFile()
    {
        try
        {
            if (!File.Exists(ThemePath))
                return null;
            return File.ReadAllText(ThemePath).Trim() == nameof(ApplicationTheme.Dark)
                ? ThemeSetting.Dark
                : ThemeSetting.Light;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
