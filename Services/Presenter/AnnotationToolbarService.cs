using Microsoft.UI.Xaml;
using SwitchCast.Views;

namespace SwitchCast.Services.Presenter;

/// <summary>
/// Service managing the single instance, lifecycle, minimization, and visibility of the independent Drawing Tools window.
/// </summary>
public sealed class AnnotationToolbarService : IAnnotationToolbarService
{
    private AnnotationToolbarWindow? _window;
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

    public void ShowToolbar()
    {
        if (_dispatcherQueue is not null && !_dispatcherQueue.HasThreadAccess)
        {
            _dispatcherQueue.TryEnqueue(ShowToolbar);
            return;
        }

        if (_window is null)
        {
            _window = new AnnotationToolbarWindow();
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

    public void MinimizeToolbar()
    {
        if (_dispatcherQueue is not null && !_dispatcherQueue.HasThreadAccess)
        {
            _dispatcherQueue.TryEnqueue(MinimizeToolbar);
            return;
        }

        _window?.Minimize();
    }

    public void RestoreToolbar()
    {
        if (_dispatcherQueue is not null && !_dispatcherQueue.HasThreadAccess)
        {
            _dispatcherQueue.TryEnqueue(RestoreToolbar);
            return;
        }

        _window?.Restore();
    }

    public void CloseToolbar()
    {
        if (_dispatcherQueue is not null && !_dispatcherQueue.HasThreadAccess)
        {
            _dispatcherQueue.TryEnqueue(CloseToolbar);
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

    public void ToggleToolbar()
    {
        if (_dispatcherQueue is not null && !_dispatcherQueue.HasThreadAccess)
        {
            _dispatcherQueue.TryEnqueue(ToggleToolbar);
            return;
        }

        if (IsOpen)
        {
            if (IsMinimized)
            {
                RestoreToolbar();
            }
            else
            {
                MinimizeToolbar();
            }
        }
        else
        {
            ShowToolbar();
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
