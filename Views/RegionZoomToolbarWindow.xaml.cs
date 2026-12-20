using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using SwitchCast.Services.Diagnostics;
using SwitchCast.ViewModels;
using Windows.Graphics;
using WinRT.Interop;

namespace SwitchCast.Views;

/// <summary>
/// Independent vertical floating WinUI 3 tool window hosting the Region Zoom toolbar.
/// Mirrors AnnotationToolbarWindow, positioned vertically centered at the RIGHT edge of the presenter monitor.
/// </summary>
public sealed partial class RegionZoomToolbarWindow : Window
{
    private const double ToolbarWidthDip = 46.0;
    private const double ToolbarHeightDip = 356.0;
    private const uint WDA_EXCLUDEFROMCAPTURE = 0x00000011;
    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_SHOWWINDOW = 0x0040;
    private const int SW_MINIMIZE = 6;
    private const int SW_RESTORE = 9;
    private const int GWL_STYLE = -16;
    private const long WS_MAXIMIZEBOX = 0x00010000L;
    private const long WS_THICKFRAME = 0x00040000L;
    private const uint SC_MAXIMIZE = 0xF030;
    private const uint SC_SIZE = 0xF000;
    private const uint MF_BYCOMMAND = 0x00000000;
    private const uint MONITOR_DEFAULTTONEAREST = 2;

    private static PointInt32? _lastSessionPosition;

    private AppWindow? _appWindow;
    private InputNonClientPointerSource? _nonClientPointerSource;
    private bool _isClosed;
    private bool _isMinimized;

    public RegionZoomToolbarWindow(PresenterDockViewModel viewModel)
    {
        ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        InitializeComponent();
        Bindings.Update();

        Closed += OnWindowClosed;
        InitializeAppWindow();
    }

    public PresenterDockViewModel ViewModel { get; }
    public IntPtr WindowHandle { get; private set; }
    public bool IsMinimized => _isMinimized;

    public event EventHandler? Minimized;
    public event EventHandler? Restored;

