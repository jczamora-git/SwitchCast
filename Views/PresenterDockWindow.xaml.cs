using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using SwitchCast.ViewModels;
using Windows.Graphics;
using WinRT.Interop;

namespace SwitchCast.Views;

/// <summary>
/// Minimal permanent floating presenter companion dock window designed for instant source switching and video playback control.
/// </summary>
public sealed partial class PresenterDockWindow : Window
{
    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_SHOWWINDOW = 0x0040;
    private const uint MONITOR_DEFAULTTONEAREST = 2;

    private const int SW_MINIMIZE = 6;
    private const int SW_RESTORE = 9;

    private AppWindow? _appWindow;
    private InputNonClientPointerSource? _nonClientPointerSource;
    private PresenterDockMenuWindow? _activeMenuWindow;
    private long _lastMenuClosedTicks;
    private readonly SubclassProc _subclassProc;
    private bool _isClosed;
    private bool _isMinimized;
    private bool _isAutoHidden;
    private bool _isRevealedOnHover;
    private bool _isAnimating;
    private bool _hasUserPreferredPosition;
    private int _userPreferredX;
    private int _userPreferredY;
    private int _normalVisibleY;

    private DispatcherQueueTimer? _hoverTimer;
    private DispatcherQueueTimer? _collapseTimer;
    private DispatcherQueueTimer? _slideTimer;
    private int _animStartY;
    private int _animTargetY;
    private int _animStep;
    private const int AnimTotalSteps = 5;

    public PresenterDockWindow()
    {
        _subclassProc = DockSubclassProc;
        ViewModel = App.Current.Services.GetRequiredService<PresenterDockViewModel>();
        ViewModel.SetDispatcherQueue(DispatcherQueue);
        ViewModel.ConfirmCloseAsync = ShowCloseConfirmationDialogAsync;
        InitializeComponent();
        Bindings.Update();

        ViewModel.PropertyChanged += OnViewModelPropertyChanged;
        Closed += OnWindowClosed;

        InitializeAppWindow();

        DockCardBorder.Loaded += OnDockCardLoaded;
        DockCardBorder.SizeChanged += OnDockCardSizeChanged;
    }

    public PresenterDockViewModel ViewModel { get; }

    public IntPtr WindowHandle { get; private set; }

    internal bool IsClosingProgrammatically { get; set; }

    public bool IsMinimized => _isMinimized;

    public bool IsAutoHidden => _isAutoHidden;

    public event EventHandler? Minimized;
    public event EventHandler? Restored;
    public event EventHandler? DockAutoHidden;
    public event EventHandler? DockRevealed;

    public void Minimize()
    {
        EnterAutoHide();
    }

    public void Restore()
    {
        if (_isMinimized)
        {
            if (_appWindow?.Presenter is OverlappedPresenter presenter)
            {
                presenter.Restore();
                Activate();
            }
            else if (WindowHandle != IntPtr.Zero && IsWindow(WindowHandle))
            {
                ShowWindow(WindowHandle, SW_RESTORE);
                SetForegroundWindow(WindowHandle);
            }
        }

        if (_isAutoHidden)
        {
            ExitAutoHide();
        }
        else
        {
            Activate();
        }
    }

    public void EnterAutoHide()
    {
        if (_isClosed || _appWindow is null)
        {
            return;
        }

        CloseActiveMenu();
        _isAutoHidden = true;
        _isRevealedOnHover = false;
        SlideToY(GetHiddenY(), () =>
        {
            DockAutoHidden?.Invoke(this, EventArgs.Empty);
        });
    }

    public void ExitAutoHide()
    {
        if (_isClosed || _appWindow is null)
        {
            return;
        }

        _isAutoHidden = false;
        _isRevealedOnHover = false;
        StopAutoHideTimers();
        SlideToY(_normalVisibleY, () =>
        {
            DockRevealed?.Invoke(this, EventArgs.Empty);
        });
    }

