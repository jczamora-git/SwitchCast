using SwitchCast.Models.Presenter;
using SwitchCast.Services.Annotations;

namespace SwitchCast.Services.Presenter;

/// <summary>
/// Authoritative coordinator orchestrating the lifecycle and states of all presenter floating windows
/// (SwitchDeck, Drawing Tools toolbar, Music &amp; Playlists).
/// </summary>
public sealed class PresenterWindowCoordinator : IPresenterWindowCoordinator
{
    private readonly IPresenterDockService _dockService;
    private readonly IAnnotationToolbarService _toolbarService;
    private readonly IMusicPlayerWindowService _musicService;
    private readonly IRegionZoomToolbarService? _regionZoomToolbarService;
    private readonly IAnnotationService? _annotationService;
    private readonly Diagnostics.ISessionDiagnosticsService? _sessionDiagnostics;
    private readonly HashSet<PresenterWindowKind> _minimizedByGroup = new();
    private Microsoft.UI.Dispatching.DispatcherQueue? _dispatcherQueue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();

    public event EventHandler<PresenterWindowKind>? WindowStateChanged;

    public PresenterWindowCoordinator(
        IPresenterDockService dockService,
        IAnnotationToolbarService toolbarService,
        IMusicPlayerWindowService musicService,
        IAnnotationService? annotationService = null,
        Diagnostics.ISessionDiagnosticsService? sessionDiagnostics = null,
        IRegionZoomToolbarService? regionZoomToolbarService = null)
    {
        _dockService = dockService ?? throw new ArgumentNullException(nameof(dockService));
        _toolbarService = toolbarService ?? throw new ArgumentNullException(nameof(toolbarService));
        _musicService = musicService ?? throw new ArgumentNullException(nameof(musicService));
        _annotationService = annotationService;
        _sessionDiagnostics = sessionDiagnostics;
        _regionZoomToolbarService = regionZoomToolbarService;

        _dockService.DockOpened += (_, _) => OnWindowStateChanged(PresenterWindowKind.SwitchDeck);
        _dockService.DockClosed += (_, _) => OnWindowStateChanged(PresenterWindowKind.SwitchDeck);
        _dockService.DockMinimized += (_, _) => OnWindowStateChanged(PresenterWindowKind.SwitchDeck);
        _dockService.DockRestored += (_, _) => OnWindowStateChanged(PresenterWindowKind.SwitchDeck);
        _dockService.DockAutoHidden += (_, _) => OnWindowStateChanged(PresenterWindowKind.SwitchDeck);
        _dockService.DockRevealed += (_, _) => OnWindowStateChanged(PresenterWindowKind.SwitchDeck);

        _toolbarService.Opened += (_, _) => OnWindowStateChanged(PresenterWindowKind.DrawingTools);
        _toolbarService.Closed += (_, _) => OnWindowStateChanged(PresenterWindowKind.DrawingTools);
        _toolbarService.Minimized += (_, _) => OnWindowStateChanged(PresenterWindowKind.DrawingTools);
        _toolbarService.Restored += (_, _) => OnWindowStateChanged(PresenterWindowKind.DrawingTools);

        _musicService.Opened += (_, _) => OnWindowStateChanged(PresenterWindowKind.MusicPlayer);
        _musicService.Closed += (_, _) => OnWindowStateChanged(PresenterWindowKind.MusicPlayer);
        _musicService.Minimized += (_, _) => OnWindowStateChanged(PresenterWindowKind.MusicPlayer);
        _musicService.Restored += (_, _) => OnWindowStateChanged(PresenterWindowKind.MusicPlayer);

        if (_regionZoomToolbarService is not null)
        {
            _regionZoomToolbarService.Opened += (_, _) => OnWindowStateChanged(PresenterWindowKind.RegionZoom);
            _regionZoomToolbarService.Closed += (_, _) => OnWindowStateChanged(PresenterWindowKind.RegionZoom);
            _regionZoomToolbarService.Minimized += (_, _) => OnWindowStateChanged(PresenterWindowKind.RegionZoom);
            _regionZoomToolbarService.Restored += (_, _) => OnWindowStateChanged(PresenterWindowKind.RegionZoom);
        }
    }

    public void SetDispatcherQueue(Microsoft.UI.Dispatching.DispatcherQueue? dispatcherQueue)
    {
        _dispatcherQueue = dispatcherQueue;
        _dockService.SetDispatcherQueue(dispatcherQueue);
        _toolbarService.SetDispatcherQueue(dispatcherQueue);
        _musicService.SetDispatcherQueue(dispatcherQueue);
        _regionZoomToolbarService?.SetDispatcherQueue(dispatcherQueue);
    }

