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
/// Independent fixed-size compact floating WinUI 3 tool window hosting the background Music &amp; Playlists controller.
/// Positioned by default in the lower-right corner of the presenter monitor work area.
/// Supports minimizing to a floating circular badge without interrupting playback.
/// </summary>
public sealed partial class MusicPlayerWindow : Window
{
    private const double FixedPlayerWidthDip = 320.0;
    private const double NowPlayingHeightDip = 190.0;
    private const double PlaylistViewHeightDip = 265.0;
    private const double BadgeSizeDip = 44.0;

    private static PointInt32? _lastSessionPosition;

    private AppWindow? _appWindow;
    private InputNonClientPointerSource? _nonClientPointerSource;
    private readonly SUBCLASSPROC _subclassProc;
    private bool _isClosed;
    private bool _isBadgeMode;
    private Windows.Foundation.Point _badgePressPos;
    private bool _badgeWasDragged;

    public MusicPlayerWindowViewModel ViewModel { get; }
    public IntPtr WindowHandle { get; private set; }
    public bool IsMinimized => _isBadgeMode;

    public event EventHandler? Minimized;
    public event EventHandler? Restored;

    public MusicPlayerWindow()
    {
        ViewModel = App.Current.Services.GetRequiredService<MusicPlayerWindowViewModel>();
        ViewModel.PropertyChanged += OnViewModelPropertyChanged;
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
                presenter.IsResizable = false;
                presenter.IsMinimizable = true;
                presenter.IsMaximizable = false;
                presenter.SetBorderAndTitleBar(hasBorder: false, hasTitleBar: false);
            }

            var style = GetWindowLongPtr(WindowHandle, GWL_STYLE);
            // Remove WS_THICKFRAME and WS_MAXIMIZEBOX to completely lock resizing
            SetWindowLongPtr(WindowHandle, GWL_STYLE, (IntPtr)(style.ToInt64() & ~WS_MAXIMIZEBOX & ~WS_THICKFRAME));

            var hMenu = GetSystemMenu(WindowHandle, false);
            if (hMenu != IntPtr.Zero)
            {
                DeleteMenu(hMenu, SC_MAXIMIZE, MF_BYCOMMAND);
                DeleteMenu(hMenu, SC_SIZE, MF_BYCOMMAND);
            }

            SetWindowSubclass(WindowHandle, _subclassProc, new UIntPtr(1006), IntPtr.Zero);
            _appWindow.Changed += OnAppWindowChanged;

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
        if (_isBadgeMode || _isClosed || WindowHandle == IntPtr.Zero) return;

        _isBadgeMode = true;

        PlayerCardBorder.Visibility = Visibility.Collapsed;
        BadgeBorder.Visibility = Visibility.Visible;

        uint dpi = GetDpiForWindow(WindowHandle);
        if (dpi == 0) dpi = 96;
        double scale = dpi / 96.0;

        int badgePx = (int)Math.Round(BadgeSizeDip * scale);
        _appWindow?.Resize(new SizeInt32(badgePx, badgePx));

        try
        {
            _nonClientPointerSource?.SetRegionRects(NonClientRegionKind.Caption, Array.Empty<RectInt32>());
        }
        catch
        {
        }