    private int GetHiddenY()
    {
        if (_appWindow is null)
        {
            return 0;
        }

        var hMonitor = MonitorFromWindow(WindowHandle, MONITOR_DEFAULTTONEAREST);
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        int workTop = 0;
        if (GetMonitorInfo(hMonitor, ref info))
        {
            workTop = info.rcWork.Top;
        }

        uint dpi = GetDpiForWindow(WindowHandle);
        if (dpi == 0)
        {
            dpi = 96;
        }
        double scale = dpi / 96.0;
        int handlePixelHeight = (int)Math.Round(12.0 * scale);
        return workTop - (_appWindow.Size.Height - handlePixelHeight);
    }

    private void StartHoverTimer()
    {
        _hoverTimer?.Stop();
        _hoverTimer = DispatcherQueue.CreateTimer();
        _hoverTimer.Interval = TimeSpan.FromMilliseconds(100);
        _hoverTimer.IsRepeating = false;
        _hoverTimer.Tick += (s, e) =>
        {
            _hoverTimer?.Stop();
            _hoverTimer = null;
            if (_isAutoHidden && !_isRevealedOnHover && !_isAnimating)
            {
                _isRevealedOnHover = true;
                SlideToY(_normalVisibleY, null);
            }
        };
        _hoverTimer.Start();
    }

    private void StartCollapseTimer()
    {
        _collapseTimer?.Stop();
        _collapseTimer = DispatcherQueue.CreateTimer();
        _collapseTimer.Interval = TimeSpan.FromMilliseconds(450);
        _collapseTimer.IsRepeating = false;
        _collapseTimer.Tick += (s, e) =>
        {
            _collapseTimer?.Stop();
            _collapseTimer = null;
            if (_isAutoHidden && _isRevealedOnHover && _activeMenuWindow is null && !_isAnimating)
            {
                _isRevealedOnHover = false;
                SlideToY(GetHiddenY(), null);
            }
        };
        _collapseTimer.Start();
    }

    private void StopAutoHideTimers()
    {
        _hoverTimer?.Stop();
        _hoverTimer = null;
        _collapseTimer?.Stop();
        _collapseTimer = null;
        _slideTimer?.Stop();
        _slideTimer = null;
        _isAnimating = false;
    }

    private void SlideToY(int targetY, Action? onCompleted)
    {
        if (_isClosed || _appWindow is null)
        {
            return;
        }

        _slideTimer?.Stop();
        _animStartY = _appWindow.Position.Y;
        _animTargetY = targetY;
        _animStep = 0;
        _isAnimating = true;

        if (_animStartY == _animTargetY)
        {
            _isAnimating = false;
            onCompleted?.Invoke();
            return;
        }

        _slideTimer = DispatcherQueue.CreateTimer();
        _slideTimer.Interval = TimeSpan.FromMilliseconds(20);
        _slideTimer.Tick += (s, _) =>
        {
            if (_isClosed || _appWindow is null)
            {
                _slideTimer?.Stop();
                _isAnimating = false;
                return;
            }

            _animStep++;
            double t = (double)_animStep / AnimTotalSteps;
            double ease = 1.0 - Math.Pow(1.0 - t, 3);
            int currentY = (int)Math.Round(_animStartY + (_animTargetY - _animStartY) * ease);

            _appWindow.Move(new PointInt32(_appWindow.Position.X, currentY));

            if (_animStep >= AnimTotalSteps)
            {
                _slideTimer?.Stop();
                _appWindow.Move(new PointInt32(_appWindow.Position.X, _animTargetY));
                _isAnimating = false;
                onCompleted?.Invoke();
            }
        };
        _slideTimer.Start();
    }

    /// <summary>
    /// Helper method for XAML compiled binding: maps boolean to Visibility.
    /// </summary>
    public static Visibility BoolToVis(bool value) => value ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>
    /// Helper method for XAML compiled binding: maps inverted boolean to Visibility.
    /// </summary>
    public static Visibility InvertBoolToVis(bool value) => value ? Visibility.Collapsed : Visibility.Visible;

