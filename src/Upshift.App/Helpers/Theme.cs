using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI.ViewManagement;

namespace Upshift.App.Helpers;

/// <summary>Follow Windows, including changes made while the window is open.</summary>
public sealed class Theme : IDisposable
{
    private readonly Window _window;
    private readonly FrameworkElement _root;
    private readonly UISettings _settings = new();

    public Theme(Window window)
    {
        _window = window;
        _root = (FrameworkElement)window.Content;
        _root.ActualThemeChanged += Changed;
        _settings.ColorValuesChanged += SystemColorsChanged;
        FollowWindows();
        Apply();
    }

    private void SystemColorsChanged(UISettings sender, object args) => _root.DispatcherQueue.TryEnqueue(FollowWindows);

    private void FollowWindows()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            _root.RequestedTheme = key?.GetValue("AppsUseLightTheme") is int light
                ? light == 0 ? ElementTheme.Dark : ElementTheme.Light
                : ElementTheme.Default;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException) { _root.RequestedTheme = ElementTheme.Default; }
    }

    private void Changed(FrameworkElement sender, object args) => Apply();

    private void Apply()
    {
        var dark = _root.ActualTheme == ElementTheme.Dark;
        Set("SubtleTextBrush", dark ? "BFC3CA" : "5B5F67");
        Set("HairlineBrush", dark ? "45474C" : "E3E6EB");
        Set("CardSurfaceBrush", dark ? "2C2C2C" : "FFFFFF");
        Set("ChipSurfaceBrush", dark ? "3A3D42" : "ECEEF1");
        Set("ChipTextBrush", dark ? "E2E4E8" : "454850");
        Set("WarningTextBrush", dark ? "FFB99B" : "8A2B12");
        Set("SuccessTextBrush", dark ? "82DAB6" : "0D5A44");
        var bar = _window.AppWindow.TitleBar;
        bar.PreferredTheme = dark ? TitleBarTheme.Dark : TitleBarTheme.Light;
        bar.ButtonBackgroundColor = Colors.Transparent;
        bar.ButtonInactiveBackgroundColor = Colors.Transparent;
        bar.ButtonForegroundColor = dark ? Colors.White : Colors.Black;
        bar.ButtonInactiveForegroundColor = dark ? Colors.LightGray : Colors.Gray;
        bar.ButtonHoverBackgroundColor = dark ? Ui.Brush("#45474C").Color : Ui.Brush("#E6E8EB").Color;
        bar.ButtonPressedBackgroundColor = dark ? Ui.Brush("#55585E").Color : Ui.Brush("#D6D9DD").Color;
        bar.ButtonHoverForegroundColor = bar.ButtonForegroundColor;
        bar.ButtonPressedForegroundColor = bar.ButtonForegroundColor;
    }

    private static void Set(string key, string hex) =>
        ((SolidColorBrush)Application.Current.Resources[key]).Color = ColorHelper.FromArgb(255,
            Convert.ToByte(hex[..2], 16), Convert.ToByte(hex[2..4], 16), Convert.ToByte(hex[4..6], 16));

    public void Dispose()
    {
        _settings.ColorValuesChanged -= SystemColorsChanged;
        _root.ActualThemeChanged -= Changed;
    }
}