    public PresenterWindowState GetWindowState(PresenterWindowKind kind) => kind switch
    {
        PresenterWindowKind.SwitchDeck => !_dockService.IsDockOpen
            ? PresenterWindowState.Closed
            : (_dockService.IsMinimized ? PresenterWindowState.Minimized : (_dockService.IsAutoHidden ? PresenterWindowState.AutoHidden : PresenterWindowState.Visible)),

        PresenterWindowKind.DrawingTools => !_toolbarService.IsOpen
            ? PresenterWindowState.Closed
            : (_toolbarService.IsMinimized ? PresenterWindowState.Minimized : PresenterWindowState.Visible),

        PresenterWindowKind.MusicPlayer => !_musicService.IsOpen
            ? PresenterWindowState.Closed
            : (_musicService.IsMinimized ? PresenterWindowState.Minimized : PresenterWindowState.Visible),

        PresenterWindowKind.RegionZoom => _regionZoomToolbarService is null || !_regionZoomToolbarService.IsOpen
            ? PresenterWindowState.Closed
            : (_regionZoomToolbarService.IsMinimized ? PresenterWindowState.Minimized : PresenterWindowState.Visible),

        _ => PresenterWindowState.Closed
    };

    public bool IsAnyWindowVisible =>
        GetWindowState(PresenterWindowKind.SwitchDeck) == PresenterWindowState.Visible ||
        GetWindowState(PresenterWindowKind.SwitchDeck) == PresenterWindowState.AutoHidden ||
        GetWindowState(PresenterWindowKind.DrawingTools) == PresenterWindowState.Visible ||
        GetWindowState(PresenterWindowKind.MusicPlayer) == PresenterWindowState.Visible ||
        GetWindowState(PresenterWindowKind.RegionZoom) == PresenterWindowState.Visible;

    public bool IsAnyWindowMinimized =>
        GetWindowState(PresenterWindowKind.SwitchDeck) == PresenterWindowState.Minimized ||
        GetWindowState(PresenterWindowKind.SwitchDeck) == PresenterWindowState.AutoHidden ||
        GetWindowState(PresenterWindowKind.DrawingTools) == PresenterWindowState.Minimized ||
        GetWindowState(PresenterWindowKind.MusicPlayer) == PresenterWindowState.Minimized ||
        GetWindowState(PresenterWindowKind.RegionZoom) == PresenterWindowState.Minimized;

    public void ShowWindow(PresenterWindowKind kind) => ShowWindow(kind, activate: true);

    public void ShowWindow(PresenterWindowKind kind, bool activate)
    {
        RunOnUIThread(() =>
        {
            switch (kind)
            {
                case PresenterWindowKind.SwitchDeck:
                    if (_dockService.IsDockOpen && !_dockService.IsMinimized && !_dockService.IsAutoHidden)
                    {
                        if (activate) _dockService.ShowDock();
                        return;
                    }
                    if (_dockService.IsMinimized || _dockService.IsAutoHidden) _dockService.RestoreDock();
                    else if (activate) _dockService.ShowDock();
                    else _dockService.ShowDock(activate: false);
                    break;
                case PresenterWindowKind.DrawingTools:
                    if (_toolbarService.IsMinimized) _toolbarService.RestoreToolbar();
                    else _toolbarService.ShowToolbar();
                    break;
                case PresenterWindowKind.MusicPlayer:
                    if (_musicService.IsMinimized) _musicService.RestoreWindow();
                    else _musicService.ShowWindow();
                    break;
                case PresenterWindowKind.RegionZoom:
                    if (_regionZoomToolbarService is not null)
                    {
                        if (_regionZoomToolbarService.IsMinimized) _regionZoomToolbarService.RestoreToolbar();
                        else _regionZoomToolbarService.ShowToolbar();
                    }
                    break;
            }
        });
    }

    public void ReassertTopmost(PresenterWindowKind kind)
    {
        RunOnUIThread(() =>
        {
            switch (kind)
            {
                case PresenterWindowKind.SwitchDeck:
                    _dockService.ReassertTopmost();
                    break;
            }
        });
    }

    public void MinimizeWindow(PresenterWindowKind kind)
    {
        RunOnUIThread(() =>
        {
            switch (kind)
            {
                case PresenterWindowKind.SwitchDeck:
                    _dockService.MinimizeDock();
                    break;
                case PresenterWindowKind.DrawingTools:
                    _toolbarService.MinimizeToolbar();
                    break;
                case PresenterWindowKind.MusicPlayer:
                    _musicService.MinimizeWindow();
                    break;
                case PresenterWindowKind.RegionZoom:
                    _regionZoomToolbarService?.MinimizeToolbar();
                    break;
            }
        });
    }