    private void InitializeAppWindow()
    {
        WindowHandle = WindowNative.GetWindowHandle(this);
        var windowId = Win32Interop.GetWindowIdFromWindow(WindowHandle);
        _appWindow = AppWindow.GetFromWindowId(windowId);

        if (_appWindow is not null)
        {
            _appWindow.Title = "SwitchCast Presenter Dock";

            if (_appWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.IsAlwaysOnTop = true;
                presenter.IsResizable = false;
                presenter.IsMinimizable = true;
                presenter.IsMaximizable = false;
                presenter.SetBorderAndTitleBar(hasBorder: false, hasTitleBar: false);
            }

            // Strip maximize and sizing border Win32 styles so Windows shell features never maximize the dock
            var style = GetWindowLongPtr(WindowHandle, GWL_STYLE);
            SetWindowLongPtr(WindowHandle, GWL_STYLE, (IntPtr)(style.ToInt64() & ~WS_MAXIMIZEBOX & ~WS_THICKFRAME));

            // Remove SC_MAXIMIZE and SC_SIZE from system menu
            var hMenu = GetSystemMenu(WindowHandle, false);
            if (hMenu != IntPtr.Zero)
            {
                DeleteMenu(hMenu, SC_MAXIMIZE, MF_BYCOMMAND);
                DeleteMenu(hMenu, SC_SIZE, MF_BYCOMMAND);
            }

            // Install native window subclass to safely intercept and block WM_NCLBUTTONDBLCLK on caption
            SetWindowSubclass(WindowHandle, _subclassProc, new UIntPtr(1001), IntPtr.Zero);
            _appWindow.Changed += OnAppWindowChanged;
            _appWindow.Closing += OnAppWindowClosing;

            ApplyWindowSizingAndPosition(ViewModel.HasSecondaryRow, initialCenter: true);

            SetWindowPos(WindowHandle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW);

            try
            {
                _nonClientPointerSource = InputNonClientPointerSource.GetForWindowId(windowId);
            }
            catch
            {
                // NonClient pointer source fallback handled if not supported
            }
        }
    }

    private void OnDockCardLoaded(object sender, RoutedEventArgs e)
    {
        if (!_isClosed && WindowHandle != IntPtr.Zero && IsWindow(WindowHandle))
        {
            UpdateNonClientRegions();
        }
    }

