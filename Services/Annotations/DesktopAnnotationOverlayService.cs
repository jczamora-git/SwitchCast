using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using SwitchCast.Models;
using SwitchCast.Models.Annotations;
using SwitchCast.Services.Presenter;

namespace SwitchCast.Services.Annotations;

/// <summary>
/// Authoritative service coordinating the desktop annotation overlay surface (Surface A),
/// tracking active application windows/monitors, handling Draw vs Pointer input modes,
/// and synchronizing with the central IAnnotationService.
/// </summary>
public sealed class DesktopAnnotationOverlayService : IDesktopAnnotationOverlayService
{
    private const uint DWMWA_EXTENDED_FRAME_BOUNDS = 9;

    private readonly IAnnotationService _annotationService;
    private readonly IPresentationCoordinator _presentationCoordinator;
    private readonly IPresenterDockService _dockService;
    private readonly IAnnotationToolbarService _toolbarService;
    private readonly IMusicPlayerWindowService _musicService;

    private DispatcherQueue? _dispatcherQueue;
    private DesktopAnnotationOverlayWindow? _overlayWindow;
    private Timer? _trackingTimer;
    private bool _disposed;

    private DesktopAnnotationInputMode _inputMode = DesktopAnnotationInputMode.Pointer;
    private AnnotationTool _lastDrawingTool = AnnotationTool.Ballpen;
    private IntPtr _currentTargetHwnd = IntPtr.Zero;
    private RECT _lastTargetBounds;

    public event EventHandler<DesktopAnnotationInputMode>? InputModeChanged;

    public bool IsActive => _overlayWindow != null && _presentationCoordinator.IsLive && !_presentationCoordinator.IsBlackout;

    public DesktopAnnotationInputMode InputMode
    {
        get => _inputMode;
        set
        {
            if (_inputMode != value)
            {
                if (value == DesktopAnnotationInputMode.Draw) EnterDrawMode();
                else ExitDrawMode();
            }
        }
    }

    public DesktopAnnotationOverlayService(
        IAnnotationService annotationService,
        IPresentationCoordinator presentationCoordinator,
        IPresenterDockService dockService,
        IAnnotationToolbarService toolbarService,
        IMusicPlayerWindowService musicService)
    {
        _annotationService = annotationService ?? throw new ArgumentNullException(nameof(annotationService));
        _presentationCoordinator = presentationCoordinator ?? throw new ArgumentNullException(nameof(presentationCoordinator));
        _dockService = dockService ?? throw new ArgumentNullException(nameof(dockService));
        _toolbarService = toolbarService ?? throw new ArgumentNullException(nameof(toolbarService));
        _musicService = musicService ?? throw new ArgumentNullException(nameof(musicService));

        _presentationCoordinator.PropertyChanged += OnCoordinatorPropertyChanged;
        _annotationService.StrokesChanged += OnAnnotationStrokesChanged;
        _annotationService.StateChanged += OnAnnotationStateChanged;

        InitializeOverlayWindow();
        StartTrackingTimer();
    }

    public void SetDispatcherQueue(DispatcherQueue? dispatcherQueue)
    {
        _dispatcherQueue = dispatcherQueue;
    }

    private void InitializeOverlayWindow()
    {
        try
        {
            _overlayWindow = new DesktopAnnotationOverlayWindow(
                _annotationService,
                isPointInPresenterWindow: IsPointInPresenterWindow,
                onRequestExitDrawMode: () => RunOnUIThread(ExitDrawMode));

            _overlayWindow.SetInputMode(_inputMode);
            UpdateOverlayTarget();
        }
        catch
        {
            // Logging or non-fatal fallback
        }
    }

    private void StartTrackingTimer()
    {
        // 100ms polling to follow source window moves/resizes/minimizes with negligible CPU usage
        _trackingTimer = new Timer(OnTrackingTick, null, 100, 100);
    }

    private void OnTrackingTick(object? state)
    {
        if (_disposed || _overlayWindow == null) return;

        RunOnUIThread(() =>
        {
            if (_disposed || _overlayWindow == null) return;
            UpdateOverlayPositionAndBounds();
        });
    }