        Minimized?.Invoke(this, EventArgs.Empty);
    }

    public void Restore()
    {
        if (!_isBadgeMode || _isClosed || WindowHandle == IntPtr.Zero) return;

        _isBadgeMode = false;

        BadgeBorder.Visibility = Visibility.Collapsed;
        PlayerCardBorder.Visibility = Visibility.Visible;

        uint dpi = GetDpiForWindow(WindowHandle);
        if (dpi == 0) dpi = 96;
        double scale = dpi / 96.0;

        double targetHeightDip = ViewModel.IsPlaylistView ? PlaylistViewHeightDip : NowPlayingHeightDip;
        int widthPx = (int)Math.Round(FixedPlayerWidthDip * scale);
        int heightPx = (int)Math.Round(targetHeightDip * scale);
        _appWindow?.Resize(new SizeInt32(widthPx, heightPx));

        EnsureWindowInWorkArea(widthPx, heightPx);
        UpdateNonClientRegions();

        Restored?.Invoke(this, EventArgs.Empty);
        SetWindowPos(WindowHandle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW);
        Activate();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MusicPlayerWindowViewModel.IsPlaylistView))
        {
            DispatcherQueue.TryEnqueue(ApplyViewModeSizing);
        }
    }

    private void ApplyViewModeSizing()
    {
        if (_isClosed || _isBadgeMode || WindowHandle == IntPtr.Zero || _appWindow is null) return;

        uint dpi = GetDpiForWindow(WindowHandle);
        if (dpi == 0) dpi = 96;
        double scale = dpi / 96.0;

        double targetHeightDip = ViewModel.IsPlaylistView ? PlaylistViewHeightDip : NowPlayingHeightDip;
        int widthPx = (int)Math.Round(FixedPlayerWidthDip * scale);
        int heightPx = (int)Math.Round(targetHeightDip * scale);

        _appWindow.Resize(new SizeInt32(widthPx, heightPx));
        EnsureWindowInWorkArea(widthPx, heightPx);
        UpdateNonClientRegions();
    }

    private void OnMinimizeClicked(object sender, RoutedEventArgs e)
    {
        Minimize();
    }

    private void OnCardLoaded(object sender, RoutedEventArgs e)
    {
        UpdateNonClientRegions();
    }

    private void OnCardSizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateNonClientRegions();
    }

    private void UpdateNonClientRegions()
    {
        if (_isClosed || _isBadgeMode || WindowHandle == IntPtr.Zero || !IsWindow(WindowHandle) || _nonClientPointerSource is null)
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

        double targetHeightDip = ViewModel.IsPlaylistView ? PlaylistViewHeightDip : NowPlayingHeightDip;
        int pixelWidth = (int)Math.Round(FixedPlayerWidthDip * scale);
        int pixelHeight = (int)Math.Round(targetHeightDip * scale);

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

    private void EnsureWindowInWorkArea(int widthPx, int heightPx)
    {
        if (_appWindow is null || WindowHandle == IntPtr.Zero) return;

        var hMonitor = MonitorFromWindow(WindowHandle, MONITOR_DEFAULTTONEAREST);
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };

        if (GetMonitorInfo(hMonitor, ref info))
        {
            var pos = _appWindow.Position;
            int x = pos.X;
            int y = pos.Y;

            if (x + widthPx > info.rcWork.Right) x = info.rcWork.Right - widthPx;
            if (y + heightPx > info.rcWork.Bottom) y = info.rcWork.Bottom - heightPx;
            if (x < info.rcWork.Left) x = info.rcWork.Left;
            if (y < info.rcWork.Top) y = info.rcWork.Top;

            if (x != pos.X || y != pos.Y)
            {
                _appWindow.Move(new PointInt32(x, y));
            }
        }
    }

    private void OnAppWindowChanged(AppWindow sender, AppWindowChangedEventArgs args)
    {
        if (_isClosed || WindowHandle == IntPtr.Zero || !IsWindow(WindowHandle)) return;

        if (args.DidPositionChange && _appWindow is not null && !_isBadgeMode)
        {
            _lastSessionPosition = _appWindow.Position;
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

    private void OnSliderPointerCaptureLost(object sender, PointerRoutedEventArgs e)
    {
        if (sender is Slider slider)
        {
            ViewModel.CompleteScrubbing(slider.Value);
        }
    }

    private void OnTrackClicked(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is MusicTrack track)
        {
            _ = ViewModel.PlayTrack(track);
        }
    }

    private void OnDeletePlaylistClicked(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is MusicPlaylist playlist)
        {
            _ = ViewModel.DeletePlaylist(playlist);
        }
    }

    private void OnBadgePointerEntered(object sender, PointerRoutedEventArgs e)
    {
        BadgeBorder.Opacity = 1.0;
    }

    private void OnBadgePointerExited(object sender, PointerRoutedEventArgs e)
    {
        BadgeBorder.Opacity = 0.5;
    }

    private void OnBadgePointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (sender is UIElement el)
        {
            el.CapturePointer(e.Pointer);
            _badgePressPos = e.GetCurrentPoint(null).Position;
            _badgeWasDragged = false;
        }
    }

    private void OnBadgePointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (sender is UIElement el && el.PointerCaptures?.Count > 0)
        {
            var currentPos = e.GetCurrentPoint(null).Position;
            double dx = currentPos.X - _badgePressPos.X;
            double dy = currentPos.Y - _badgePressPos.Y;
            if ((dx * dx + dy * dy) > 16.0)
            {
                _badgeWasDragged = true;
                el.ReleasePointerCapture(e.Pointer);

                ReleaseCapture();
                SendMessage(WindowHandle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
            }
        }
    }

    private void OnBadgePointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (sender is UIElement el)
        {
            el.ReleasePointerCapture(e.Pointer);
            if (!_badgeWasDragged)
            {
                Restore();
            }
        }
    }

    private void OnWindowClosed(object sender, WindowEventArgs args)
    {
        _isClosed = true;
        ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        if (_appWindow is not null)
        {
            if (!_isBadgeMode)
            {
                _lastSessionPosition = _appWindow.Position;
            }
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

            double targetWidth = _isBadgeMode ? BadgeSizeDip : FixedPlayerWidthDip;
            double targetHeight = _isBadgeMode ? BadgeSizeDip : (ViewModel.IsPlaylistView ? PlaylistViewHeightDip : NowPlayingHeightDip);

            int pxW = (int)Math.Round(targetWidth * scale);
            int pxH = (int)Math.Round(targetHeight * scale);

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
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

    private delegate IntPtr SUBCLASSPROC(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam, UIntPtr uIdSubclass, IntPtr dwRefData);

    private const int GWL_STYLE = -16;
    private const uint WS_MAXIMIZEBOX = 0x00010000;
    private const uint WS_THICKFRAME = 0x00040000;
    private const uint SC_MAXIMIZE = 0xF030;
    private const uint SC_SIZE = 0xF000;
    private const uint MF_BYCOMMAND = 0x00000000;

    private const uint WM_NCLBUTTONDOWN = 0x00A1;
    private const int HTCAPTION = 0x2;

    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_SHOWWINDOW = 0x0040;
    private const uint MONITOR_DEFAULTTONEAREST = 2;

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
