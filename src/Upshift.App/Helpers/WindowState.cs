using Microsoft.UI.Windowing;
using Upshift.Core.Services;
using Windows.Graphics;

namespace Upshift.App.Helpers;

/// <summary>Keep normal bounds while minimized or maximized; fit restored windows onto a connected display.</summary>
public sealed class WindowState : IDisposable
{
    private readonly AppWindow _window;
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _save;
    private WindowPlacement _placement;

    public WindowState(Microsoft.UI.Xaml.Window window)
    {
        _window = window.AppWindow;
        var saved = AppServices.Settings.Current.Window;
        var area = saved is { Width: > 0, Height: > 0 }
            ? DisplayArea.GetFromRect(new RectInt32(saved.X, saved.Y, saved.Width, saved.Height), DisplayAreaFallback.Nearest)
            : DisplayArea.GetFromWindowId(_window.Id, DisplayAreaFallback.Primary);
        var work = area.WorkArea;
        var width = Math.Clamp(saved?.Width > 0 ? saved.Width : 1280, Math.Min(800, work.Width), work.Width);
        var height = Math.Clamp(saved?.Height > 0 ? saved.Height : 820, Math.Min(560, work.Height), work.Height);
        var x = saved is null ? work.X + (work.Width - width) / 2 : Math.Clamp(saved.X, work.X, work.X + work.Width - width);
        var y = saved is null ? work.Y + (work.Height - height) / 2 : Math.Clamp(saved.Y, work.Y, work.Y + work.Height - height);
        _placement = new WindowPlacement { X = x, Y = y, Width = width, Height = height, Maximized = saved?.Maximized == true };
        _window.MoveAndResize(new RectInt32(x, y, width, height));
        if (_placement.Maximized && _window.Presenter is OverlappedPresenter presenter) presenter.Maximize();
        _save = window.DispatcherQueue.CreateTimer();
        _save.Interval = TimeSpan.FromMilliseconds(500);
        _save.IsRepeating = false;
        _save.Tick += (_, _) => Save();
        _window.Changed += Changed;
    }

    private void Changed(AppWindow sender, AppWindowChangedEventArgs args)
    {
        if (sender.Presenter is not OverlappedPresenter presenter || presenter.State == OverlappedPresenterState.Minimized) return;
        _placement.Maximized = presenter.State == OverlappedPresenterState.Maximized;
        if (!_placement.Maximized && sender.Size.Width > 0 && sender.Size.Height > 0)
        {
            _placement.X = sender.Position.X;
            _placement.Y = sender.Position.Y;
            _placement.Width = sender.Size.Width;
            _placement.Height = sender.Size.Height;
        }
        _save.Stop();
        _save.Start();
    }

    private void Save()
    {
        var settings = AppServices.Settings.Current;
        settings.Window = _placement;
        try { AppServices.Settings.Save(settings); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Services.CrashLog.Write(ex, "Saving window position"); }
    }

    public void Dispose()
    {
        _window.Changed -= Changed;
        _save.Stop();
        Save();
    }
}
