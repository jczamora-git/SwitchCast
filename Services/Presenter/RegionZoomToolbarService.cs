using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using SwitchCast.Services.Diagnostics;
using SwitchCast.ViewModels;
using SwitchCast.Views;

namespace SwitchCast.Services.Presenter;

/// <summary>
/// Service managing the single instance, lifecycle, minimization, and visibility of the independent Region Zoom toolbar window.
/// Mirrors AnnotationToolbarService and MusicPlayerWindowService.
/// </summary>
public sealed class RegionZoomToolbarService : IRegionZoomToolbarService
{
    private RegionZoomToolbarWindow? _window;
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
            try
            {
                var dockService = App.Current.Services.GetService<IPresenterDockService>();
                var viewModel = (dockService?.ActiveViewModel as PresenterDockViewModel)
                                ?? App.Current.Services.GetRequiredService<PresenterDockViewModel>();
                if (_dispatcherQueue is not null)
                {
                    viewModel.SetDispatcherQueue(_dispatcherQueue);
                }

                bool usingSharedVm = ReferenceEquals(viewModel, dockService?.ActiveViewModel);
                SwitchCastDiagnostics.LogInfo(
                    nameof(RegionZoomToolbarService),
                    $"ShowToolbar creating window | SharedVM={usingSharedVm} | CanUseRegionZoom={viewModel.CanUseRegionZoom} | ActiveSourceType={viewModel.ActiveLiveSourceType ?? "None"}");

                viewModel.SyncZoomState();
                _window = new RegionZoomToolbarWindow(viewModel);
                _window.Closed += OnWindowClosed;
                _window.Minimized += OnWindowMinimized;
                _window.Restored += OnWindowRestored;
                _window.Activate();

                SwitchCastDiagnostics.LogInfo(
                    nameof(RegionZoomToolbarService),
                    $"ShowToolbar opened window | HWND=0x{_window.WindowHandle:X}");

                Opened?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                _window = null;
                SwitchCastDiagnostics.LogException(nameof(RegionZoomToolbarService), nameof(ShowToolbar), ex);
            }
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

            SwitchCastDiagnostics.LogInfo(
                nameof(RegionZoomToolbarService),
                $"ShowToolbar activated existing window | HWND=0x{_window.WindowHandle:X}");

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

            SwitchCastDiagnostics.LogInfo(nameof(RegionZoomToolbarService), "CloseToolbar closed window");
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

        SwitchCastDiagnostics.LogInfo(
            nameof(RegionZoomToolbarService),
            $"ToggleToolbar | IsOpen={IsOpen} | IsMinimized={IsMinimized}");

        if (IsOpen && !IsMinimized)
        {
            CloseToolbar();
        }
        else
        {
            ShowToolbar();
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

    private void OnWindowClosed(object sender, WindowEventArgs args)
    {
        if (_window is not null && ReferenceEquals(_window, sender))
        {
            _window.Closed -= OnWindowClosed;
            _window.Minimized -= OnWindowMinimized;
            _window.Restored -= OnWindowRestored;
            _window = null;
            Closed?.Invoke(this, EventArgs.Empty);
        }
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
