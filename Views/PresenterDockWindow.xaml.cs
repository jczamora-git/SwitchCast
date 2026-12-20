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
/// Minimal permanent floating presenter companion dock window designed for instant source switching and live presentation control.
/// Operates with an explicit state machine: Visible -> Hidden -> Revealed (hover over top-edge trigger).
/// Once revealed, stays revealed until manually hidden.
/// </summary>
public sealed partial class PresenterDockWindow : Window
{
    public const double StandardDockWidthDip = 1080.0;
    public const double DockHeightDip = 38.0;

    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_SHOWWINDOW = 0x0040;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint MONITOR_DEFAULTTONEAREST = 2;

    private const int SW_HIDE = 0;
    private const int SW_SHOWNOACTIVATE = 4;
    private const int SW_RESTORE = 9;

    private AppWindow? _appWindow;
    private InputNonClientPointerSource? _nonClientPointerSource;
    private PresenterDockMenuWindow? _activeMenuWindow;
    private PresenterDockTriggerWindow? _triggerWindow;
    private long _lastMenuClosedTicks;
    private readonly SubclassProc _subclassProc;
    private bool _isClosed;
    private bool _isMinimized;
    private bool _isAutoHidden;
    private bool _hasUserPreferredPosition;
    private int _userPreferredX;
    private int _userPreferredY;
    private double _currentDockWidthDip = StandardDockWidthDip;
    private bool _nonClientRegionsPending;
    private RegionZoomSelectorWindow? _activeRegionZoomWindow;
    private Services.Presenter.DesktopRegionZoomOverlayWindow? _desktopZoomOverlay;
    private Timer? _zoomOverlayTrackTimer;
    private IntPtr _zoomOverlayTargetHwnd;

    public PresenterDockWindow()
    {
        _subclassProc = DockSubclassProc;
        ViewModel = App.Current.Services.GetRequiredService<PresenterDockViewModel>();
        ViewModel.SetDispatcherQueue(DispatcherQueue);
        ViewModel.ConfirmCloseAsync = ShowCloseConfirmationDialogAsync;
        InitializeComponent();
        Bindings.Update();

        ViewModel.PropertyChanged += OnViewModelPropertyChanged;
        ViewModel.RegionZoomRequested += OnRegionZoomRequested;
        ViewModel.RegionZoomCancelRequested += OnRegionZoomCancelRequested;
        Closed += OnWindowClosed;

        InitializeAppWindow();

        _triggerWindow = new PresenterDockTriggerWindow(OnTriggerHovered);

        DockCardBorder.Loaded += OnDockCardLoaded;
        DockCardBorder.SizeChanged += OnDockCardSizeChanged;
        DockCardBorder.LayoutUpdated += OnDockCardLayoutUpdated;
    }

    public PresenterDockViewModel ViewModel { get; }

    public IntPtr WindowHandle { get; private set; }