    private void InitializeAppWindow()
    {
        WindowHandle = WindowNative.GetWindowHandle(this);
        // NOTE: Toolbar itself is excluded from capture via WDA_EXCLUDEFROMCAPTURE (safe for Display capture),
        // which is why it does not appear in desktop screenshots while AnnotationToolbarWindow/MusicPlayerWindow do.
        bool affinityOk = SetWindowDisplayAffinity(WindowHandle, WDA_EXCLUDEFROMCAPTURE);
        if (GetWindowDisplayAffinity(WindowHandle, out uint actualAffinity))
        {
            SwitchCastDiagnostics.LogInfo(
                nameof(RegionZoomToolbarWindow),
                $"SetWindowDisplayAffinity ok={affinityOk} | ActualAffinity=0x{actualAffinity:X2}");
        }
        else if (!affinityOk)
        {
            SwitchCastDiagnostics.LogWarning(nameof(RegionZoomToolbarWindow), "SetWindowDisplayAffinity(WDA_EXCLUDEFROMCAPTURE) returned false.");
        }

        var windowId = Win32Interop.GetWindowIdFromWindow(WindowHandle);
        _appWindow = AppWindow.GetFromWindowId(windowId);

        if (_appWindow is not null)
        {
            _appWindow.Title = "SwitchCast Region Zoom Tools";

            if (_appWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.IsAlwaysOnTop = true;
                presenter.IsResizable = false;
                presenter.IsMinimizable = true;
                presenter.IsMaximizable = false;
                presenter.SetBorderAndTitleBar(hasBorder: false, hasTitleBar: false);
            }

            var style = GetWindowLongPtr(WindowHandle, GWL_STYLE);
            SetWindowLongPtr(WindowHandle, GWL_STYLE, (IntPtr)(style.ToInt64() & ~WS_MAXIMIZEBOX & ~WS_THICKFRAME));

            var hMenu = GetSystemMenu(WindowHandle, false);
            if (hMenu != IntPtr.Zero)
            {
                DeleteMenu(hMenu, SC_MAXIMIZE, MF_BYCOMMAND);
                DeleteMenu(hMenu, SC_SIZE, MF_BYCOMMAND);
            }

            _appWindow.Changed += OnAppWindowChanged;

            ApplyWindowSizingAndPosition();
            SetWindowPos(WindowHandle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW);

            try
            {
                _nonClientPointerSource = InputNonClientPointerSource.GetForWindowId(windowId);
            }
            catch (Exception ex)
            {
                SwitchCastDiagnostics.LogWarning(nameof(RegionZoomToolbarWindow), $"InputNonClientPointerSource init failed: {ex.Message}");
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

    public void ReassertTopmost()
    {
        if (_isClosed || WindowHandle == IntPtr.Zero || !IsWindow(WindowHandle))
        {
            return;
        }

        const uint SWP_NOACTIVATE = 0x0010;
        SetWindowPos(WindowHandle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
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

    private void ApplyWindowSizingAndPosition()
    {
        if (_appWindow is null || WindowHandle == IntPtr.Zero) return;

        uint dpi = GetDpiForWindow(WindowHandle);
        if (dpi == 0) dpi = 96;
        double scale = dpi / 96.0;

        int pixelWidth = (int)Math.Round(ToolbarWidthDip * scale);
        int pixelHeight = (int)Math.Round(ToolbarHeightDip * scale);

        var hMonitor = MonitorFromWindow(WindowHandle, MONITOR_DEFAULTTONEAREST);
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };

        if (GetMonitorInfo(hMonitor, ref info))
        {
            int maxWorkHeight = (info.rcWork.Bottom - info.rcWork.Top) - (int)Math.Round(32.0 * scale);
            if (pixelHeight > maxWorkHeight && maxWorkHeight > 200)
            {
                pixelHeight = maxWorkHeight;
            }
        }

        _appWindow.Resize(new SizeInt32(pixelWidth, pixelHeight));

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

        // Default position: near RIGHT edge of presenter monitor, vertically centered (mirrors Drawing Tools on LEFT)
        if (GetMonitorInfo(hMonitor, ref info))
        {
            int workHeight = info.rcWork.Bottom - info.rcWork.Top;
            int targetX = info.rcWork.Right - pixelWidth - (int)Math.Round(16.0 * scale);
            int targetY = info.rcWork.Top + Math.Max(16, (workHeight - pixelHeight) / 2);
            _appWindow.Move(new PointInt32(targetX, targetY));
        }
    }

    private void OnAppWindowChanged(AppWindow sender, AppWindowChangedEventArgs args)
    {
        if (_isClosed || WindowHandle == IntPtr.Zero || !IsWindow(WindowHandle)) return;

        if (args.DidPositionChange && _appWindow is not null)
        {
            _lastSessionPosition = _appWindow.Position;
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

    private void OnCardLoaded(object sender, RoutedEventArgs e) => UpdateNonClientRegions();

    private void OnCardSizeChanged(object sender, SizeChangedEventArgs e) => UpdateNonClientRegions();

    private void UpdateNonClientRegions()
    {
        if (_isClosed || WindowHandle == IntPtr.Zero || !IsWindow(WindowHandle) || _nonClientPointerSource is null)
        {
            return;
        }

        try
        {
            uint dpi = GetDpiForWindow(WindowHandle);
            if (dpi == 0) dpi = 96;
            double scale = dpi / 96.0;

            var windowSize = _appWindow?.Size ?? new SizeInt32(0, 0);
            if (windowSize.Width <= 0 || windowSize.Height <= 0) return;

            var transform = DragGripHeader.TransformToVisual(null);
            var gripBounds = transform.TransformBounds(new Windows.Foundation.Rect(0, 0, DragGripHeader.ActualWidth, DragGripHeader.ActualHeight));

            var gripRect = new RectInt32(
                (int)Math.Round(gripBounds.X * scale),
                (int)Math.Round(gripBounds.Y * scale),
                (int)Math.Round(gripBounds.Width * scale),
                (int)Math.Round(gripBounds.Height * scale));

            // Strictly set only the drag grip as Caption so all toolbar buttons receive normal pointer input
            _nonClientPointerSource.SetRegionRects(NonClientRegionKind.Caption, [gripRect]);

            // Explicitly register all buttons as Passthrough so WinUI buttons receive reliable clicks even above overlays
            var passthroughRects = new List<RectInt32>();
            CollectButtonRects(ToolbarCardBorder, passthroughRects, scale);
            if (passthroughRects.Count > 0)
            {
                _nonClientPointerSource.SetRegionRects(NonClientRegionKind.Passthrough, passthroughRects.ToArray());
            }
        }
        catch (Exception ex)
        {
            SwitchCastDiagnostics.LogWarning(nameof(RegionZoomToolbarWindow), $"UpdateNonClientRegions failed: {ex.Message}");
        }
    }

    private void CollectButtonRects(DependencyObject parent, List<RectInt32> rects, double scale)
    {
        int count = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is Microsoft.UI.Xaml.Controls.Primitives.ButtonBase btn &&
                btn.Visibility == Visibility.Visible &&
                btn.ActualWidth > 0 &&
                btn.ActualHeight > 0)
            {
                var t = btn.TransformToVisual(null);
                var b = t.TransformBounds(new Windows.Foundation.Rect(0, 0, btn.ActualWidth, btn.ActualHeight));
                rects.Add(new RectInt32(
                    (int)Math.Floor(b.X * scale),
                    (int)Math.Floor(b.Y * scale),
                    (int)Math.Ceiling(b.Width * scale),
                    (int)Math.Ceiling(b.Height * scale)));
            }
            else if (child is DependencyObject dep)
            {
                CollectButtonRects(dep, rects, scale);
            }
        }
    }

    private void OnWindowClosed(object sender, WindowEventArgs args)
    {
        _isClosed = true;
        if (_appWindow is not null)
        {
            _appWindow.Changed -= OnAppWindowChanged;
        }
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

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetWindowDisplayAffinity(IntPtr hWnd, out uint pdwAffinity);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll")]
    private static extern IntPtr GetSystemMenu(IntPtr hWnd, bool bRevert);

    [DllImport("user32.dll")]
    private static extern bool DeleteMenu(IntPtr hMenu, uint uPosition, uint uFlags);
}
