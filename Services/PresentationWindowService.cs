using Microsoft.UI.Xaml;
using SwitchCast.Models;
using SwitchCast.Views;

namespace SwitchCast.Services;

/// <summary>
/// Service managing the single instance and lifecycle of the Presentation Output Window.
/// </summary>
public sealed class PresentationWindowService : IPresentationWindowService
{
    private readonly IWindowActivationService? _windowActivationService;
    private readonly Diagnostics.ISessionDiagnosticsService? _sessionDiagnostics;
    private readonly Microsoft.UI.Dispatching.DispatcherQueue? _dispatcherQueue;
    private PresentationWindow? _window;
    private PresentationDisplayMode _displayMode = PresentationDisplayMode.Windowed;

    public PresentationWindowService(
        IWindowActivationService? windowActivationService = null,
        Diagnostics.ISessionDiagnosticsService? sessionDiagnostics = null,
        Microsoft.UI.Dispatching.DispatcherQueue? dispatcherQueue = null)
    {
        _windowActivationService = windowActivationService;
        _sessionDiagnostics = sessionDiagnostics;
        _dispatcherQueue = dispatcherQueue ?? Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
    }

    public bool IsWindowOpen => _window is not null;

    public IntPtr WindowHandle => _window?.WindowHandle ?? IntPtr.Zero;

    public PresentationDisplayMode DisplayMode => _window?.DisplayMode ?? _displayMode;

    public event EventHandler? WindowOpened;
    public event EventHandler? WindowClosed;
    public event EventHandler<PresentationDisplayMode>? DisplayModeChanged;

    public Task ShowPresentationWindowAsync()
    {
        return RunOnUIThreadAsync(ShowPresentationWindow);
    }

    public void ShowPresentationWindow()
    {
        RunOnUIThread(() =>
        {
            if (_window is null)
            {
                _window = new PresentationWindow();
                _window.Closed += OnWindowClosed;
                _window.DisplayModeChanged += OnWindowDisplayModeChanged;
                _window.Activate();
                _sessionDiagnostics?.RecordBreadcrumb("Presentation output window opened");
                WindowOpened?.Invoke(this, EventArgs.Empty);
            }
            else
            {
                _window.Activate();
                _sessionDiagnostics?.RecordBreadcrumb("Presentation output window activated");
                WindowOpened?.Invoke(this, EventArgs.Empty);
            }

            if (_window.WindowHandle != IntPtr.Zero && _windowActivationService is not null)
            {
                _windowActivationService.ActivateWindow(_window.WindowHandle);
            }
        });
    }

    public Task ClosePresentationWindowAsync()
    {
        return RunOnUIThreadAsync(ClosePresentationWindow);
    }

    public void ClosePresentationWindow()
    {
        RunOnUIThread(() =>
        {
            if (_window is not null)
            {
                var target = _window;
                _window = null;
                Diagnostics.SwitchCastDiagnostics.LogInfo(
                    nameof(PresentationWindowService),
                    $"Close requested | HWND=0x{target.WindowHandle:X} | PID={Environment.ProcessId}");

                target.Closed -= OnWindowClosed;
                target.DisplayModeChanged -= OnWindowDisplayModeChanged;
                target.Cleanup();
                target.Close();
                _displayMode = PresentationDisplayMode.Windowed;
                _sessionDiagnostics?.RecordBreadcrumb("Presentation output window closed");
                WindowClosed?.Invoke(this, EventArgs.Empty);
                DisplayModeChanged?.Invoke(this, PresentationDisplayMode.Windowed);
            }
        });
    }

    private Task RunOnUIThreadAsync(Action action)
    {
        if (_dispatcherQueue is not null && !_dispatcherQueue.HasThreadAccess)
        {
            var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            bool enqueued = _dispatcherQueue.TryEnqueue(() =>
            {
                try
                {
                    action();
                    tcs.SetResult();
                }
                catch (Exception ex)
                {
                    tcs.SetException(ex);
                }
            });

            if (!enqueued)
            {
                try
                {
                    action();
                    tcs.SetResult();
                }
                catch (Exception ex)
                {
                    tcs.SetException(ex);
                }
            }

            return tcs.Task;
        }

        action();
        return Task.CompletedTask;
    }

    private void RunOnUIThread(Action action)
    {
        if (_dispatcherQueue is not null && !_dispatcherQueue.HasThreadAccess)
        {
            _dispatcherQueue.TryEnqueue(() => action());
        }
        else
        {
            action();
        }
    }

    public void SetDisplayMode(PresentationDisplayMode mode)
    {
        RunOnUIThread(() =>
        {
            _displayMode = mode;
            if (_window is not null)
            {
                _window.SetDisplayMode(mode);
            }
            else
            {
                DisplayModeChanged?.Invoke(this, mode);
            }
        });
    }

    public void ToggleDisplayMode()
    {
        RunOnUIThread(() =>
        {
            if (_window is not null)
            {
                _window.ToggleDisplayMode();
            }
            else
            {
                SetDisplayMode(DisplayMode == PresentationDisplayMode.Fullscreen
                    ? PresentationDisplayMode.Windowed
                    : PresentationDisplayMode.Fullscreen);
            }
        });
    }

    public void MoveToMonitor(MonitorSource monitor, bool andFullscreen = false)
    {
        RunOnUIThread(() =>
        {
            if (_window is not null)
            {
                _window.MoveToMonitor(monitor, andFullscreen);
                _displayMode = _window.DisplayMode;
            }
            else if (andFullscreen)
            {
                _displayMode = PresentationDisplayMode.Fullscreen;
            }
        });
    }

    public void RestoreToPrimaryMonitor(bool windowed = true)
    {
        RunOnUIThread(() =>
        {
            if (_window is not null)
            {
                _window.RestoreToPrimaryMonitor(windowed);
                _displayMode = _window.DisplayMode;
            }
            else if (windowed)
            {
                _displayMode = PresentationDisplayMode.Windowed;
            }
        });
    }

    private void OnWindowDisplayModeChanged(object? sender, PresentationDisplayMode mode)
    {
        _displayMode = mode;
        DisplayModeChanged?.Invoke(this, mode);
    }

    private void OnWindowClosed(object sender, WindowEventArgs args)
    {
        if (sender is PresentationWindow pw)
        {
            pw.Cleanup();
        }
        _window = null;
        _displayMode = PresentationDisplayMode.Windowed;
        WindowClosed?.Invoke(this, EventArgs.Empty);
        DisplayModeChanged?.Invoke(this, PresentationDisplayMode.Windowed);
    }
}
