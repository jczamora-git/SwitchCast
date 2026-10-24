using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using SwitchCast.Models.Annotations;
using SwitchCast.ViewModels;
using Windows.Graphics;
using WinRT.Interop;

namespace SwitchCast.Views;

/// <summary>
/// Independent vertical floating WinUI 3 tool window hosting the live Drawing Tools toolbar.
/// Positioned by default vertically centered at the left edge of the presenter monitor.
/// </summary>
public sealed partial class AnnotationToolbarWindow : Window
{
    private static PointInt32? _lastSessionPosition;

    private AppWindow? _appWindow;
    private InputNonClientPointerSource? _nonClientPointerSource;
    private readonly SUBCLASSPROC _subclassProc;
    private bool _isClosed;
    private bool _isMinimized;

    public AnnotationToolbarViewModel ViewModel { get; }
    public IntPtr WindowHandle { get; private set; }
    public bool IsMinimized => _isMinimized;

    public event EventHandler? Minimized;
    public event EventHandler? Restored;

    public AnnotationToolbarWindow()
    {
        ViewModel = App.Current.Services.GetRequiredService<AnnotationToolbarViewModel>();
        InitializeComponent();
        Bindings.Update();

        _subclassProc = WindowSubclassProc;

        Closed += OnWindowClosed;
        ViewModel.PropertyChanged += OnViewModelPropertyChanged;

        InitializeAppWindow();
        UpdateToolVisuals();
    }