    public void RestoreWindow(PresenterWindowKind kind)
    {
        RunOnUIThread(() =>
        {
            switch (kind)
            {
                case PresenterWindowKind.SwitchDeck:
                    _dockService.RestoreDock();
                    break;
                case PresenterWindowKind.DrawingTools:
                    _toolbarService.RestoreToolbar();
                    break;
                case PresenterWindowKind.MusicPlayer:
                    _musicService.RestoreWindow();
                    break;
                case PresenterWindowKind.RegionZoom:
                    _regionZoomToolbarService?.RestoreToolbar();
                    break;
            }
        });
    }

    public void CloseWindow(PresenterWindowKind kind)
    {
        RunOnUIThread(() =>
        {
            switch (kind)
            {
                case PresenterWindowKind.SwitchDeck:
                    _dockService.CloseDock();
                    break;
                case PresenterWindowKind.DrawingTools:
                    _toolbarService.CloseToolbar();
                    break;
                case PresenterWindowKind.MusicPlayer:
                    _musicService.CloseWindow();
                    break;
                case PresenterWindowKind.RegionZoom:
                    _regionZoomToolbarService?.CloseToolbar();
                    break;
            }
        });
    }

    public void ToggleWindow(PresenterWindowKind kind)
    {
        RunOnUIThread(() =>
        {
            switch (kind)
            {
                case PresenterWindowKind.SwitchDeck:
                    if (_dockService.IsMinimized || _dockService.IsAutoHidden) _dockService.RestoreDock();
                    else _dockService.ToggleDock();
                    break;
                case PresenterWindowKind.DrawingTools:
                    if (_toolbarService.IsMinimized) _toolbarService.RestoreToolbar();
                    else _toolbarService.ToggleToolbar();
                    break;
                case PresenterWindowKind.MusicPlayer:
                    if (_musicService.IsMinimized) _musicService.RestoreWindow();
                    else _musicService.ToggleWindow();
                    break;
                case PresenterWindowKind.RegionZoom:
                    if (_regionZoomToolbarService is not null)
                    {
                        if (_regionZoomToolbarService.IsMinimized) _regionZoomToolbarService.RestoreToolbar();
                        else _regionZoomToolbarService.ToggleToolbar();
                    }
                    break;
            }
        });
    }

    public void MinimizeAll()
    {
        RunOnUIThread(() =>
        {
            _minimizedByGroup.Clear();

            if (GetWindowState(PresenterWindowKind.SwitchDeck) == PresenterWindowState.Visible)
            {
                _minimizedByGroup.Add(PresenterWindowKind.SwitchDeck);
                _dockService.MinimizeDock();
            }

            if (GetWindowState(PresenterWindowKind.DrawingTools) == PresenterWindowState.Visible)
            {
                _minimizedByGroup.Add(PresenterWindowKind.DrawingTools);
                _toolbarService.MinimizeToolbar();
            }

            if (GetWindowState(PresenterWindowKind.MusicPlayer) == PresenterWindowState.Visible)
            {
                _minimizedByGroup.Add(PresenterWindowKind.MusicPlayer);
                _musicService.MinimizeWindow();
            }

            if (GetWindowState(PresenterWindowKind.RegionZoom) == PresenterWindowState.Visible)
            {
                _minimizedByGroup.Add(PresenterWindowKind.RegionZoom);
                _regionZoomToolbarService?.MinimizeToolbar();
            }
        });
    }

    public void RestoreAll()
    {
        RunOnUIThread(() =>
        {
            if (_minimizedByGroup.Count > 0)
            {
                foreach (var kind in _minimizedByGroup.ToList())
                {
                    RestoreWindow(kind);
                }
                _minimizedByGroup.Clear();
            }
            else
            {
                // If not tracked by group, restore any currently minimized window
                if (GetWindowState(PresenterWindowKind.SwitchDeck) == PresenterWindowState.Minimized)
                {
                    _dockService.RestoreDock();
                }
                if (GetWindowState(PresenterWindowKind.DrawingTools) == PresenterWindowState.Minimized)
                {
                    _toolbarService.RestoreToolbar();
                }
                if (GetWindowState(PresenterWindowKind.MusicPlayer) == PresenterWindowState.Minimized)
                {
                    _musicService.RestoreWindow();
                }
                if (GetWindowState(PresenterWindowKind.RegionZoom) == PresenterWindowState.Minimized)
                {
                    _regionZoomToolbarService?.RestoreToolbar();
                }
            }
        });
    }

    public void CloseAll()
    {
        RunOnUIThread(() =>
        {
            _minimizedByGroup.Clear();
            _dockService.CloseDock();
            _toolbarService.CloseToolbar();
            _musicService.CloseWindow();
            _regionZoomToolbarService?.CloseToolbar();
            _annotationService?.ClearAllSessions();
        });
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

    private void OnWindowStateChanged(PresenterWindowKind kind)
    {
        var state = GetWindowState(kind);
        _sessionDiagnostics?.RecordBreadcrumb("PresenterWindow", $"{kind} state: {state}");
        WindowStateChanged?.Invoke(this, kind);
    }
}
