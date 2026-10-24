using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using SwitchCast.Models.Music;
using SwitchCast.ViewModels;
using Windows.Graphics;
using WinRT.Interop;

namespace SwitchCast.Views;

/// <summary>
/// Independent resizable floating WinUI 3 tool window hosting the background Music &amp; Playlists controller.
/// Positioned by default in the lower-right corner of the presenter monitor.
/// </summary>
public sealed partial class MusicPlayerWindow : Window
{
    private static PointInt32? _lastSessionPosition;
    private static SizeInt32? _lastSessionSize;
    private static bool _isPlaylistExpanded = false;

    private AppWindow? _appWindow;
    private InputNonClientPointerSource? _nonClientPointerSource;
    private readonly SUBCLASSPROC _subclassProc;
    private bool _isClosed;
    private bool _isMinimized;

    public MusicPlayerWindowViewModel ViewModel { get; }
    public IntPtr WindowHandle { get; private set; }
    public bool IsMinimized => _isMinimized;

    public event EventHandler? Minimized;
    public event EventHandler? Restored;

    public MusicPlayerWindow()
    {
        ViewModel = App.Current.Services.GetRequiredService<MusicPlayerWindowViewModel>();
        InitializeComponent();
        Bindings.Update();

        _subclassProc = WindowSubclassProc;

        Closed += OnWindowClosed;

        InitializeAppWindow();
    }

    private void InitializeAppWindow()
    {
        WindowHandle = WindowNative.GetWindowHandle(this);
        var windowId = Win32Interop.GetWindowIdFromWindow(WindowHandle);
        _appWindow = AppWindow.GetFromWindowId(windowId);

        if (_appWindow is not null)
        {
            _appWindow.Title = "SwitchCast Music & Playlists";

            if (_appWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.IsAlwaysOnTop = true;
                presenter.IsResizable = true;
                presenter.IsMinimizable = true;
                presenter.IsMaximizable = false;
                presenter.SetBorderAndTitleBar(hasBorder: false, hasTitleBar: false);
            }

            var style = GetWindowLongPtr(WindowHandle, GWL_STYLE);
            // Allow WS_THICKFRAME so native window resizing works smoothly
            SetWindowLongPtr(WindowHandle, GWL_STYLE, (IntPtr)((style.ToInt64() & ~WS_MAXIMIZEBOX) | WS_THICKFRAME));

            var hMenu = GetSystemMenu(WindowHandle, false);
            if (hMenu != IntPtr.Zero)
            {
                DeleteMenu(hMenu, SC_MAXIMIZE, MF_BYCOMMAND);
            }

            SetWindowSubclass(WindowHandle, _subclassProc, new UIntPtr(1006), IntPtr.Zero);
            _appWindow.Changed += OnAppWindowChanged;

            PlaylistContainerGrid.Visibility = _isPlaylistExpanded ? Visibility.Visible : Visibility.Collapsed;

            ApplyWindowSizingAndPosition();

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

    public void Minimize()
    {
        if (_appWindow?.Presenter is OverlappedPresenter presenter)
        {
            presenter.Minimize();
        }
        else if (WindowHandle != IntPtr.Zero && IsWindow(WindowHandle))
        {
            ShowWindow(WindowHandle, SW_MINIMIZE);
        }
    }

    public void Restore()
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

    private void OnCardLoaded(object sender, RoutedEventArgs e)
    {
        UpdateNonClientRegions();
    }

    private void OnCardSizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateNonClientRegions();

        // Auto-show/hide playlist if user resizes window vertically
        if (e.NewSize.Height >= 260 && PlaylistContainerGrid.Visibility != Visibility.Visible)
        {
            PlaylistContainerGrid.Visibility = Visibility.Visible;
            _isPlaylistExpanded = true;
        }
    }

    private void UpdateNonClientRegions()
    {
        if (_isClosed || WindowHandle == IntPtr.Zero || !IsWindow(WindowHandle) || _nonClientPointerSource is null)
        {
            return;
        }

        try
        {
            var dpi = GetDpiForWindow(WindowHandle);
            if (dpi == 0) dpi = 96;
            double scale = dpi / 96.0;

            var windowSize = _appWindow?.Size ?? new SizeInt32(0, 0);
            if (windowSize.Width <= 0 || windowSize.Height <= 0) return;

            // Set top header drag title area as caption drag region
            var transform = HeaderDragArea.TransformToVisual(null);
            var headerBounds = transform.TransformBounds(new Windows.Foundation.Rect(0, 0, HeaderDragArea.ActualWidth, HeaderDragArea.ActualHeight));

            var headerRect = new RectInt32(
                (int)Math.Round(headerBounds.X * scale),
                (int)Math.Round(headerBounds.Y * scale),
                (int)Math.Round(headerBounds.Width * scale),
                (int)Math.Round(headerBounds.Height * scale));

            _nonClientPointerSource.SetRegionRects(NonClientRegionKind.Caption, new[] { headerRect });
        }
        catch
        {
        }
    }

    private void ApplyWindowSizingAndPosition()
    {
        if (_appWindow is null || WindowHandle == IntPtr.Zero) return;

        uint dpi = GetDpiForWindow(WindowHandle);
        if (dpi == 0) dpi = 96;
        double scale = dpi / 96.0;

        // Default dimensions: Compact mini-player ~340x190 DIPs, or ~340x310 when playlist expanded
        double defaultWidthDip = 340.0;
        double defaultHeightDip = _isPlaylistExpanded ? 310.0 : 190.0;

        int pixelWidth = _lastSessionSize?.Width ?? (int)Math.Round(defaultWidthDip * scale);
        int pixelHeight = _lastSessionSize?.Height ?? (int)Math.Round(defaultHeightDip * scale);

        _appWindow.Resize(new SizeInt32(pixelWidth, pixelHeight));

        var hMonitor = MonitorFromWindow(WindowHandle, MONITOR_DEFAULTTONEAREST);
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };

        if (_lastSessionPosition.HasValue && GetMonitorInfo(hMonitor, ref info))
        {
            int lastX = _lastSessionPosition.Value.X;
            int lastY = _lastSessionPosition.Value.Y;
            if (lastX >= info.rcWork.Left && lastX + pixelWidth <= info.rcWork.Right &&
                lastY >= info.rcWork.Top && lastY + pixelHeight <= info.rcWork.Bottom)
            {
                _appWindow.Move(new PointInt32(lastX, lastY));
                return;
            }
        }

        // Default position: LOWER-RIGHT corner of presenter monitor work area with 20px padding
        if (GetMonitorInfo(hMonitor, ref info))
        {
            int workWidth = info.rcWork.Right - info.rcWork.Left;
            int workHeight = info.rcWork.Bottom - info.rcWork.Top;
            int targetX = info.rcWork.Left + workWidth - pixelWidth - (int)Math.Round(20.0 * scale);
            int targetY = info.rcWork.Top + workHeight - pixelHeight - (int)Math.Round(20.0 * scale);
            _appWindow.Move(new PointInt32(targetX, targetY));
        }
    }

