using Microsoft.UI.Xaml;
using SwitchCast.Views;

namespace SwitchCast.Services;

/// <summary>
/// Service managing the single instance, lifecycle, and visibility of the Floating Presenter Dock Window.
/// </summary>
public sealed class PresenterDockService : IPresenterDockService
{
    private PresenterDockWindow? _window;

    public bool IsDockOpen => _window is not null;

    public bool IsMinimized => _window?.IsMinimized ?? false;

    public bool IsAutoHidden => _window?.IsAutoHidden ?? false;

    public IntPtr DockWindowHandle => _window?.WindowHandle ?? IntPtr.Zero;

    public IntPtr ActiveMenuWindowHandle => _window?.ActiveMenuWindowHandle ?? IntPtr.Zero;

    public object? ActiveViewModel => _window?.ViewModel;

    public event EventHandler? DockOpened;
    public event EventHandler? DockClosed;
    public event EventHandler? DockMinimized;
    public event EventHandler? DockRestored;
    public event EventHandler? DockAutoHidden;
    public event EventHandler? DockRevealed;
    public event EventHandler? RequestShowDashboard;

    public void ShowDashboard()
    {
        RequestShowDashboard?.Invoke(this, EventArgs.Empty);
    }

    private Microsoft.UI.Dispatching.DispatcherQueue? _dispatcherQueue;

    public void SetDispatcherQueue(Microsoft.UI.Dispatching.DispatcherQueue? dispatcherQueue)
    {
        _dispatcherQueue = dispatcherQueue;
    }

    public void ShowDock() => ShowDock(activate: false);

    public void ShowDock(bool activate)
    {
        if (_dispatcherQueue is not null && !_dispatcherQueue.HasThreadAccess)
        {
            _dispatcherQueue.TryEnqueue(() => ShowDock(activate));
            return;
        }

        if (_window is null)
        {
            _window = new PresenterDockWindow();
            _window.Closed += OnWindowClosed;
            _window.Minimized += OnWindowMinimized;
            _window.Restored += OnWindowRestored;
            _window.DockAutoHidden += OnWindowAutoHidden;
            _window.DockRevealed += OnWindowRevealed;
            if (activate)
            {
                _window.Activate();
            }
            else
            {
                _window.ShowNoActivate();
            }
            DockOpened?.Invoke(this, EventArgs.Empty);
        }
        else
        {
            if (_window.IsMinimized || _window.IsAutoHidden)
            {
                _window.Restore();
                DockOpened?.Invoke(this, EventArgs.Empty);
            }
            else
            {
                if (activate)
                {
                    _window.Activate();
                }
                else
                {
                    _window.ReassertTopmost();
                }
                // Do not fire duplicate DockOpened if already open and visible
            }
        }
    }

    public void ReassertTopmost()
    {
        if (_dispatcherQueue is not null && !_dispatcherQueue.HasThreadAccess)
        {
            _dispatcherQueue.TryEnqueue(ReassertTopmost);
            return;
        }

        _window?.ReassertTopmost();
    }

    public void MinimizeDock()
    {
        if (_dispatcherQueue is not null && !_dispatcherQueue.HasThreadAccess)
        {
            _dispatcherQueue.TryEnqueue(MinimizeDock);
            return;
        }

        _window?.Minimize();
    }

    public void RestoreDock()
    {
        if (_dispatcherQueue is not null && !_dispatcherQueue.HasThreadAccess)
        {
            _dispatcherQueue.TryEnqueue(RestoreDock);
            return;
        }

        _window?.Restore();
    }

    public void CloseDock()
    {
        if (_dispatcherQueue is not null && !_dispatcherQueue.HasThreadAccess)
        {
            _dispatcherQueue.TryEnqueue(CloseDock);
            return;
        }

        if (_window is not null)
        {
            var target = _window;
            _window = null;
            Diagnostics.SwitchCastDiagnostics.LogInfo(
                nameof(PresenterDockService),
                $"Close requested | HWND=0x{target.WindowHandle:X} | PID={Environment.ProcessId}");

            target.IsClosingProgrammatically = true;
            target.Closed -= OnWindowClosed;
            target.Minimized -= OnWindowMinimized;
            target.Restored -= OnWindowRestored;
            target.DockAutoHidden -= OnWindowAutoHidden;
            target.DockRevealed -= OnWindowRevealed;
            target.Close();
            DockClosed?.Invoke(this, EventArgs.Empty);
        }
    }

    public void ToggleDock()
    {
        if (_dispatcherQueue is not null && !_dispatcherQueue.HasThreadAccess)
        {
            _dispatcherQueue.TryEnqueue(ToggleDock);
            return;
        }

        if (IsDockOpen)
        {
            if (IsMinimized || IsAutoHidden)
            {
                RestoreDock();
            }
            else
            {
                CloseDock();
            }
        }
        else
        {
            ShowDock();
        }
    }

    private void OnWindowClosed(object sender, WindowEventArgs args)
    {
        _window = null;
        DockClosed?.Invoke(this, EventArgs.Empty);
    }

    private void OnWindowMinimized(object? sender, EventArgs e)
    {
        DockMinimized?.Invoke(this, EventArgs.Empty);
    }

    private void OnWindowRestored(object? sender, EventArgs e)
    {
        DockRestored?.Invoke(this, EventArgs.Empty);
    }

    private void OnWindowAutoHidden(object? sender, EventArgs e)
    {
        DockAutoHidden?.Invoke(this, EventArgs.Empty);
    }

    private void OnWindowRevealed(object? sender, EventArgs e)
    {
        DockRevealed?.Invoke(this, EventArgs.Empty);
    }
}
