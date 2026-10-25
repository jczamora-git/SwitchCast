using Microsoft.UI.Xaml;
using SwitchCast.Views;

namespace SwitchCast.Services.Presenter;

/// <summary>
/// Service managing the single instance, lifecycle, minimization, and visibility of the independent Music &amp; Playlists window.
/// </summary>
public sealed class MusicPlayerWindowService : IMusicPlayerWindowService
{
    private MusicPlayerWindow? _window;
    private Microsoft.UI.Dispatching.DispatcherQueue? _dispatcherQueue;

    public bool IsOpen => _window is not null;

    public bool IsMinimized => _window?.IsMinimized ?? false;

    public IntPtr WindowHandle => _window?.WindowHandle ?? IntPtr.Zero;

    public event EventHandler? Opened;
    public event EventHandler? Closed;
    public event EventHandler? Minimized;
    public event EventHandler? Restored;

    public void SetDispatcherQueue(Microsoft.UI.Dispatching.DispatcherQueue? dispatcherQueue)
    {
        _dispatcherQueue = dispatcherQueue;
    }

    public void ShowWindow()
    {
        if (_dispatcherQueue is not null && !_dispatcherQueue.HasThreadAccess)
        {
            _dispatcherQueue.TryEnqueue(ShowWindow);
            return;
        }

        if (_window is null)
        {
            _window = new MusicPlayerWindow();
            _window.Closed += OnWindowClosed;
            _window.Minimized += OnWindowMinimized;
            _window.Restored += OnWindowRestored;
            _window.Activate();
            Opened?.Invoke(this, EventArgs.Empty);
        }
        else
        {
            if (_window.IsMinimized)
            {
                _window.Restore();
            }
            else
            {
                _window.Activate();
            }
            Opened?.Invoke(this, EventArgs.Empty);
        }
    }

    public void MinimizeWindow()
    {
        if (_dispatcherQueue is not null && !_dispatcherQueue.HasThreadAccess)
        {
            _dispatcherQueue.TryEnqueue(MinimizeWindow);
            return;
        }

        _window?.Minimize();
    }

    public void RestoreWindow()
    {
        if (_dispatcherQueue is not null && !_dispatcherQueue.HasThreadAccess)
        {
            _dispatcherQueue.TryEnqueue(RestoreWindow);
            return;
        }

        _window?.Restore();
    }

    public void CloseWindow()
    {
        if (_dispatcherQueue is not null && !_dispatcherQueue.HasThreadAccess)
        {
            _dispatcherQueue.TryEnqueue(CloseWindow);
            return;
        }

        if (_window is not null)
        {
            var target = _window;
            _window = null;
            target.Closed -= OnWindowClosed;
            target.Minimized -= OnWindowMinimized;
            target.Restored -= OnWindowRestored;
            target.Close();
            Closed?.Invoke(this, EventArgs.Empty);
        }
    }

    public void ToggleWindow()
    {
        if (_dispatcherQueue is not null && !_dispatcherQueue.HasThreadAccess)
        {
            _dispatcherQueue.TryEnqueue(ToggleWindow);
            return;
        }

        if (IsOpen)
        {
            if (IsMinimized)
            {
                RestoreWindow();
            }
            else
            {
                MinimizeWindow();
            }
        }
        else
        {
            ShowWindow();
        }
    }

    private void OnWindowClosed(object sender, WindowEventArgs args)
    {
        _window = null;
        Closed?.Invoke(this, EventArgs.Empty);
    }

    private void OnWindowMinimized(object? sender, EventArgs e)
    {
        Minimized?.Invoke(this, EventArgs.Empty);
    }

    private void OnWindowRestored(object? sender, EventArgs e)
    {
        Restored?.Invoke(this, EventArgs.Empty);
    }
}