    public IntPtr ActiveMenuWindowHandle => _activeMenuWindow?.WindowHandle ?? IntPtr.Zero;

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
        if (_isAutoHidden)
        {
            ExitAutoHide();
        }
        else
        {
            if (WindowHandle != IntPtr.Zero && IsWindow(WindowHandle))
            {
                ShowWindow(WindowHandle, SW_RESTORE);
                SetForegroundWindow(WindowHandle);
            }
            Activate();
        }
    }

    private bool _hasActivatedOnce;

    /// <summary>
    /// Displays the dock without stealing foreground focus.
    /// </summary>
    public void ShowNoActivate()
    {
        if (_isClosed) return;

        if (!_hasActivatedOnce)
        {
            _hasActivatedOnce = true;
            Activate();
        }

        if (WindowHandle != IntPtr.Zero && IsWindow(WindowHandle))
        {
            ShowWindow(WindowHandle, SW_SHOWNOACTIVATE);
            SetWindowPos(WindowHandle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
        }
    }

    /// <summary>
    /// Re-asserts the dock as topmost without activating.
    /// </summary>
    public void ReassertTopmost()
    {
        if (_isClosed || WindowHandle == IntPtr.Zero || !IsWindow(WindowHandle)) return;
        SetWindowPos(WindowHandle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
    }

    public void EnterAutoHide()
    {
        if (_isClosed || _appWindow is null || WindowHandle == IntPtr.Zero) return;

        CloseActiveMenu();
        _isAutoHidden = true;
        _isMinimized = true;

        // Hide dock window
        ShowWindow(WindowHandle, SW_HIDE);

        // Position and show top-edge trigger window at presenter monitor work area top-center
        ShowTriggerAtTopEdge();

        Minimized?.Invoke(this, EventArgs.Empty);
        DockAutoHidden?.Invoke(this, EventArgs.Empty);
    }

    public void ExitAutoHide()
    {
        if (_isClosed || _appWindow is null || WindowHandle == IntPtr.Zero) return;

        _isAutoHidden = false;
        _isMinimized = false;

        // Hide trigger window
        _triggerWindow?.Hide();

        // Reveal dock window and stay revealed
        ShowWindow(WindowHandle, SW_SHOWNOACTIVATE);
        SetWindowPos(WindowHandle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);

        Restored?.Invoke(this, EventArgs.Empty);
        DockRevealed?.Invoke(this, EventArgs.Empty);
    }

    private void OnTriggerHovered()
    {
        if (_isClosed) return;

        DispatcherQueue.TryEnqueue(() =>
        {
            if (_isAutoHidden)
            {
                ExitAutoHide();
            }
        });
    }

    private void ShowTriggerAtTopEdge()
    {
        if (_triggerWindow is null || WindowHandle == IntPtr.Zero) return;

        uint dpi = GetDpiForWindow(WindowHandle);
        if (dpi == 0) dpi = 96;
        double scale = dpi / 96.0;

        var hMonitor = MonitorFromWindow(WindowHandle, MONITOR_DEFAULTTONEAREST);
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };

        if (GetMonitorInfo(hMonitor, ref info))
        {
            int triggerW = (int)Math.Round(120.0 * scale);
            int triggerH = (int)Math.Round(20.0 * scale);
            int triggerX;

            if (_hasUserPreferredPosition && _appWindow is not null)
            {
                int dockCenterX = _userPreferredX + _appWindow.Size.Width / 2;
                triggerX = dockCenterX - triggerW / 2;
                triggerX = Math.Clamp(triggerX, info.rcWork.Left, info.rcWork.Right - triggerW);
            }
            else
            {
                triggerX = info.rcWork.Left + ((info.rcWork.Right - info.rcWork.Left) - triggerW) / 2;
            }

            int triggerY = info.rcWork.Top;

            _triggerWindow.Show(triggerX, triggerY, triggerW, triggerH);
        }
    }

    /// <summary>
    /// Calculates the required dock width in DIPs to fully accommodate all visible/expanded tool groups
    /// without clipping any controls, ensuring at least StandardDockWidthDip.
    /// </summary>
    public double CalculateDesiredDockWidthDip()
    {
        double width = StandardDockWidthDip;

        if (PrimaryToolbarGrid is not null)
        {
            try
            {
                PrimaryToolbarGrid.Measure(new Windows.Foundation.Size(double.PositiveInfinity, DockHeightDip));
                double measured = PrimaryToolbarGrid.DesiredSize.Width + 16.0;
                if (measured > width)
                {
                    width = measured;
                }
            }
            catch
            {
            }
        }

        return width;
    }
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

            ApplyWindowSizingAndPosition(initialCenter: true);

            SetWindowPos(WindowHandle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW);

            try
            {
                _nonClientPointerSource = InputNonClientPointerSource.GetForWindowId(windowId);
            }
            catch
            {
            }
        }
    }

    private void OnDockCardLoaded(object sender, RoutedEventArgs e)
    {
        if (!_isClosed && WindowHandle != IntPtr.Zero && IsWindow(WindowHandle))
        {
            UpdateNonClientRegions();
            UpdateActiveButtonStates();
        }
    }

    private void OnDockCardSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!_isClosed && WindowHandle != IntPtr.Zero && IsWindow(WindowHandle))
        {
            UpdateNonClientRegions();
        }
    }

    private void OnDockCardLayoutUpdated(object? sender, object e)
    {
        if (_nonClientRegionsPending && !_isClosed && WindowHandle != IntPtr.Zero && IsWindow(WindowHandle))
        {
            _nonClientRegionsPending = false;
            UpdateNonClientRegions();
        }
    }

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

            // 2. Discover all interactive elements and set them as Passthrough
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
        }
    }

    private void CollectInteractiveRects(DependencyObject parent, List<RectInt32> rects, double scale)
    {
        int count = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is FrameworkElement fe && fe.Visibility == Visibility.Visible && fe.ActualWidth > 0 && fe.ActualHeight > 0)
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
               element is ListViewItem;
    }

    private void ApplyWindowSizingAndPosition(bool initialCenter = false)
    {
        if (_isClosed || _appWindow is null || WindowHandle == IntPtr.Zero || !IsWindow(WindowHandle))
        {
            return;
        }

        try
        {
            uint dpi = GetDpiForWindow(WindowHandle);
            if (dpi == 0) dpi = 96;
            double scale = dpi / 96.0;

            double desiredDip = CalculateDesiredDockWidthDip();
            _currentDockWidthDip = desiredDip;

            int pixelWidth = (int)Math.Round(_currentDockWidthDip * scale);
            int pixelHeight = (int)Math.Round(DockHeightDip * scale);

            var hMonitor = MonitorFromWindow(WindowHandle, MONITOR_DEFAULTTONEAREST);
            var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
            if (GetMonitorInfo(hMonitor, ref info))
            {
                int maxAllowedWidth = Math.Max(400, (info.rcWork.Right - info.rcWork.Left) - 24);
                if (pixelWidth > maxAllowedWidth)
                {
                    pixelWidth = maxAllowedWidth;
                }
            }

            _appWindow.Resize(new SizeInt32(pixelWidth, pixelHeight));

            if (initialCenter || !_hasUserPreferredPosition)
            {
                CenterDockOnTopWorkArea(pixelWidth);
            }
            else
            {
                if (GetMonitorInfo(hMonitor, ref info) && IsPositionInsideWorkArea(_userPreferredX, _userPreferredY, pixelWidth, pixelHeight, info.rcWork))
                {
                    _appWindow.Move(new PointInt32(_userPreferredX, _userPreferredY));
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
        if (_appWindow is null) return;

        var hMonitor = MonitorFromWindow(WindowHandle, MONITOR_DEFAULTTONEAREST);
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };

        if (GetMonitorInfo(hMonitor, ref info))
        {
            int workWidth = info.rcWork.Right - info.rcWork.Left;
            int x = info.rcWork.Left + (workWidth - pixelWidth) / 2;

            uint dpi = GetDpiForWindow(WindowHandle);
            if (dpi == 0) dpi = 96;
            double scale = dpi / 96.0;
            int y = info.rcWork.Top + (int)Math.Round(8.0 * scale);

            _userPreferredX = x;
            _userPreferredY = y;
            _hasUserPreferredPosition = true;

            _appWindow.Move(new PointInt32(x, y));
        }
    }

    private static bool IsPositionInsideWorkArea(int x, int y, int width, int height, RECT workArea)
    {
        return x >= workArea.Left &&
               (x + width) <= workArea.Right &&
               y >= workArea.Top &&
               (y + height) <= workArea.Bottom;
    }

    private void OnSourceSelectorClicked(object sender, RoutedEventArgs e)
    {
        ToggleMenuWindow(PresenterDockMenuType.QueuedSources, ExpandedSourceButton);
    }

    private void OnModeSelectorClicked(object sender, RoutedEventArgs e)
    {
        ToggleMenuWindow(PresenterDockMenuType.SwitchMode, ExpandedModeButton);
    }

    private void ToggleMenuWindow(PresenterDockMenuType type, FrameworkElement anchor)
    {
        if (_isClosed || WindowHandle == IntPtr.Zero || !IsWindow(WindowHandle)) return;

        if (DateTime.UtcNow.Ticks - _lastMenuClosedTicks < TimeSpan.FromMilliseconds(200).Ticks)
        {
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

        var menu = new PresenterDockMenuWindow(ViewModel);
        _activeMenuWindow = menu;
        menu.Closed += (s, _) =>
        {
            _lastMenuClosedTicks = DateTime.UtcNow.Ticks;
            if (ReferenceEquals(_activeMenuWindow, s))
            {
                _activeMenuWindow = null;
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
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_isClosed || WindowHandle == IntPtr.Zero || !IsWindow(WindowHandle)) return;

        if (e.PropertyName == nameof(ViewModel.IsBlackout) ||
            e.PropertyName == nameof(ViewModel.IsPaused) ||
            e.PropertyName == nameof(ViewModel.ShowPresentationCursor) ||
            e.PropertyName == nameof(ViewModel.IsFullscreen) ||
            e.PropertyName == nameof(ViewModel.IsDrawingToolbarVisible) ||
            e.PropertyName == nameof(ViewModel.IsDrawingArmed) ||
            e.PropertyName == nameof(ViewModel.IsMusicPlayerVisible) ||
            e.PropertyName == nameof(ViewModel.IsBackgroundMusicPlaying) ||
            e.PropertyName == nameof(ViewModel.IsBackgroundMusicMuted) ||
            e.PropertyName == nameof(ViewModel.IsRegionZoomToolbarOpen) ||
            e.PropertyName == nameof(ViewModel.IsRegionZoomActive) ||
            e.PropertyName == nameof(ViewModel.IsSelectingZoomRegion) ||
            e.PropertyName == nameof(ViewModel.IsRegionLocked))
        {
            DispatcherQueue.TryEnqueue(UpdateActiveButtonStates);
        }

        if (e.PropertyName == nameof(ViewModel.IsPresentationGroupExpanded) ||
            e.PropertyName == nameof(ViewModel.IsToolsGroupExpanded) ||
            e.PropertyName == nameof(ViewModel.IsNavigationGroupExpanded) ||
            e.PropertyName == nameof(ViewModel.ContextualGroupVisibility) ||
            e.PropertyName == nameof(ViewModel.PowerPointRowVisibility) ||
            e.PropertyName == nameof(ViewModel.VideoPlaybackRowVisibility) ||
            e.PropertyName == nameof(ViewModel.ActiveSourceTitle))
        {
            _nonClientRegionsPending = true;
            DockCardBorder?.InvalidateArrange();

            DispatcherQueue.TryEnqueue(() =>
            {
                double desired = CalculateDesiredDockWidthDip();
                if (Math.Abs(desired - _currentDockWidthDip) > 1.0)
                {
                    _currentDockWidthDip = desired;
                    ApplyWindowSizingAndPosition(initialCenter: false);
                }
            });
        }
    }

    private void UpdateActiveButtonStates()
    {
        if (_isClosed || WindowHandle == IntPtr.Zero || !IsWindow(WindowHandle)) return;

        try
        {
            var accentBrush = (Brush)Application.Current.Resources["AccentFillColorDefaultBrush"];
            var subtleBrush = (Brush)Application.Current.Resources["SubtleFillColorSecondaryBrush"];
            var transparentBrush = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
            var primaryTextBrush = (Brush)Application.Current.Resources["TextFillColorPrimaryBrush"];
            var secondaryTextBrush = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"];
            var whiteBrush = new SolidColorBrush(Microsoft.UI.Colors.White);

            // 1. Blackout
            if (ViewModel.IsBlackout)
            {
                BlackoutButton.Background = accentBrush;
                BlackoutIcon.Foreground = whiteBrush;
            }
            else
            {
                BlackoutButton.Background = transparentBrush;
                BlackoutIcon.Foreground = primaryTextBrush;
            }

            // 2. Pause
            if (ViewModel.IsPaused)
            {
                PauseButton.Background = accentBrush;
                PauseIcon.Foreground = whiteBrush;
            }
            else
            {
                PauseButton.Background = transparentBrush;
                PauseIcon.Foreground = primaryTextBrush;
            }

            // 3. Presentation Cursor
            if (ViewModel.ShowPresentationCursor)
            {
                CursorButton.Background = accentBrush;
                CursorIcon.Foreground = whiteBrush;
            }
            else
            {
                CursorButton.Background = transparentBrush;
                CursorIcon.Foreground = primaryTextBrush;
            }

            // 4. Fullscreen
            if (ViewModel.IsFullscreen)
            {
                FullscreenButton.Background = accentBrush;
                FullscreenIcon.Foreground = whiteBrush;
            }
            else
            {
                FullscreenButton.Background = transparentBrush;
                FullscreenIcon.Foreground = primaryTextBrush;
            }

            // 5. Drawing Toolbar Visibility
            if (ViewModel.IsDrawingToolbarVisible)
            {
                DrawingButton.Background = accentBrush;
                DrawingIcon.Foreground = whiteBrush;
            }
            else
            {
                DrawingButton.Background = transparentBrush;
                DrawingIcon.Foreground = ViewModel.IsDrawingArmed ? accentBrush : primaryTextBrush;
            }

            // 6. Music Player Visibility (represents window visibility, not audio playback)
            if (ViewModel.IsMusicPlayerVisible)
            {
                ExpandedMusicButton.Background = accentBrush;
                ExpandedMusicIcon.Foreground = whiteBrush;
            }
            else
            {
                ExpandedMusicButton.Background = transparentBrush;
                ExpandedMusicIcon.Foreground = primaryTextBrush;
            }

            // 7. Region Zoom Toolbar / Active State (matches Drawing Tools styling)
            if (ViewModel.IsRegionZoomToolbarOpen)
            {
                RegionZoomButton.Background = accentBrush;
                RegionZoomIcon.Foreground = whiteBrush;
            }
            else
            {
                RegionZoomButton.Background = transparentBrush;
                RegionZoomIcon.Foreground = ViewModel.IsRegionZoomActive ? accentBrush : primaryTextBrush;
            }
        }
        catch
        {
        }
    }

    private void OnAppWindowChanged(AppWindow sender, AppWindowChangedEventArgs args)
    {
        if (_isClosed || WindowHandle == IntPtr.Zero || !IsWindow(WindowHandle)) return;

        if (args.DidPositionChange && _appWindow is not null && !_isAutoHidden)
        {
            _userPreferredX = _appWindow.Position.X;
            _userPreferredY = _appWindow.Position.Y;
            _hasUserPreferredPosition = true;
        }

        if (args.DidPresenterChange)
        {
            if (sender.Presenter is OverlappedPresenter presenter)
            {
                if (presenter.State == OverlappedPresenterState.Maximized)
                {
                    presenter.Restore();
                }
            }
        }
    }

    private async void OnAppWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        args.Cancel = true;

        if (IsClosingProgrammatically)
        {
            args.Cancel = false;
            return;
        }

        bool confirmed = await ShowCloseConfirmationDialogAsync();
        if (confirmed)
        {
            IsClosingProgrammatically = true;
            ViewModel.StopPresentationCommand.Execute(null);
        }
    }

    private async Task<bool> ShowCloseConfirmationDialogAsync()
    {
        if (_isClosed || WindowHandle == IntPtr.Zero || !IsWindow(WindowHandle)) return false;
        return await PresenterDockConfirmationWindow.ShowConfirmationAsync(WindowHandle);
    }

    private void OnRegionZoomRequested(object? sender, bool editExisting)
    {
        if (_isClosed || !ViewModel.CanUseRegionZoom || ViewModel.IsRegionLocked)
        {
            return;
        }

        var coordinator = App.Current.Services.GetRequiredService<Services.IPresentationCoordinator>();
        var captureCoordinator = App.Current.Services.GetService<Services.Capture.ICaptureCoordinator>();
        var initialRegion = editExisting ? (ViewModel.PendingZoomRegion ?? coordinator.ActiveZoomRegion) : null;

        ViewModel.IsSelectingZoomRegion = true;
        ViewModel.ZoomState = editExisting ? Models.RegionZoomState.Editing : Models.RegionZoomState.Selecting;

        // 1. Prefer transparent desktop overlay for live Window / Display sources
        if (TryGetSourceScreenBounds(coordinator.CurrentPresentationSource, out int x, out int y, out int w, out int h, out IntPtr targetHwnd))
        {
            _activeRegionZoomWindow?.Close();
            _activeRegionZoomWindow = null;

            _desktopZoomOverlay ??= new Services.Presenter.DesktopRegionZoomOverlayWindow(
                isPointInPresenterWindow: IsPointInPresenterWindow,
                onPendingRegionChanged: region => DispatcherQueue.TryEnqueue(() =>
                {
                    ViewModel.PendingZoomRegion = region;
                }),
                onCancelRequested: () => DispatcherQueue.TryEnqueue(() =>
                {
                    ViewModel.CancelPendingZoomCommand.Execute(null);
                }),
                onApplyRequested: () => DispatcherQueue.TryEnqueue(() =>
                {
                    if (ViewModel.ApplyPendingZoomCommand.CanExecute(null))
                    {
                        ViewModel.ApplyPendingZoomCommand.Execute(null);
                    }
                }),
                onReassertToolbarZOrder: () => DispatcherQueue.TryEnqueue(ReassertPresenterToolbarsAboveOverlay));

            if (_desktopZoomOverlay.BeginSelection(x, y, w, h, initialRegion))
            {
                _zoomOverlayTargetHwnd = targetHwnd;
                StartZoomOverlayTracking();
                Services.Diagnostics.SwitchCastDiagnostics.LogInfo(
                    nameof(PresenterDockWindow),
                    $"Opened transparent desktop Region Zoom overlay | Bounds=({x},{y},{w}x{h}) | Edit={editExisting}");
                return;
            }
            else
            {
                Services.Diagnostics.SwitchCastDiagnostics.LogWarning(
                    nameof(PresenterDockWindow),
                    "DesktopRegionZoomOverlayWindow.BeginSelection returned false; falling back to RegionZoomSelectorWindow.");
            }
        }

        // 2. Fallback to presenter-only preview selector for PowerPoint/Camera/Video/Image or if WDA_EXCLUDEFROMCAPTURE failed
        StopZoomOverlaySelection();
        if (_activeRegionZoomWindow is not null)
        {
            _activeRegionZoomWindow.Activate();
            return;
        }

        var selector = new RegionZoomSelectorWindow(coordinator, captureCoordinator, initialRegion);
        _activeRegionZoomWindow = selector;

        selector.RegionApplied += (_, region) =>
        {
            coordinator.SetZoomRegion(region);
            ViewModel.PendingZoomRegion = null;
            ViewModel.IsSelectingZoomRegion = false;
            ViewModel.SyncZoomState();
        };

        selector.ResetZoomRequested += (_, _) =>
        {
            ViewModel.PendingZoomRegion = null;
            coordinator.ResetZoom();
            ViewModel.SyncZoomState();
        };

        selector.Closed += (_, _) =>
        {
            _activeRegionZoomWindow = null;
            ViewModel.IsSelectingZoomRegion = false;
            ViewModel.SyncZoomState();
        };

        selector.Activate();
    }

    private void OnRegionZoomCancelRequested(object? sender, EventArgs e)
    {
        if (_activeRegionZoomWindow is not null)
        {
            var win = _activeRegionZoomWindow;
            _activeRegionZoomWindow = null;
            win.Close();
        }

        // If an applied zoom exists on the current live source, transition cleanly to passive visible mode
        // instead of hiding the orange rectangle and dimmed source border.
        var coordinator = App.Current.Services.GetService<Services.IPresentationCoordinator>();
        if (coordinator is { IsRegionZoomActive: true, ActiveZoomRegion: { IsValid: true } applied } &&
            TryGetSourceScreenBounds(coordinator.CurrentPresentationSource, out int x, out int y, out int w, out int h, out IntPtr targetHwnd))
        {
            _desktopZoomOverlay ??= new Services.Presenter.DesktopRegionZoomOverlayWindow(
                isPointInPresenterWindow: IsPointInPresenterWindow,
                onPendingRegionChanged: region => DispatcherQueue.TryEnqueue(() =>
                {
                    ViewModel.PendingZoomRegion = region;
                }),
                onCancelRequested: () => DispatcherQueue.TryEnqueue(() =>
                {
                    ViewModel.CancelPendingZoomCommand.Execute(null);
                }),
                onApplyRequested: () => DispatcherQueue.TryEnqueue(() =>
                {
                    if (ViewModel.ApplyPendingZoomCommand.CanExecute(null))
                    {
                        ViewModel.ApplyPendingZoomCommand.Execute(null);
                    }
                }),
                onReassertToolbarZOrder: () => DispatcherQueue.TryEnqueue(ReassertPresenterToolbarsAboveOverlay));

            _zoomOverlayTargetHwnd = targetHwnd;
            if (_desktopZoomOverlay.ShowAppliedRegion(x, y, w, h, applied))
            {
                ViewModel.IsAppliedOverlayVisible = true;
                StartZoomOverlayTracking();
                return;
            }
        }

        StopZoomOverlaySelection();
    }

    private void StopZoomOverlaySelection()
    {
        _zoomOverlayTrackTimer?.Dispose();
        _zoomOverlayTrackTimer = null;
        _zoomOverlayTargetHwnd = IntPtr.Zero;
        ViewModel.IsAppliedOverlayVisible = false;
        _desktopZoomOverlay?.EndSelectionAndHide();
    }

    private void StartZoomOverlayTracking()
    {
        _zoomOverlayTrackTimer?.Dispose();
        _zoomOverlayTrackTimer = new Timer(_ =>
        {
            if (_isClosed || _desktopZoomOverlay is null)
            {
                return;
            }

            bool trackingActive = _desktopZoomOverlay.IsInteractive || _desktopZoomOverlay.IsPassiveVisible;
            if (!trackingActive && _zoomOverlayTargetHwnd == IntPtr.Zero)
            {
                return;
            }

            DispatcherQueue.TryEnqueue(() =>
            {
                if (_isClosed || _desktopZoomOverlay is null)
                {
                    return;
                }

                var coordinator = App.Current.Services.GetService<Services.IPresentationCoordinator>();
                // Clear stale passive overlay immediately when presentation stops or enters blackout
                if (coordinator is null || !coordinator.IsLive || coordinator.IsBlackout)
                {
                    if (coordinator is null || coordinator.Status == Models.PresentationStatus.Idle)
                    {
                        StopZoomOverlaySelection();
                    }
                    else if (_desktopZoomOverlay.IsPassiveVisible)
                    {
                        _desktopZoomOverlay.HideAppliedRegion();
                        ViewModel.IsAppliedOverlayVisible = false;
                    }
                    return;
                }

                // If interactive selection is running, keep tracking its bounds directly
                if (_desktopZoomOverlay.IsInteractive)
                {
                    if (_zoomOverlayTargetHwnd != IntPtr.Zero)
                    {
                        if (!IsWindow(_zoomOverlayTargetHwnd) || IsIconic(_zoomOverlayTargetHwnd))
                        {
                            StopZoomOverlaySelection();
                            return;
                        }
                        if (TryGetWindowScreenBounds(_zoomOverlayTargetHwnd, out int bx, out int by, out int bw, out int bh))
                        {
                            _desktopZoomOverlay.UpdateBounds(bx, by, bw, bh);
                        }
                    }
                    return;
                }

                // Passive applied mode: scope strictly to active WindowSource when it is foreground/visible
                if (coordinator.ActiveZoomRegion is not { IsValid: true } applied)
                {
                    StopZoomOverlaySelection();
                    return;
                }

                if (_zoomOverlayTargetHwnd != IntPtr.Zero)
                {
                    if (!IsWindow(_zoomOverlayTargetHwnd))
                    {
                        StopZoomOverlaySelection();
                        return;
                    }

                    // Keep passive overlay hidden when source is minimized or an unrelated app is in the foreground
                    IntPtr fg = GetForegroundWindow();
                    bool fgIsOwnProcess = IsPointInPresenterOrAppWindow(fg);
                    bool sourceIsForeground = fg == _zoomOverlayTargetHwnd || fgIsOwnProcess;

                    if (IsIconic(_zoomOverlayTargetHwnd) || !sourceIsForeground)
                    {
                        _desktopZoomOverlay.HideAppliedRegion();
                        ViewModel.IsAppliedOverlayVisible = false;
                        return;
                    }

                    if (TryGetWindowScreenBounds(_zoomOverlayTargetHwnd, out int bx, out int by, out int bw, out int bh))
                    {
                        if (!_desktopZoomOverlay.IsPassiveVisible)
                        {
                            _desktopZoomOverlay.ShowAppliedRegion(bx, by, bw, bh, applied);
                        }
                        else
                        {
                            _desktopZoomOverlay.UpdateBounds(bx, by, bw, bh);
                        }
                        ViewModel.IsAppliedOverlayVisible = true;
                    }
                }
                else if (coordinator.CurrentPresentationSource is Models.MonitorSource monSrc)
                {
                    if (!_desktopZoomOverlay.IsPassiveVisible)
                    {
                        _desktopZoomOverlay.ShowAppliedRegion(monSrc.Left, monSrc.Top, monSrc.Width, monSrc.Height, applied);
                    }
                    else
                    {
                        _desktopZoomOverlay.UpdateBounds(monSrc.Left, monSrc.Top, monSrc.Width, monSrc.Height);
                    }
                    ViewModel.IsAppliedOverlayVisible = true;
                }
            });
        }, null, 120, 120);
    }

    private bool IsPointInPresenterOrAppWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return false;
        if (hwnd == WindowHandle) return true;

        var zoomToolbar = App.Current.Services.GetService<Services.Presenter.IRegionZoomToolbarService>();
        if (zoomToolbar is { IsOpen: true } && zoomToolbar.WindowHandle == hwnd) return true;

        var drawingToolbar = App.Current.Services.GetService<Services.Presenter.IAnnotationToolbarService>();
        if (drawingToolbar is { IsOpen: true } && drawingToolbar.WindowHandle == hwnd) return true;

        var musicWindow = App.Current.Services.GetService<Services.Presenter.IMusicPlayerWindowService>();
        if (musicWindow is { IsOpen: true } && musicWindow.WindowHandle == hwnd) return true;

        return false;
    }

    private static bool TryGetSourceScreenBounds(Models.CaptureSource? source, out int x, out int y, out int w, out int h, out IntPtr targetHwnd)
    {
        x = y = w = h = 0;
        targetHwnd = IntPtr.Zero;

        if (source is Models.WindowSource winSrc)
        {
            var hwnd = (IntPtr)winSrc.WindowHandle;
            if (hwnd != IntPtr.Zero && IsWindow(hwnd) && !IsIconic(hwnd) && TryGetWindowScreenBounds(hwnd, out x, out y, out w, out h))
            {
                targetHwnd = hwnd;
                return true;
            }
            return false;
        }

        if (source is Models.MonitorSource monSrc && monSrc.Width > 0 && monSrc.Height > 0)
        {
            x = monSrc.Left;
            y = monSrc.Top;
            w = monSrc.Width;
            h = monSrc.Height;
            return true;
        }

        return false;
    }

    private static bool TryGetWindowScreenBounds(IntPtr hwnd, out int x, out int y, out int w, out int h)
    {
        x = y = w = h = 0;
        RECT rect;
        int hr = DwmGetWindowAttribute(hwnd, 9 /* DWMWA_EXTENDED_FRAME_BOUNDS */, out rect, Marshal.SizeOf<RECT>());
        if (hr != 0 || rect.Right <= rect.Left || rect.Bottom <= rect.Top)
        {
            if (!GetWindowRect(hwnd, out rect))
            {
                return false;
            }
        }

        x = rect.Left;
        y = rect.Top;
        w = rect.Right - rect.Left;
        h = rect.Bottom - rect.Top;
        return w > 0 && h > 0;
    }

    private void ReassertPresenterToolbarsAboveOverlay()
    {
        if (_isClosed)
        {
            return;
        }

        ReassertTopmost();

        var zoomToolbar = App.Current.Services.GetService<Services.Presenter.IRegionZoomToolbarService>();
        if (zoomToolbar is { IsOpen: true, IsMinimized: false })
        {
            zoomToolbar.ReassertTopmost();
        }
    }

    private bool IsPointInPresenterWindow(int screenX, int screenY)
    {
        if (WindowHandle != IntPtr.Zero && IsPointInHwnd(WindowHandle, screenX, screenY)) return true;

        var zoomToolbar = App.Current.Services.GetService<Services.Presenter.IRegionZoomToolbarService>();
        if (zoomToolbar is { IsOpen: true, IsMinimized: false } && IsPointInHwnd(zoomToolbar.WindowHandle, screenX, screenY)) return true;

        var drawingToolbar = App.Current.Services.GetService<Services.Presenter.IAnnotationToolbarService>();
        if (drawingToolbar is { IsOpen: true, IsMinimized: false } && IsPointInHwnd(drawingToolbar.WindowHandle, screenX, screenY)) return true;

        var musicWindow = App.Current.Services.GetService<Services.Presenter.IMusicPlayerWindowService>();
        if (musicWindow is { IsOpen: true, IsMinimized: false } && IsPointInHwnd(musicWindow.WindowHandle, screenX, screenY)) return true;

        return false;
    }

    private static bool IsPointInHwnd(IntPtr hwnd, int px, int py)
    {
        if (hwnd == IntPtr.Zero || !IsWindow(hwnd)) return false;
        if (GetWindowRect(hwnd, out RECT r))
        {
            return px >= r.Left && px <= r.Right && py >= r.Top && py <= r.Bottom;
        }
        return false;
    }

    private void OnWindowClosed(object sender, WindowEventArgs args)
    {
        _isClosed = true;

        _triggerWindow?.Dispose();
        _triggerWindow = null;

        CloseActiveMenu();
        StopZoomOverlaySelection();
        _desktopZoomOverlay?.Dispose();
        _desktopZoomOverlay = null;
        _activeRegionZoomWindow?.Close();
        _activeRegionZoomWindow = null;
        ViewModel.RegionZoomRequested -= OnRegionZoomRequested;
        ViewModel.RegionZoomCancelRequested -= OnRegionZoomCancelRequested;

        if (_appWindow is not null)
        {
            _appWindow.Changed -= OnAppWindowChanged;
            _appWindow.Closing -= OnAppWindowClosing;
        }

        if (WindowHandle != IntPtr.Zero && IsWindow(WindowHandle))
        {
            RemoveWindowSubclass(WindowHandle, _subclassProc, new UIntPtr(1001));
        }

        ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        ViewModel.Dispose();
    }

    private IntPtr DockSubclassProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam, UIntPtr uIdSubclass, IntPtr dwRefData)
    {
        const uint WM_NCLBUTTONDBLCLK = 0x00A3;
        const uint WM_GETMINMAXINFO = 0x0024;

        if (uMsg == WM_NCLBUTTONDBLCLK)
        {
            return IntPtr.Zero;
        }

        if (uMsg == WM_GETMINMAXINFO)
        {
            uint dpi = GetDpiForWindow(hWnd);
            if (dpi == 0) dpi = 96;
            double scale = dpi / 96.0;

            int pxW = (int)Math.Round(_currentDockWidthDip * scale);
            int pxH = (int)Math.Round(DockHeightDip * scale);

            var hMonitor = MonitorFromWindow(hWnd, MONITOR_DEFAULTTONEAREST);
            var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
            if (GetMonitorInfo(hMonitor, ref info))
            {
                int maxAllowedWidth = Math.Max(400, (info.rcWork.Right - info.rcWork.Left) - 24);
                if (pxW > maxAllowedWidth)
                {
                    pxW = maxAllowedWidth;
                }
            }

            var mmi = Marshal.PtrToStructure<MINMAXINFO>(lParam);
            mmi.ptMinTrackSize.x = pxW;
            mmi.ptMinTrackSize.y = pxH;
            mmi.ptMaxTrackSize.x = pxW;
            mmi.ptMaxTrackSize.y = pxH;
            Marshal.StructureToPtr(mmi, lParam, false);
            return IntPtr.Zero;
        }

        return DefSubclassProc(hWnd, uMsg, wParam, lParam);
    }

    #region Win32 P/Invoke

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern IntPtr GetSystemMenu(IntPtr hWnd, bool bRevert);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool DeleteMenu(IntPtr hMenu, uint uPosition, uint uFlags);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("comctl32.dll", SetLastError = true)]
    private static extern bool SetWindowSubclass(IntPtr hWnd, SubclassProc pfnSubclass, UIntPtr uIdSubclass, IntPtr dwRefData);

    [DllImport("comctl32.dll", SetLastError = true)]
    private static extern bool RemoveWindowSubclass(IntPtr hWnd, SubclassProc pfnSubclass, UIntPtr uIdSubclass);

    [DllImport("comctl32.dll")]
    private static extern IntPtr DefSubclassProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, uint dwAttribute, out RECT pvAttribute, int cbAttribute);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    private delegate IntPtr SubclassProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam, UIntPtr uIdSubclass, IntPtr dwRefData);

    private const int GWL_STYLE = -16;
    private const uint WS_MAXIMIZEBOX = 0x00010000;
    private const uint WS_THICKFRAME = 0x00040000;
    private const uint SC_MAXIMIZE = 0xF030;
    private const uint SC_SIZE = 0xF000;
    private const uint MF_BYCOMMAND = 0x00000000;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int x;
        public int y;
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

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    #endregion
}
