using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SwitchCast.Models;
using SwitchCast.Services;
using SwitchCast.ViewModels;
using SwitchCast.Views;
using Windows.Graphics;
using WinRT.Interop;

namespace SwitchCast;

/// <summary>
/// Primary desktop application shell hosting navigation and view transitions.
/// </summary>
public sealed partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly INavigationService _navigationService;
    private readonly IApplicationSettingsService _settingsService;
    private readonly IApplicationLifecycleService _lifecycleService;
    private readonly IPresentationCoordinator _presentationCoordinator;
    private AppWindow? _appWindow;

    public MainWindow()
    {
        InitializeComponent();

        _viewModel = App.Current.Services.GetRequiredService<MainViewModel>();
        _navigationService = App.Current.Services.GetRequiredService<INavigationService>();
        _settingsService = App.Current.Services.GetRequiredService<IApplicationSettingsService>();
        _lifecycleService = App.Current.Services.GetRequiredService<IApplicationLifecycleService>();
        _presentationCoordinator = App.Current.Services.GetRequiredService<IPresentationCoordinator>();

        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        _navigationService.Navigated += OnNavigationServiceNavigated;
        Closed += OnMainWindowClosed;

        _subclassProc = MainWindowSubclassProc;
        InitializeAppWindow();
        ApplyTheme(_viewModel.CurrentTheme);
    }

    public MainViewModel ViewModel => _viewModel;

    public IntPtr WindowHandle { get; private set; }

    private void InitializeAppWindow()
    {
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        WindowHandle = WindowNative.GetWindowHandle(this);
        var windowId = Win32Interop.GetWindowIdFromWindow(WindowHandle);
        _appWindow = AppWindow.GetFromWindowId(windowId);

        var activationService = App.Current.Services.GetService<IWindowActivationService>();
        activationService?.RegisterMainWindowHandle(WindowHandle);

        if (_appWindow is not null)
        {
            _appWindow.Title = _viewModel.WindowTitle;

            ApplyAppIcon();
            ApplyStartupWindowPlacement();
            _appWindow.Closing += OnAppWindowClosing;
            SetWindowSubclass(WindowHandle, _subclassProc, new UIntPtr(1002), IntPtr.Zero);

            UpdateTitleBarColors(_viewModel.CurrentTheme);

            Services.Diagnostics.SwitchCastDiagnostics.LogInfo(
                nameof(MainWindow),
                $"Initialized | HWND=0x{WindowHandle:X} | PID={Environment.ProcessId}");
        }
    }

    public const double DefaultMainWindowWidthDip = WindowPositioningHelper.DefaultMainWindowWidthDip;
    public const double DefaultMainWindowHeightDip = WindowPositioningHelper.DefaultMainWindowHeightDip;
    public const double MinMainWindowWidthDip = WindowPositioningHelper.MinMainWindowWidthDip;
    public const double MinMainWindowHeightDip = WindowPositioningHelper.MinMainWindowHeightDip;
    public const double CompactNavThresholdWidthDip = WindowPositioningHelper.CompactNavThresholdWidthDip;

    private const uint WM_DISPLAYCHANGE = 0x007E;
    private const uint WM_GETMINMAXINFO = 0x0024;
    private const uint WM_DPICHANGED = 0x02E0;
    private const uint WM_NCDESTROY = 0x0082;
    private readonly SubclassProc _subclassProc;

    private IntPtr MainWindowSubclassProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam, UIntPtr uIdSubclass, IntPtr dwRefData)
    {
        if (uMsg == WM_NCDESTROY)
        {
            RemoveWindowSubclass(hWnd, _subclassProc, uIdSubclass);
            return DefSubclassProc(hWnd, uMsg, wParam, lParam);
        }

        if (uMsg == WM_GETMINMAXINFO)
        {
            DefSubclassProc(hWnd, uMsg, wParam, lParam);

            uint dpi = GetDpiForWindow(hWnd);
            if (dpi == 0) dpi = 96;
            double scale = dpi / 96.0;

            var hMonitor = MonitorFromWindow(hWnd, MONITOR_DEFAULTTONEAREST);
            var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
            int workAreaWidth = 1920;
            int workAreaHeight = 1080;
            if (GetMonitorInfo(hMonitor, ref info))
            {
                workAreaWidth = info.rcWork.Right - info.rcWork.Left;
                workAreaHeight = info.rcWork.Bottom - info.rcWork.Top;
            }

            var (minTrackW, minTrackH) = WindowPositioningHelper.CalculateEffectiveMinTrackSize(
                MinMainWindowWidthDip,
                MinMainWindowHeightDip,
                scale,
                workAreaWidth,
                workAreaHeight);

            var mmi = Marshal.PtrToStructure<MINMAXINFO>(lParam);
            mmi.ptMinTrackSize.X = minTrackW;
            mmi.ptMinTrackSize.Y = minTrackH;
            Marshal.StructureToPtr(mmi, lParam, false);
            return IntPtr.Zero;
        }

        if (uMsg == WM_DPICHANGED)
        {
            var result = DefSubclassProc(hWnd, uMsg, wParam, lParam);
            EnsureValidPlacementAfterDpiOrDisplayChange(hWnd);
            return result;
        }

        if (uMsg == WM_DISPLAYCHANGE)
        {
            var displayService = App.Current.Services.GetService<IExternalDisplayService>();
            if (displayService is not null)
            {
                _ = displayService.HandleDisplayTopologyChangedAsync();
            }

            EnsureValidPlacementAfterDpiOrDisplayChange(hWnd);
        }

        return DefSubclassProc(hWnd, uMsg, wParam, lParam);
    }

    private void EnsureValidPlacementAfterDpiOrDisplayChange(IntPtr hWnd)
    {
        if (_appWindow is null) return;
        if (hWnd == IntPtr.Zero || !IsWindow(hWnd)) return;
        if (_appWindow.Presenter is OverlappedPresenter op && op.State == OverlappedPresenterState.Maximized)
        {
            return;
        }

        uint dpi = GetDpiForWindow(hWnd);
        if (dpi == 0) dpi = 96;
        double scale = dpi / 96.0;

        var hMonitor = MonitorFromWindow(hWnd, MONITOR_DEFAULTTONEAREST);
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (GetMonitorInfo(hMonitor, ref info))
        {
            int workAreaLeft = info.rcWork.Left;
            int workAreaTop = info.rcWork.Top;
            int workAreaWidth = info.rcWork.Right - info.rcWork.Left;
            int workAreaHeight = info.rcWork.Bottom - info.rcWork.Top;

            var currentPos = _appWindow.Position;
            var currentSize = _appWindow.Size;

            var (minTrackW, minTrackH) = WindowPositioningHelper.CalculateEffectiveMinTrackSize(
                MinMainWindowWidthDip,
                MinMainWindowHeightDip,
                scale,
                workAreaWidth,
                workAreaHeight);

            int targetW = Math.Max(currentSize.Width, minTrackW);
            int targetH = Math.Max(currentSize.Height, minTrackH);

            var (x, y, finalW, finalH) = WindowPositioningHelper.CalculateStartupBounds(
                workAreaLeft,
                workAreaTop,
                workAreaWidth,
                workAreaHeight,
                targetW,
                targetH,
                currentPos.X,
                currentPos.Y);

            if (x != currentPos.X || y != currentPos.Y || finalW != currentSize.Width || finalH != currentSize.Height)
            {
                _appWindow.MoveAndResize(new RectInt32(x, y, finalW, finalH));
            }
        }
    }

    private void ApplyAppIcon()
    {
        if (_appWindow is null)
        {
            return;
        }

        try
        {
            string primaryPath = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "SwitchCast.ico");
            if (System.IO.File.Exists(primaryPath))
            {
                _appWindow.SetIcon(primaryPath);
                return;
            }

            string fallbackPath = System.IO.Path.Combine(Directory.GetCurrentDirectory(), "Assets", "SwitchCast.ico");
            if (System.IO.File.Exists(fallbackPath))
            {
                _appWindow.SetIcon(fallbackPath);
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[MainWindow] ApplyAppIcon failed: {ex.Message}");
        }
    }

    private void ApplyStartupWindowPlacement()
    {
        if (_appWindow is null)
        {
            return;
        }

        var settings = _settingsService.CurrentSettings;
        uint dpi = GetDpiForWindow(WindowHandle);
        if (dpi == 0)
        {
            dpi = 96;
        }
        double scale = dpi / 96.0;

        // Check if user has enabled remembering position and valid saved coordinates exist
        if (settings.RememberWindowDimensions && settings.RememberWindowPosition &&
            settings.WindowPositionX.HasValue && settings.WindowPositionY.HasValue)
        {
            int savedX = settings.WindowPositionX.Value;
            int savedY = settings.WindowPositionY.Value;

            // Verify if saved coordinates intersect with an active monitor's work area
            var pt = new POINT { X = savedX, Y = savedY };
            var hSavedMonitor = MonitorFromPoint(pt, MONITOR_DEFAULTTONULL);

            if (hSavedMonitor != IntPtr.Zero)
            {
                var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
                if (GetMonitorInfo(hSavedMonitor, ref info))
                {
                    int workAreaLeft = info.rcWork.Left;
                    int workAreaTop = info.rcWork.Top;
                    int workAreaWidth = info.rcWork.Right - info.rcWork.Left;
                    int workAreaHeight = info.rcWork.Bottom - info.rcWork.Top;

                    var (w, h) = WindowPositioningHelper.CalculateSavedWindowSize(
                        settings.WindowWidth,
                        settings.WindowHeight,
                        MinMainWindowWidthDip,
                        MinMainWindowHeightDip,
                        scale,
                        workAreaWidth,
                        workAreaHeight);

                    var (clampedX, clampedY, pixelWidth, pixelHeight) = WindowPositioningHelper.CalculateStartupBounds(
                        workAreaLeft,
                        workAreaTop,
                        workAreaWidth,
                        workAreaHeight,
                        w,
                        h,
                        savedX,
                        savedY);

                    _appWindow.MoveAndResize(new RectInt32(clampedX, clampedY, pixelWidth, pixelHeight));
                    return;
                }
            }
        }

        // Default startup size (or fallback): Centered within active monitor work area
        var hMonitor = MonitorFromWindow(WindowHandle, MONITOR_DEFAULTTOPRIMARY);
        var monitorInfo = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };

        if (GetMonitorInfo(hMonitor, ref monitorInfo))
        {
            int workAreaLeft = monitorInfo.rcWork.Left;
            int workAreaTop = monitorInfo.rcWork.Top;
            int workAreaWidth = monitorInfo.rcWork.Right - monitorInfo.rcWork.Left;
            int workAreaHeight = monitorInfo.rcWork.Bottom - monitorInfo.rcWork.Top;

            int w, h;
            if (settings.RememberWindowDimensions)
            {
                (w, h) = WindowPositioningHelper.CalculateSavedWindowSize(
                    settings.WindowWidth,
                    settings.WindowHeight,
                    MinMainWindowWidthDip,
                    MinMainWindowHeightDip,
                    scale,
                    workAreaWidth,
                    workAreaHeight);
            }
            else
            {
                (w, h) = WindowPositioningHelper.CalculateDefaultWindowSize(
                    DefaultMainWindowWidthDip,
                    DefaultMainWindowHeightDip,
                    MinMainWindowWidthDip,
                    MinMainWindowHeightDip,
                    scale,
                    workAreaWidth,
                    workAreaHeight);
            }

            var (centerX, centerY, pixelWidth, pixelHeight) = WindowPositioningHelper.CalculateStartupBounds(
                workAreaLeft,
                workAreaTop,
                workAreaWidth,
                workAreaHeight,
                w,
                h);

            _appWindow.MoveAndResize(new RectInt32(centerX, centerY, pixelWidth, pixelHeight));
        }
        else
        {
            var (w, h) = WindowPositioningHelper.CalculateDefaultWindowSize(
                DefaultMainWindowWidthDip,
                DefaultMainWindowHeightDip,
                MinMainWindowWidthDip,
                MinMainWindowHeightDip,
                scale,
                1920,
                1080);
            _appWindow.Resize(new Windows.Graphics.SizeInt32(w, h));
        }
    }

    private double _lastWidthDip;

    private void OnRootGridSizeChanged(object sender, SizeChangedEventArgs e)
    {
        double newWidth = e.NewSize.Width;
        if (newWidth <= 0)
        {
            return;
        }

        bool wasCompact = _lastWidthDip > 0 && _lastWidthDip < CompactNavThresholdWidthDip;
        bool isCompact = newWidth < CompactNavThresholdWidthDip;

        if (_lastWidthDip == 0 || wasCompact != isCompact)
        {
            NavView.IsPaneOpen = !isCompact;
        }

        _lastWidthDip = newWidth;
    }

    private void OnNavViewLoaded(object sender, RoutedEventArgs e)
    {
        _navigationService.Initialize(ContentFrame);
        _navigationService.NavigateTo<DashboardPage>();
        NavView.SelectedItem = NavView.MenuItems[0];
    }

    private void OnNavViewSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.IsSettingsSelected)
        {
            _navigationService.NavigateTo<SettingsPage>();
            return;
        }

        if (args.SelectedItemContainer is NavigationViewItem selectedItem)
        {
            var tag = selectedItem.Tag?.ToString();
            switch (tag)
            {
                case "Dashboard":
                    _navigationService.NavigateTo<DashboardPage>();
                    break;
                case "Sources":
                    _navigationService.NavigateTo<SourcesPage>();
                    break;
                case "SlideControl":
                    _navigationService.NavigateTo<PowerPointSlideControlPage>();
                    break;
                case "MusicLibrary":
                    _navigationService.NavigateTo<MusicLibraryPage>();
                    break;
            }
        }
    }

    private async void OnNavViewItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        if (args.InvokedItemContainer is NavigationViewItem item && item.Tag?.ToString() == "BuyCoffee")
        {
            await _viewModel.OpenCoffeeLinkCommand.ExecuteAsync(null);
        }
    }

    private void OnNavigationServiceNavigated(object? sender, Type pageType)
    {
        if (pageType == typeof(SettingsPage))
        {
            NavView.SelectedItem = NavView.SettingsItem;
        }
        else if (pageType == typeof(DashboardPage))
        {
            NavView.SelectedItem = NavView.MenuItems[0];
        }
        else if (pageType == typeof(SourcesPage))
        {
            NavView.SelectedItem = NavView.MenuItems[1];
        }
        else if (pageType == typeof(PowerPointSlideControlPage))
        {
            NavView.SelectedItem = NavView.MenuItems[2];
        }
        else if (pageType == typeof(MusicLibraryPage))
        {
            NavView.SelectedItem = NavView.MenuItems[3];
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.CurrentTheme))
        {
            ApplyTheme(_viewModel.CurrentTheme);
        }
        else if (e.PropertyName == nameof(MainViewModel.WindowTitle) && _appWindow is not null)
        {
            _appWindow.Title = _viewModel.WindowTitle;
        }
    }

    private void ApplyTheme(ApplicationThemeOption theme)
    {
        RootGrid.RequestedTheme = theme switch
        {
            ApplicationThemeOption.Light => ElementTheme.Light,
            ApplicationThemeOption.Dark => ElementTheme.Dark,
            _ => ElementTheme.Default
        };

        UpdateTitleBarColors(theme);
    }

    private void UpdateTitleBarColors(ApplicationThemeOption theme)
    {
        if (_appWindow is null || !AppWindowTitleBar.IsCustomizationSupported())
        {
            return;
        }

        var titleBar = _appWindow.TitleBar;
        var isDark = theme == ApplicationThemeOption.Dark ||
                     (theme == ApplicationThemeOption.System && Application.Current.RequestedTheme == ApplicationTheme.Dark);

        titleBar.ButtonBackgroundColor = Colors.Transparent;
        titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;

        if (isDark)
        {
            titleBar.ButtonForegroundColor = Windows.UI.Color.FromArgb(255, 240, 240, 240);
            titleBar.ButtonHoverBackgroundColor = Windows.UI.Color.FromArgb(35, 255, 255, 255);
            titleBar.ButtonHoverForegroundColor = Colors.White;
            titleBar.ButtonPressedBackgroundColor = Windows.UI.Color.FromArgb(55, 255, 255, 255);
            titleBar.ButtonPressedForegroundColor = Colors.White;
            titleBar.ButtonInactiveForegroundColor = Windows.UI.Color.FromArgb(255, 128, 128, 128);
        }
        else
        {
            titleBar.ButtonForegroundColor = Windows.UI.Color.FromArgb(255, 30, 30, 30);
            titleBar.ButtonHoverBackgroundColor = Windows.UI.Color.FromArgb(25, 0, 0, 0);
            titleBar.ButtonHoverForegroundColor = Colors.Black;
            titleBar.ButtonPressedBackgroundColor = Windows.UI.Color.FromArgb(45, 0, 0, 0);
            titleBar.ButtonPressedForegroundColor = Colors.Black;
            titleBar.ButtonInactiveForegroundColor = Windows.UI.Color.FromArgb(255, 160, 160, 160);
        }
    }

    private async void OnAppWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        Services.Diagnostics.SwitchCastDiagnostics.LogInfo(
            nameof(MainWindow),
            $"Closing event received | HWND=0x{WindowHandle:X} | PID={Environment.ProcessId} | ShutdownApproved={_lifecycleService.IsShutdownApproved} | IsShuttingDown={_lifecycleService.IsShuttingDown} | PresentationStatus={_presentationCoordinator.Status}");

        if (_lifecycleService.IsShutdownApproved)
        {
            // Shutdown has already been confirmed and authorized; allow closure to complete.
            return;
        }

        // Synchronously intercept and cancel window destruction to prompt the user.
        args.Cancel = true;

        if (_lifecycleService.IsExitConfirmationOpen)
        {
            // Prevent duplicate dialog prompts if user rapidly clicks X or presses Alt+F4.
            return;
        }

        _lifecycleService.IsExitConfirmationOpen = true;

        try
        {
            if (Content?.XamlRoot is null)
            {
                // Fallback if visual root is not accessible
                _lifecycleService.ApproveShutdown();
                await _lifecycleService.ExecuteShutdownAsync();
                Close();
                return;
            }

            bool isPresenting = _presentationCoordinator.IsLive ||
                                _presentationCoordinator.IsPaused ||
                                _presentationCoordinator.IsBlackout;

            var dialog = new ContentDialog
            {
                Title = "Exit SwitchCast?",
                Content = isPresenting
                    ? "Your live presentation will stop, and all SwitchCast windows will close. Are you sure you want to exit?"
                    : "Are you sure you want to exit SwitchCast?",
                PrimaryButtonText = "Exit SwitchCast",
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = Content.XamlRoot
            };

            var result = await dialog.ShowAsync();

            if (result == ContentDialogResult.Primary)
            {
                _lifecycleService.ApproveShutdown();

                if (_appWindow is not null)
                {
                    uint dpi = GetDpiForWindow(WindowHandle);
                    if (dpi == 0)
                    {
                        dpi = 96;
                    }
                    double scale = dpi / 96.0;

                    var size = _appWindow.Size;
                    var pos = _appWindow.Position;

                    double widthDip = size.Width / scale;
                    double heightDip = size.Height / scale;

                    await _settingsService.SetWindowPlacementAsync(
                        widthDip,
                        heightDip,
                        pos.X,
                        pos.Y);
                }

                await _lifecycleService.ExecuteShutdownAsync();

                // Close MainWindow through the authorized exit path
                Close();
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[MainWindow] Exit confirmation dialog error: {ex.Message}");
        }
        finally
        {
            _lifecycleService.IsExitConfirmationOpen = false;
        }
    }

    private void OnMainWindowClosed(object sender, WindowEventArgs args)
    {
        Services.Diagnostics.SwitchCastDiagnostics.LogInfo(
            nameof(MainWindow),
            $"Closed event received | HWND=0x{WindowHandle:X} | PID={Environment.ProcessId} | ShutdownApproved={_lifecycleService.IsShutdownApproved}");

        if (WindowHandle != IntPtr.Zero)
        {
            if (IsWindow(WindowHandle))
            {
                RemoveWindowSubclass(WindowHandle, _subclassProc, new UIntPtr(1002));
            }
            WindowHandle = IntPtr.Zero;
        }
    }

    #region Win32 P/Invoke

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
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

    [StructLayout(LayoutKind.Sequential)]
    private struct MINMAXINFO
    {
        public POINT ptReserved;
        public POINT ptMaxSize;
        public POINT ptMaxPosition;
        public POINT ptMinTrackSize;
        public POINT ptMaxTrackSize;
    }

    private const uint MONITOR_DEFAULTTONULL = 0;
    private const uint MONITOR_DEFAULTTOPRIMARY = 1;
    private const uint MONITOR_DEFAULTTONEAREST = 2;

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    private delegate IntPtr SubclassProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam, UIntPtr uIdSubclass, IntPtr dwRefData);

    [DllImport("comctl32.dll", SetLastError = true)]
    private static extern bool SetWindowSubclass(IntPtr hWnd, SubclassProc pfnSubclass, UIntPtr uIdSubclass, IntPtr dwRefData);

    [DllImport("comctl32.dll", SetLastError = true)]
    private static extern bool RemoveWindowSubclass(IntPtr hWnd, SubclassProc pfnSubclass, UIntPtr uIdSubclass);

    [DllImport("comctl32.dll", SetLastError = true)]
    private static extern IntPtr DefSubclassProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);

    #endregion
}