    private void OnDockCardSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!_isClosed && WindowHandle != IntPtr.Zero && IsWindow(WindowHandle))
        {
            UpdateNonClientRegions();
        }
    }

    /// <summary>
    /// Dynamically defines genuine native Windows caption drag regions for non-interactive areas
    /// and ensures interactive controls receive normal client mouse input.
    /// </summary>
    private void UpdateNonClientRegions()
    {
        if (_isClosed || _nonClientPointerSource is null || _appWindow is null || WindowHandle == IntPtr.Zero || !IsWindow(WindowHandle))
        {
            return;
        }

        try
        {
            uint dpi = GetDpiForWindow(WindowHandle);
            if (dpi == 0) dpi = 96;
            double scale = dpi / 96.0;

            int windowWidth = _appWindow.Size.Width;
            int windowHeight = _appWindow.Size.Height;

            if (windowWidth <= 0 || windowHeight <= 0)
            {
                return;
            }

            // 1. Set the entire dock surface as native caption (draggable)
            _nonClientPointerSource.SetRegionRects(
                NonClientRegionKind.Caption,
                [new RectInt32(0, 0, windowWidth, windowHeight)]);

            // 2. Discover all interactive elements and set them as Passthrough (interactive client regions)
            var passthroughRects = new List<RectInt32>();
            CollectInteractiveRects(DockCardBorder, passthroughRects, scale);

            if (passthroughRects.Count > 0)
            {
                _nonClientPointerSource.SetRegionRects(
                    NonClientRegionKind.Passthrough,
                    passthroughRects.ToArray());
            }
        }
        catch
        {
            // Defensive handling for non-client pointer configuration
        }
    }

    private void CollectInteractiveRects(DependencyObject parent, List<RectInt32> rects, double scale)
    {
        int count = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is FrameworkElement fe && fe.Visibility == Visibility.Visible)
            {
                if (IsDirectInteractiveControl(fe))
                {
                    try
                    {
                        var transform = fe.TransformToVisual(DockCardBorder);
                        var bounds = transform.TransformBounds(new Windows.Foundation.Rect(0, 0, fe.ActualWidth, fe.ActualHeight));

                        if (bounds.Width > 0 && bounds.Height > 0)
                        {
                            int x = (int)Math.Floor(bounds.X * scale);
                            int y = (int)Math.Floor(bounds.Y * scale);
                            int w = (int)Math.Ceiling(bounds.Width * scale);
                            int h = (int)Math.Ceiling(bounds.Height * scale);

                            rects.Add(new RectInt32(x, y, w, h));
                        }
                    }
                    catch
                    {
                        // Ignore visual transform issues on unattached nodes
                    }
                }
                else
                {
                    CollectInteractiveRects(child, rects, scale);
                }
            }
        }
    }

    private static bool IsDirectInteractiveControl(FrameworkElement element)
    {
        return element is ButtonBase ||
               element is ComboBox ||
               element is Slider ||
               element is TextBox ||
               element is ToggleSwitch ||
               element is ListViewItem ||
               element.Name == "RevealHandleTab";
    }

    private void OnRevealHandlePointerEntered(object sender, PointerRoutedEventArgs e)
    {
        if (!_isAutoHidden || _isRevealedOnHover || _isAnimating)
        {
            return;
        }

        StartHoverTimer();
    }

    private void OnDockPointerEntered(object sender, PointerRoutedEventArgs e)
    {
        if (_isAutoHidden)
        {
            _collapseTimer?.Stop();
            _collapseTimer = null;

            if (!_isRevealedOnHover && !_isAnimating)
            {
                StartHoverTimer();
            }
        }
    }

    private void OnDockPointerExited(object sender, PointerRoutedEventArgs e)
    {
        if (_isAutoHidden && _isRevealedOnHover && _activeMenuWindow is null && !_isAnimating)
        {
            StartCollapseTimer();
        }
    }

    private void ApplyWindowSizingAndPosition(bool isVideoActive, bool initialCenter = false)
    {
        CloseActiveMenu();

        if (_isClosed || _appWindow is null || WindowHandle == IntPtr.Zero || !IsWindow(WindowHandle))
        {
            return;
        }

        try
        {
            uint dpi = GetDpiForWindow(WindowHandle);
            if (dpi == 0)
            {
                dpi = 96;
            }

            double scale = dpi / 96.0;

            // Baseline width: 760 DIPs (comfortable single row with drawing, music & window controls).
            // Height: 54 DIPs for standard sources, 88 DIPs when secondary controls row (PowerPoint / Video) is active.
            double widthDip = 760.0;
            double heightDip = isVideoActive ? 88.0 : 54.0;

            int pixelWidth = (int)Math.Round(widthDip * scale);
            int pixelHeight = (int)Math.Round(heightDip * scale);

            _appWindow.Resize(new SizeInt32(pixelWidth, pixelHeight));

            if (initialCenter || !_hasUserPreferredPosition)
            {
                CenterDockOnTopWorkArea(pixelWidth);
            }
            else
            {
                var hMonitor = MonitorFromWindow(WindowHandle, MONITOR_DEFAULTTONEAREST);
                var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
                if (GetMonitorInfo(hMonitor, ref info) && IsPositionInsideWorkArea(_userPreferredX, _userPreferredY, pixelWidth, pixelHeight, info.rcWork))
                {
                    _appWindow.Move(new PointInt32(_userPreferredX, _isAutoHidden ? GetHiddenY() : _userPreferredY));
                }
                else
                {
                    CenterDockOnTopWorkArea(pixelWidth);
                }
            }

            DispatcherQueue.TryEnqueue(UpdateNonClientRegions);
        }
        catch (Exception ex)
        {
            Services.Diagnostics.SwitchCastDiagnostics.LogException(
                nameof(PresenterDockWindow),
                nameof(ApplyWindowSizingAndPosition),
                ex);
        }
    }

    private void CenterDockOnTopWorkArea(int pixelWidth)
    {
        if (_appWindow is null)
        {
            return;
        }

        var hMonitor = MonitorFromWindow(WindowHandle, MONITOR_DEFAULTTONEAREST);
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };

        if (GetMonitorInfo(hMonitor, ref info))
        {
            int workWidth = info.rcWork.Right - info.rcWork.Left;
            int targetX = info.rcWork.Left + (workWidth - pixelWidth) / 2;

            uint dpi = GetDpiForWindow(WindowHandle);
            if (dpi == 0)
            {
                dpi = 96;
            }
            double scale = dpi / 96.0;
            int targetY = info.rcWork.Top + (int)Math.Round(12.0 * scale);

            _normalVisibleY = targetY;

            if (_hasUserPreferredPosition && IsPositionInsideWorkArea(_userPreferredX, _userPreferredY, pixelWidth, _appWindow.Size.Height, info.rcWork))
            {
                targetX = _userPreferredX;
                targetY = _userPreferredY;
                _normalVisibleY = targetY;
            }

            int finalY = _isAutoHidden ? GetHiddenY() : targetY;
            _appWindow.Move(new PointInt32(targetX, finalY));
        }
    }

    private static bool IsPositionInsideWorkArea(int x, int y, int width, int height, RECT rcWork)
    {
        return x >= rcWork.Left - 50 &&
               x + width <= rcWork.Right + 50 &&
               y >= rcWork.Top &&
               y + height <= rcWork.Bottom + 50;
    }

    private void OnTimelineSliderPointerCaptureLost(object sender, PointerRoutedEventArgs e)
    {
        if (sender is Slider slider)
        {
            ViewModel.CompleteScrubbing(slider.Value);
        }
    }

    private void OnSourceSelectorClicked(object sender, RoutedEventArgs e)
    {
        ToggleMenu(PresenterDockMenuType.QueuedSources, sender as FrameworkElement);
    }

    private void OnModeSelectorClicked(object sender, RoutedEventArgs e)
    {
        ToggleMenu(PresenterDockMenuType.SwitchMode, sender as FrameworkElement);
    }

    private void OnMoreOptionsClicked(object sender, RoutedEventArgs e)
    {
        ToggleMenu(PresenterDockMenuType.MoreOptions, sender as FrameworkElement);
    }

    private void OnMusicClicked(object sender, RoutedEventArgs e)
    {
        ToggleMenu(PresenterDockMenuType.Music, sender as FrameworkElement);
    }

    private void ToggleMenu(PresenterDockMenuType type, FrameworkElement? anchor)
    {
        if (anchor is null)
        {
            return;
        }

        long now = DateTime.UtcNow.Ticks;
        if (now - _lastMenuClosedTicks < TimeSpan.FromMilliseconds(200).Ticks &&
            _activeMenuWindow?.CurrentMenuType == type)
        {
            CloseActiveMenu();
            return;
        }

        if (_activeMenuWindow is not null)
        {
            bool isSameType = _activeMenuWindow.CurrentMenuType == type;
            CloseActiveMenu();
            if (isSameType)
            {
                return;
            }
        }

        _collapseTimer?.Stop();
        _collapseTimer = null;

        var menu = new PresenterDockMenuWindow(ViewModel);
        _activeMenuWindow = menu;
        menu.Closed += (s, _) =>
        {
            _lastMenuClosedTicks = DateTime.UtcNow.Ticks;
            if (ReferenceEquals(_activeMenuWindow, s))
            {
                _activeMenuWindow = null;
            }

            if (_isAutoHidden && _isRevealedOnHover)
            {
                StartCollapseTimer();
            }
        };

        menu.ShowMenu(type, anchor, WindowHandle);
    }

    public void CloseActiveMenu()
    {
        if (_activeMenuWindow is not null)
        {
            var menu = _activeMenuWindow;
            _activeMenuWindow = null;
            _lastMenuClosedTicks = DateTime.UtcNow.Ticks;
            menu.CloseMenu();

            if (_isAutoHidden && _isRevealedOnHover)
            {
                StartCollapseTimer();
            }
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_isClosed || WindowHandle == IntPtr.Zero || !IsWindow(WindowHandle))
        {
            return;
        }

        if (e.PropertyName == nameof(PresenterDockViewModel.HasSecondaryRow) ||
            e.PropertyName == nameof(PresenterDockViewModel.IsActiveSourcePowerPoint) ||
            e.PropertyName == nameof(PresenterDockViewModel.IsActiveSourceVideo) ||
            e.PropertyName == nameof(PresenterDockViewModel.PowerPointRowVisibility) ||
            e.PropertyName == nameof(PresenterDockViewModel.VideoPlaybackRowVisibility))
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                if (_isClosed || WindowHandle == IntPtr.Zero || !IsWindow(WindowHandle))
                {
                    return;
                }

                try
                {
                    Bindings.Update();
                    ApplyWindowSizingAndPosition(ViewModel.HasSecondaryRow, initialCenter: false);
                }
                catch (Exception ex)
                {
                    Services.Diagnostics.SwitchCastDiagnostics.LogException(
                        nameof(PresenterDockWindow),
                        nameof(OnViewModelPropertyChanged),
                        ex);
                }
            });
        }
    }

    private void OnAppWindowChanged(AppWindow sender, AppWindowChangedEventArgs args)
    {
        if (_isClosed || WindowHandle == IntPtr.Zero || !IsWindow(WindowHandle))
        {
            return;
        }

        if (args.DidPositionChange && !_isAutoHidden && !_isAnimating)
        {
            _userPreferredX = sender.Position.X;
            _userPreferredY = sender.Position.Y;
            _normalVisibleY = _userPreferredY;
            _hasUserPreferredPosition = true;
        }

        if (args.DidPresenterChange || args.DidSizeChange)
        {
            if (sender.Presenter is OverlappedPresenter presenter)
            {
                if (presenter.State == OverlappedPresenterState.Maximized)
                {
                    presenter.Restore();
                    ApplyWindowSizingAndPosition(ViewModel.HasSecondaryRow, initialCenter: false);
                }
                else if (presenter.State == OverlappedPresenterState.Minimized)
                {
                    if (!_isMinimized)
                    {
                        _isMinimized = true;
                        Minimized?.Invoke(this, EventArgs.Empty);
                    }
                }
                else if (presenter.State == OverlappedPresenterState.Restored)
                {
                    if (_isMinimized)
                    {
                        _isMinimized = false;
                        Restored?.Invoke(this, EventArgs.Empty);
                    }
                }
            }
        }
    }

    private async void OnAppWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        Services.Diagnostics.SwitchCastDiagnostics.LogInfo(
            nameof(PresenterDockWindow),
            $"Closing event received | HWND=0x{WindowHandle:X} | PID={Environment.ProcessId} | Programmatic={IsClosingProgrammatically} | HasActivePresentation={ViewModel.HasActivePresentation}");

        if (IsClosingProgrammatically)
        {
            return;
        }

        var lifecycle = App.Current.Services.GetService<Services.IApplicationLifecycleService>();
        if (lifecycle is not null && (lifecycle.IsShuttingDown || lifecycle.IsShutdownApproved))
        {
            return;
        }

        if (ViewModel.HasActivePresentation)
        {
            args.Cancel = true;
            await ViewModel.CloseDockCommand.ExecuteAsync(null);
        }
    }

    private async Task<bool> ShowCloseConfirmationDialogAsync()
    {
        try
        {
            return await PresenterDockConfirmationWindow.ShowConfirmationAsync(WindowHandle);
        }
        catch (Exception ex)
        {
            Services.Diagnostics.SwitchCastDiagnostics.LogException(nameof(PresenterDockWindow), nameof(ShowCloseConfirmationDialogAsync), ex);
            return false;
        }
    }

    private void OnWindowClosed(object sender, WindowEventArgs args)
    {
        _isClosed = true;

        Services.Diagnostics.SwitchCastDiagnostics.LogInfo(
            nameof(PresenterDockWindow),
            $"Closed | HWND=0x{WindowHandle:X} | PID={Environment.ProcessId}");

        StopAutoHideTimers();
        CloseActiveMenu();

        DockCardBorder.Loaded -= OnDockCardLoaded;
        DockCardBorder.SizeChanged -= OnDockCardSizeChanged;

        if (_appWindow is not null)
        {
            _appWindow.Changed -= OnAppWindowChanged;
            _appWindow.Closing -= OnAppWindowClosing;
            _appWindow = null;
        }

        _nonClientPointerSource = null;

        if (WindowHandle != IntPtr.Zero)
        {
            if (IsWindow(WindowHandle))
            {
                RemoveWindowSubclass(WindowHandle, _subclassProc, new UIntPtr(1001));
            }
            WindowHandle = IntPtr.Zero;
        }

        ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        ViewModel.Dispose();
    }

    private IntPtr DockSubclassProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam, UIntPtr uIdSubclass, IntPtr dwRefData)
    {
        const uint WM_NCLBUTTONDBLCLK = 0x00A3;
        const uint WM_SYSCOMMAND = 0x0112;
        const uint WM_GETMINMAXINFO = 0x0024;
        const int HTCAPTION = 2;

        switch (uMsg)
        {
            case WM_NCLBUTTONDBLCLK:
                if ((int)wParam == HTCAPTION)
                {
                    // Block caption double-click from maximizing or resizing the floating dock
                    return IntPtr.Zero;
                }
                break;

            case WM_SYSCOMMAND:
                uint cmd = (uint)(wParam.ToInt64() & 0xFFF0);
                if (cmd == SC_MAXIMIZE)
                {
                    // Block maximize system command
                    return IntPtr.Zero;
                }
                break;

            case WM_GETMINMAXINFO:
                var result = DefSubclassProc(hWnd, uMsg, wParam, lParam);
                if (lParam != IntPtr.Zero)
                {
                    try
                    {
                        var mmi = Marshal.PtrToStructure<MINMAXINFO>(lParam);
                        uint dpi = GetDpiForWindow(hWnd);
                        if (dpi == 0) dpi = 96;
                        double scale = dpi / 96.0;
                        double widthDip = 680.0;
                        double heightDip = ViewModel.HasSecondaryRow ? 86.0 : 52.0;
                        int pixelWidth = (int)Math.Round(widthDip * scale);
                        int pixelHeight = (int)Math.Round(heightDip * scale);

                        mmi.ptMaxTrackSize.X = pixelWidth;
                        mmi.ptMaxTrackSize.Y = pixelHeight;
                        mmi.ptMaxSize.X = pixelWidth;
                        mmi.ptMaxSize.Y = pixelHeight;
                        Marshal.StructureToPtr(mmi, lParam, false);
                    }
                    catch
                    {
                        // Ignore marshaling errors
                    }
                }
                return result;
        }

        return DefSubclassProc(hWnd, uMsg, wParam, lParam);
    }

    private const int GWL_STYLE = -16;
    private const long WS_MAXIMIZEBOX = 0x00010000L;
    private const long WS_THICKFRAME = 0x00040000L;
    private const uint SC_MAXIMIZE = 0xF030;
    private const uint SC_SIZE = 0xF000;
    private const uint MF_BYCOMMAND = 0x00000000;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MINMAXINFO
    {
        public POINT ptReserved;
        public POINT ptMaxSize;
        public POINT ptMaxPosition;
        public POINT ptMinTrackSize;
        public POINT ptMaxTrackSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public int dwFlags;
    }

    [DllImport("comctl32.dll", SetLastError = true)]
    private static extern bool SetWindowSubclass(IntPtr hWnd, SubclassProc pfnSubclass, UIntPtr uIdSubclass, IntPtr dwRefData);

    [DllImport("comctl32.dll", SetLastError = true)]
    private static extern bool RemoveWindowSubclass(IntPtr hWnd, SubclassProc pfnSubclass, UIntPtr uIdSubclass);

    [DllImport("comctl32.dll", SetLastError = true)]
    private static extern IntPtr DefSubclassProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);

    private delegate IntPtr SubclassProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam, UIntPtr uIdSubclass, IntPtr dwRefData);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll")]
    private static extern IntPtr GetSystemMenu(IntPtr hWnd, bool bRevert);

    [DllImport("user32.dll")]
    private static extern bool DeleteMenu(IntPtr hMenu, uint uPosition, uint uFlags);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);
}