    private void OnTogglePlaylistVisibilityClicked(object sender, RoutedEventArgs e)
    {
        _isPlaylistExpanded = !_isPlaylistExpanded;
        PlaylistContainerGrid.Visibility = _isPlaylistExpanded ? Visibility.Visible : Visibility.Collapsed;

        if (_appWindow is not null)
        {
            uint dpi = GetDpiForWindow(WindowHandle);
            if (dpi == 0) dpi = 96;
            double scale = dpi / 96.0;

            int targetHeight = _isPlaylistExpanded ? (int)Math.Round(310.0 * scale) : (int)Math.Round(190.0 * scale);
            _appWindow.Resize(new SizeInt32(_appWindow.Size.Width, targetHeight));
        }
    }

    private void OnAppWindowChanged(AppWindow sender, AppWindowChangedEventArgs args)
    {
        if (_isClosed || WindowHandle == IntPtr.Zero || !IsWindow(WindowHandle)) return;

        if (args.DidPositionChange && _appWindow is not null)
        {
            _lastSessionPosition = _appWindow.Position;
        }

        if (args.DidSizeChange && _appWindow is not null)
        {
            _lastSessionSize = _appWindow.Size;
        }

        if (args.DidPresenterChange || args.DidSizeChange)
        {
            if (sender.Presenter is OverlappedPresenter presenter)
            {
                if (presenter.State == OverlappedPresenterState.Maximized)
                {
                    presenter.Restore();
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

    private void OnSliderPointerCaptureLost(object sender, PointerRoutedEventArgs e)
    {
        if (sender is Slider slider)
        {
            ViewModel.CompleteScrubbing(slider.Value);
        }
    }

    private void OnTrackItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is MusicTrack track)
        {
            _ = ViewModel.PlayTrack(track);
        }
    }

    private void OnWindowClosed(object sender, WindowEventArgs args)
    {
        _isClosed = true;
        if (_appWindow is not null)
        {
            _lastSessionPosition = _appWindow.Position;
            _lastSessionSize = _appWindow.Size;
            _appWindow.Changed -= OnAppWindowChanged;
        }

        if (WindowHandle != IntPtr.Zero && IsWindow(WindowHandle))
        {
            RemoveWindowSubclass(WindowHandle, _subclassProc, new UIntPtr(1006));
        }

        ViewModel.Dispose();
    }

    private IntPtr WindowSubclassProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam, UIntPtr uIdSubclass, IntPtr dwRefData)
    {
        const uint WM_NCLBUTTONDBLCLK = 0x00A3;
        const uint WM_GETMINMAXINFO = 0x0024;

        if (uMsg == WM_NCLBUTTONDBLCLK)
        {
            return IntPtr.Zero; // Prevent maximize on double click
        }

        if (uMsg == WM_GETMINMAXINFO)
        {
            uint dpi = GetDpiForWindow(hWnd);
            if (dpi == 0) dpi = 96;
            double scale = dpi / 96.0;

            var mmi = Marshal.PtrToStructure<MINMAXINFO>(lParam);
            // Minimum dimensions: 320 DIPs wide x 175 DIPs high (mini-player)
            mmi.ptMinTrackSize.x = (int)Math.Round(320.0 * scale);
            mmi.ptMinTrackSize.y = (int)Math.Round(175.0 * scale);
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
    private static extern bool SetWindowSubclass(IntPtr hWnd, SUBCLASSPROC pfnSubclass, UIntPtr uIdSubclass, IntPtr dwRefData);

    [DllImport("comctl32.dll", SetLastError = true)]
    private static extern bool RemoveWindowSubclass(IntPtr hWnd, SUBCLASSPROC pfnSubclass, UIntPtr uIdSubclass);

    [DllImport("comctl32.dll")]
    private static extern IntPtr DefSubclassProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);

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

    private delegate IntPtr SUBCLASSPROC(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam, UIntPtr uIdSubclass, IntPtr dwRefData);

    private const int GWL_STYLE = -16;
    private const uint WS_MAXIMIZEBOX = 0x00010000;
    private const uint WS_THICKFRAME = 0x00040000;
    private const uint SC_MAXIMIZE = 0xF030;
    private const uint MF_BYCOMMAND = 0x00000000;

    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_SHOWWINDOW = 0x0040;
    private const uint MONITOR_DEFAULTTONEAREST = 2;
    private const int SW_MINIMIZE = 6;
    private const int SW_RESTORE = 9;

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