    private void OnCoordinatorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IPresentationCoordinator.CurrentPresentationSource) ||
            e.PropertyName == nameof(IPresentationCoordinator.IsLive) ||
            e.PropertyName == nameof(IPresentationCoordinator.IsBlackout) ||
            e.PropertyName == nameof(IPresentationCoordinator.Status))
        {
            RunOnUIThread(UpdateOverlayTarget);
        }
    }

    private void OnAnnotationStrokesChanged(object? sender, EventArgs e)
    {
        RunOnUIThread(() => _overlayWindow?.Redraw());
    }

    private void OnAnnotationStateChanged(object? sender, EventArgs e)
    {
        RunOnUIThread(() =>
        {
            if (_annotationService.ActiveTool != AnnotationTool.Pointer)
            {
                _lastDrawingTool = _annotationService.ActiveTool;
                if (_inputMode != DesktopAnnotationInputMode.Draw)
                {
                    EnterDrawMode();
                }
            }
            else
            {
                if (_inputMode != DesktopAnnotationInputMode.Pointer)
                {
                    ExitDrawMode();
                }
            }
        });
    }

    public void ToggleDrawMode()
    {
        if (_inputMode == DesktopAnnotationInputMode.Draw)
        {
            ExitDrawMode();
        }
        else
        {
            EnterDrawMode();
        }
    }

    public void EnterDrawMode()
    {
        _inputMode = DesktopAnnotationInputMode.Draw;

        if (_annotationService.ActiveTool == AnnotationTool.Pointer)
        {
            _annotationService.ActiveTool = _lastDrawingTool != AnnotationTool.Pointer
                ? _lastDrawingTool
                : AnnotationTool.Ballpen;
        }

        _overlayWindow?.SetInputMode(DesktopAnnotationInputMode.Draw);
        InputModeChanged?.Invoke(this, DesktopAnnotationInputMode.Draw);
    }

    public void ExitDrawMode()
    {
        _inputMode = DesktopAnnotationInputMode.Pointer;

        if (_annotationService.ActiveTool != AnnotationTool.Pointer)
        {
            _annotationService.ActiveTool = AnnotationTool.Pointer;
        }

        _overlayWindow?.SetInputMode(DesktopAnnotationInputMode.Pointer);
        InputModeChanged?.Invoke(this, DesktopAnnotationInputMode.Pointer);
    }

    public void RefreshOverlay()
    {
        RunOnUIThread(() => _overlayWindow?.Redraw());
    }

    private void UpdateOverlayTarget()
    {
        if (_disposed || _overlayWindow == null) return;

        if (!_presentationCoordinator.IsLive || _presentationCoordinator.IsBlackout)
        {
            if (_inputMode == DesktopAnnotationInputMode.Draw)
            {
                ExitDrawMode();
            }
            _overlayWindow.Hide();
            return;
        }

        var source = _presentationCoordinator.CurrentPresentationSource;
        if (source == null)
        {
            if (_inputMode == DesktopAnnotationInputMode.Draw)
            {
                ExitDrawMode();
            }
            _overlayWindow.Hide();
            return;
        }

        // Keep authoritative annotation context aligned with current live source
        int slideIndex = -1;
        if (source is PowerPointSource)
        {
            slideIndex = _presentationCoordinator.PowerPointCurrentSlideIndex;
        }
        _annotationService.SetSourceContext(source, slideIndex);

        if (source is WindowSource winSrc)
        {
            _currentTargetHwnd = winSrc.WindowHandle;
            UpdateOverlayPositionAndBounds();
        }
        else if (source is MonitorSource monSrc)
        {
            _currentTargetHwnd = IntPtr.Zero;
            _overlayWindow.UpdateBounds(monSrc.Left, monSrc.Top, monSrc.Width, monSrc.Height);
        }
        else if (source is PowerPointSource ppt)
        {
            // Detect if PowerPoint has an active slide show window ("screenClass") on presenter desktop
            IntPtr pptHwnd = FindWindow("screenClass", null);
            if (pptHwnd != IntPtr.Zero && IsWindow(pptHwnd) && !IsIconic(pptHwnd))
            {
                _currentTargetHwnd = pptHwnd;
                UpdateOverlayPositionAndBounds();
            }
            else
            {
                _currentTargetHwnd = IntPtr.Zero;
                _overlayWindow.Hide();
            }
        }
        else
        {
            // For other sources, hide the desktop overlay unless a window/monitor is active
            _currentTargetHwnd = IntPtr.Zero;
            _overlayWindow.Hide();
        }
    }

    private void UpdateOverlayPositionAndBounds()
    {
        if (_disposed || _overlayWindow == null) return;

        if (!_presentationCoordinator.IsLive || _presentationCoordinator.IsBlackout)
        {
            if (_inputMode == DesktopAnnotationInputMode.Draw)
            {
                ExitDrawMode();
            }
            _overlayWindow.Hide();
            return;
        }

        if (_currentTargetHwnd == IntPtr.Zero && _presentationCoordinator.CurrentPresentationSource is PowerPointSource)
        {
            IntPtr pptHwnd = FindWindow("screenClass", null);
            if (pptHwnd != IntPtr.Zero && IsWindow(pptHwnd) && !IsIconic(pptHwnd))
            {
                _currentTargetHwnd = pptHwnd;
            }
        }

        if (_currentTargetHwnd != IntPtr.Zero)
        {
            if (!IsWindow(_currentTargetHwnd) || IsIconic(_currentTargetHwnd))
            {
                // Window closed or minimized: hide overlay so strokes don't float over random apps
                if (_inputMode == DesktopAnnotationInputMode.Draw)
                {
                    ExitDrawMode();
                }
                _overlayWindow.Hide();
                return;
            }

            RECT rect;
            int hr = DwmGetWindowAttribute(_currentTargetHwnd, DWMWA_EXTENDED_FRAME_BOUNDS, out rect, Marshal.SizeOf<RECT>());
            if (hr != 0 || rect.Right <= rect.Left || rect.Bottom <= rect.Top)
            {
                if (!GetWindowRect(_currentTargetHwnd, out rect))
                {
                    _overlayWindow.Hide();
                    return;
                }
            }

            int w = rect.Right - rect.Left;
            int h = rect.Bottom - rect.Top;

            if (w > 0 && h > 0)
            {
                _lastTargetBounds = rect;
                _overlayWindow.UpdateBounds(rect.Left, rect.Top, w, h);
            }
            else
            {
                _overlayWindow.Hide();
            }
        }
    }

    private bool IsPointInPresenterWindow(int screenX, int screenY)
    {
        // Check SwitchDeck window and active popup menus
        if (_dockService.IsDockOpen && !_dockService.IsMinimized && !_dockService.IsAutoHidden)
        {
            var dockHwnd = _dockService.DockWindowHandle;
            if (dockHwnd != IntPtr.Zero && IsPointInHwnd(dockHwnd, screenX, screenY))
            {
                return true;
            }

            var menuHwnd = _dockService.ActiveMenuWindowHandle;
            if (menuHwnd != IntPtr.Zero && IsPointInHwnd(menuHwnd, screenX, screenY))
            {
                return true;
            }
        }

        // Check Drawing Toolbar window
        if (_toolbarService.IsOpen && !_toolbarService.IsMinimized)
        {
            var toolbarHwnd = _toolbarService.WindowHandle;
            if (toolbarHwnd != IntPtr.Zero && IsPointInHwnd(toolbarHwnd, screenX, screenY))
            {
                return true;
            }
        }

        // Check Music Player window
        if (_musicService.IsOpen && !_musicService.IsMinimized)
        {
            var musicHwnd = _musicService.WindowHandle;
            if (musicHwnd != IntPtr.Zero && IsPointInHwnd(musicHwnd, screenX, screenY))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsPointInHwnd(IntPtr hwnd, int x, int y)
    {
        if (hwnd == IntPtr.Zero || !IsWindow(hwnd)) return false;
        if (GetWindowRect(hwnd, out RECT rect))
        {
            return x >= rect.Left && x <= rect.Right && y >= rect.Top && y <= rect.Bottom;
        }
        return false;
    }

    private void RunOnUIThread(Action action)
    {
        if (_dispatcherQueue != null && !_dispatcherQueue.HasThreadAccess)
        {
            _dispatcherQueue.TryEnqueue(() => action());
        }
        else
        {
            action();
        }
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _disposed = true;

            if (_inputMode == DesktopAnnotationInputMode.Draw)
            {
                ExitDrawMode();
            }

            _presentationCoordinator.PropertyChanged -= OnCoordinatorPropertyChanged;
            _annotationService.StrokesChanged -= OnAnnotationStrokesChanged;
            _annotationService.StateChanged -= OnAnnotationStateChanged;

            _trackingTimer?.Dispose();
            _trackingTimer = null;

            _overlayWindow?.Dispose();
            _overlayWindow = null;
        }
    }

    #region Win32 P/Invoke

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string? lpClassName, string? lpWindowName);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, uint dwAttribute, out RECT pvAttribute, int cbAttribute);

    #endregion
}