    private void InitializeAppWindow()
    {
        WindowHandle = WindowNative.GetWindowHandle(this);
        var windowId = Win32Interop.GetWindowIdFromWindow(WindowHandle);
        _appWindow = AppWindow.GetFromWindowId(windowId);

        if (_appWindow is not null)
        {
            _appWindow.Title = "SwitchCast Drawing Tools";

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

            SetWindowSubclass(WindowHandle, _subclassProc, new UIntPtr(1005), IntPtr.Zero);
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

            // Set the top drag grip handle as caption for dragging
            var transform = DragGripHeader.TransformToVisual(null);
            var gripBounds = transform.TransformBounds(new Windows.Foundation.Rect(0, 0, DragGripHeader.ActualWidth, DragGripHeader.ActualHeight));

            var gripRect = new RectInt32(
                (int)Math.Round(gripBounds.X * scale),
                (int)Math.Round(gripBounds.Y * scale),
                (int)Math.Round(gripBounds.Width * scale),
                (int)Math.Round(gripBounds.Height * scale));

            // Set caption strictly for the top drag grip, allowing all buttons to receive direct mouse input
            _nonClientPointerSource.SetRegionRects(NonClientRegionKind.Caption, new[] { gripRect });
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

        // Slim vertical toolbar dimensions: 46 DIPs wide x 480 DIPs high
        int pixelWidth = (int)Math.Round(46.0 * scale);
        int pixelHeight = (int)Math.Round(480.0 * scale);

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
            // Verify last position is within visible work area
            int lastX = _lastSessionPosition.Value.X;
            int lastY = _lastSessionPosition.Value.Y;
            if (lastX >= info.rcWork.Left && lastX + pixelWidth <= info.rcWork.Right &&
                lastY >= info.rcWork.Top && lastY + pixelHeight <= info.rcWork.Bottom)
            {
                _appWindow.Move(new PointInt32(lastX, lastY));
                return;
            }
        }

        // Default position: near LEFT edge of presenter monitor, vertically centered
        if (GetMonitorInfo(hMonitor, ref info))
        {
            int workHeight = info.rcWork.Bottom - info.rcWork.Top;
            int targetX = info.rcWork.Left + (int)Math.Round(16.0 * scale);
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

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ViewModel.ActiveTool) ||
            e.PropertyName == nameof(ViewModel.ActiveColorHex) ||
            e.PropertyName == nameof(ViewModel.ActiveThickness))
        {
            DispatcherQueue.TryEnqueue(UpdateToolVisuals);
        }
    }

    private void UpdateToolVisuals()
    {
        try
        {
            var accentBrush = (Brush)Application.Current.Resources["AccentFillColorDefaultBrush"];
            var subtleBrush = (Brush)Application.Current.Resources["SubtleFillColorSecondaryBrush"];
            var transparentBrush = new SolidColorBrush(Colors.Transparent);
            var primaryTextBrush = (Brush)Application.Current.Resources["TextFillColorPrimaryBrush"];

            SetToolButtonState(PointerButton, PointerIcon, ViewModel.IsPointerActive, accentBrush, subtleBrush, transparentBrush, primaryTextBrush);
            SetToolButtonState(PencilButton, PencilIcon, ViewModel.IsPencilActive, accentBrush, subtleBrush, transparentBrush, primaryTextBrush);
            SetToolButtonState(BallpenButton, BallpenIcon, ViewModel.IsBallpenActive, accentBrush, subtleBrush, transparentBrush, primaryTextBrush);
            SetToolButtonState(HighlighterButton, HighlighterIcon, ViewModel.IsHighlighterActive, accentBrush, subtleBrush, transparentBrush, primaryTextBrush);
            SetToolButtonState(EraserButton, EraserIcon, ViewModel.IsEraserActive, accentBrush, subtleBrush, transparentBrush, primaryTextBrush);

            // Update color indicator swatch
            try
            {
                var hex = ViewModel.ActiveColorHex;
                if (!string.IsNullOrEmpty(hex) && hex.StartsWith("#") && hex.Length >= 7)
                {
                    byte r = Convert.ToByte(hex.Substring(1, 2), 16);
                    byte g = Convert.ToByte(hex.Substring(3, 2), 16);
                    byte b = Convert.ToByte(hex.Substring(5, 2), 16);
                    var brush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, r, g, b));
                    ActiveColorIndicator.Fill = brush;
                    ThicknessIndicatorCircle.Fill = brush;
                }
            }
            catch
            {
            }

            // Update thickness preview indicator
            try
            {
                double d = Math.Clamp(ViewModel.ActiveThickness, 2.0, 14.0);
                ThicknessIndicatorCircle.Width = d;
                ThicknessIndicatorCircle.Height = d;
            }
            catch
            {
            }
        }
        catch
        {
        }
    }

    private static void SetToolButtonState(
        Button button,
        FontIcon icon,
        bool isActive,
        Brush accentBrush,
        Brush subtleBrush,
        Brush transparentBrush,
        Brush primaryTextBrush)
    {
        if (isActive)
        {
            button.Background = subtleBrush;
            button.BorderBrush = accentBrush;
            button.BorderThickness = new Thickness(1.5);
            icon.Foreground = accentBrush;
        }
        else
        {
            button.Background = transparentBrush;
            button.BorderBrush = transparentBrush;
            button.BorderThickness = new Thickness(1);
            icon.Foreground = primaryTextBrush;
        }
    }

    private void OnPointerClicked(object sender, RoutedEventArgs e) => ViewModel.SelectToolCommand.Execute("Pointer");
    private void OnPencilClicked(object sender, RoutedEventArgs e) => ViewModel.SelectToolCommand.Execute("Pencil");
    private void OnBallpenClicked(object sender, RoutedEventArgs e) => ViewModel.SelectToolCommand.Execute("Ballpen");
    private void OnHighlighterClicked(object sender, RoutedEventArgs e) => ViewModel.SelectToolCommand.Execute("Highlighter");
    private void OnEraserClicked(object sender, RoutedEventArgs e) => ViewModel.SelectToolCommand.Execute("Eraser");

    private void OnColorRedClicked(object sender, RoutedEventArgs e) => ViewModel.SelectColorCommand.Execute("#FF3B30");
    private void OnColorYellowClicked(object sender, RoutedEventArgs e) => ViewModel.SelectColorCommand.Execute("#FFCC00");
    private void OnColorGreenClicked(object sender, RoutedEventArgs e) => ViewModel.SelectColorCommand.Execute("#34C759");
    private void OnColorBlueClicked(object sender, RoutedEventArgs e) => ViewModel.SelectColorCommand.Execute("#007AFF");
    private void OnColorPurpleClicked(object sender, RoutedEventArgs e) => ViewModel.SelectColorCommand.Execute("#AF52DE");
    private void OnColorWhiteClicked(object sender, RoutedEventArgs e) => ViewModel.SelectColorCommand.Execute("#FFFFFF");
    private void OnColorBlackClicked(object sender, RoutedEventArgs e) => ViewModel.SelectColorCommand.Execute("#1C1C1E");

    private void OnThicknessFineClicked(object sender, RoutedEventArgs e) => ViewModel.SelectThicknessCommand.Execute(2.0);
    private void OnThicknessMediumClicked(object sender, RoutedEventArgs e) => ViewModel.SelectThicknessCommand.Execute(4.0);
    private void OnThicknessBoldClicked(object sender, RoutedEventArgs e) => ViewModel.SelectThicknessCommand.Execute(8.0);
    private void OnThicknessHeavyClicked(object sender, RoutedEventArgs e) => ViewModel.SelectThicknessCommand.Execute(16.0);

    private void OnWindowClosed(object sender, WindowEventArgs args)
    {
        _isClosed = true;
        if (_appWindow is not null)
        {
            _lastSessionPosition = _appWindow.Position;
            _appWindow.Changed -= OnAppWindowChanged;
        }

        if (WindowHandle != IntPtr.Zero && IsWindow(WindowHandle))
        {
            RemoveWindowSubclass(WindowHandle, _subclassProc, new UIntPtr(1005));
        }

        ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        ViewModel.Dispose();
    }

    private IntPtr WindowSubclassProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam, UIntPtr uIdSubclass, IntPtr dwRefData)
    {
        const uint WM_NCLBUTTONDBLCLK = 0x00A3;
        if (uMsg == WM_NCLBUTTONDBLCLK)
        {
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
    private const uint SC_SIZE = 0xF000;
    private const uint MF_BYCOMMAND = 0x00000000;

    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_SHOWWINDOW = 0x0040;
    private const uint MONITOR_DEFAULTTONEAREST = 2;
    private const int SW_MINIMIZE = 6;
    private const int SW_RESTORE = 9;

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
