using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using SwitchCast.Models.Annotations;
using SwitchCast.ViewModels;
using Windows.Graphics;
using WinRT.Interop;

namespace SwitchCast.Views;

/// <summary>
/// Independent floating WinUI 3 window hosting the live Drawing Tools toolbar.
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
        InitializeComponent();

        ViewModel = App.Current.Services.GetRequiredService<AnnotationToolbarViewModel>();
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

            var captionRect = new RectInt32(0, 0, windowSize.Width, windowSize.Height);
            _nonClientPointerSource.SetRegionRects(NonClientRegionKind.Caption, new[] { captionRect });

            // Make interactive controls passthrough for mouse clicks
            var passthroughRects = new List<RectInt32>();
            AddControlRect(passthroughRects, PointerButton, scale);
            AddControlRect(passthroughRects, PencilButton, scale);
            AddControlRect(passthroughRects, BallpenButton, scale);
            AddControlRect(passthroughRects, HighlighterButton, scale);
            AddControlRect(passthroughRects, EraserButton, scale);

            if (passthroughRects.Count > 0)
            {
                _nonClientPointerSource.SetRegionRects(NonClientRegionKind.Passthrough, passthroughRects.ToArray());
            }
        }
        catch
        {
        }
    }

    private void AddControlRect(List<RectInt32> rects, FrameworkElement element, double scale)
    {
        try
        {
            var transform = element.TransformToVisual(null);
            var bounds = transform.TransformBounds(new Windows.Foundation.Rect(0, 0, element.ActualWidth, element.ActualHeight));
            rects.Add(new RectInt32(
                (int)Math.Round(bounds.X * scale),
                (int)Math.Round(bounds.Y * scale),
                (int)Math.Round(bounds.Width * scale),
                (int)Math.Round(bounds.Height * scale)));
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

        int pixelWidth = (int)Math.Round(450.0 * scale);
        int pixelHeight = (int)Math.Round(50.0 * scale);

        _appWindow.Resize(new SizeInt32(pixelWidth, pixelHeight));

        if (_lastSessionPosition.HasValue)
        {
            _appWindow.Move(_lastSessionPosition.Value);
        }
        else
        {
            var hMonitor = MonitorFromWindow(WindowHandle, MONITOR_DEFAULTTONEAREST);
            var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
            if (GetMonitorInfo(hMonitor, ref info))
            {
                int workWidth = info.rcWork.Right - info.rcWork.Left;
                int targetX = info.rcWork.Left + (workWidth - pixelWidth) / 2;
                int targetY = info.rcWork.Top + (int)Math.Round(80.0 * scale);
                _appWindow.Move(new PointInt32(targetX, targetY));
            }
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
            e.PropertyName == nameof(ViewModel.ActiveColorHex))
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

            PointerButton.Background = ViewModel.IsPointerActive ? subtleBrush : new SolidColorBrush(Colors.Transparent);
            PencilButton.Background = ViewModel.IsPencilActive ? subtleBrush : new SolidColorBrush(Colors.Transparent);
            BallpenButton.Background = ViewModel.IsBallpenActive ? subtleBrush : new SolidColorBrush(Colors.Transparent);
            HighlighterButton.Background = ViewModel.IsHighlighterActive ? subtleBrush : new SolidColorBrush(Colors.Transparent);
            EraserButton.Background = ViewModel.IsEraserActive ? subtleBrush : new SolidColorBrush(Colors.Transparent);

            // Update color indicator
            try
            {
                var hex = ViewModel.ActiveColorHex;
                if (!string.IsNullOrEmpty(hex) && hex.StartsWith("#") && hex.Length >= 7)
                {
                    byte r = Convert.ToByte(hex.Substring(1, 2), 16);
                    byte g = Convert.ToByte(hex.Substring(3, 2), 16);
                    byte b = Convert.ToByte(hex.Substring(5, 2), 16);
                    ActiveColorIndicator.Fill = new SolidColorBrush(Windows.UI.Color.FromArgb(255, r, g, b));
                }
            }
            catch
            {
            }
        }
        catch
        {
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
    private const int GWL_STYLE = -16;
    private const long WS_MAXIMIZEBOX = 0x00010000L;
    private const long WS_THICKFRAME = 0x00040000L;
    private const uint SC_MAXIMIZE = 0xF030;
    private const uint SC_SIZE = 0xF000;
    private const uint MF_BYCOMMAND = 0x00000000;
    private const int SW_MINIMIZE = 6;
    private const int SW_RESTORE = 9;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_SHOWWINDOW = 0x0040;
    private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
    private const uint MONITOR_DEFAULTTONEAREST = 0x00000002;

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    private delegate IntPtr SUBCLASSPROC(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam, UIntPtr uIdSubclass, IntPtr dwRefData);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll")]
    private static extern IntPtr GetSystemMenu(IntPtr hWnd, bool bRevert);

    [DllImport("user32.dll")]
    private static extern bool DeleteMenu(IntPtr hMenu, uint uPosition, uint uFlags);

    [DllImport("comctl32.dll", SetLastError = true)]
    private static extern bool SetWindowSubclass(IntPtr hWnd, SUBCLASSPROC pfnSubclass, UIntPtr uIdSubclass, IntPtr dwRefData);

    [DllImport("comctl32.dll", SetLastError = true)]
    private static extern bool RemoveWindowSubclass(IntPtr hWnd, SUBCLASSPROC pfnSubclass, UIntPtr uIdSubclass);

    [DllImport("comctl32.dll")]
    private static extern IntPtr DefSubclassProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);
    #endregion
}
