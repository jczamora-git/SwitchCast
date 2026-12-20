using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using SwitchCast.ViewModels;
using Windows.Graphics;
using WinRT.Interop;

namespace SwitchCast.Views;

/// <summary>
/// Independent vertical floating WinUI 3 tool window hosting the Region Zoom toolbar.
/// Anchored to the right of the Presenter Dock and follows the Dock when it moves.
/// </summary>
public sealed partial class RegionZoomToolbarWindow : Window
{
    private const double ToolbarWidthDip = 48.0;
    private const double ToolbarHeightDip = 308.0;
    private const uint WDA_EXCLUDEFROMCAPTURE = 0x00000011;
    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOACTIVATE = 0x0010;

    private AppWindow? _appWindow;
    private InputNonClientPointerSource? _nonClientPointerSource;
    private bool _isClosed;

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

    private void InitializeAppWindow()
    {
        WindowHandle = WindowNative.GetWindowHandle(this);
        SetWindowDisplayAffinity(WindowHandle, WDA_EXCLUDEFROMCAPTURE);

        var windowId = Win32Interop.GetWindowIdFromWindow(WindowHandle);
        _appWindow = AppWindow.GetFromWindowId(windowId);

        if (_appWindow is not null)
        {
            _appWindow.Title = "SwitchCast Region Zoom Tools";

            if (_appWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.IsAlwaysOnTop = true;
                presenter.IsResizable = false;
                presenter.IsMinimizable = false;
                presenter.IsMaximizable = false;
                presenter.SetBorderAndTitleBar(hasBorder: false, hasTitleBar: false);
            }

            uint dpi = GetDpiForWindow(WindowHandle);
            double scale = dpi > 0 ? dpi / 96.0 : 1.0;
            _appWindow.Resize(new SizeInt32(
                (int)Math.Round(ToolbarWidthDip * scale),
                (int)Math.Round(ToolbarHeightDip * scale)));

            try
            {
                _nonClientPointerSource = InputNonClientPointerSource.GetForWindowId(windowId);
            }
            catch
            {
            }

            SetWindowPos(WindowHandle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }
    }

    /// <summary>
    /// Anchors this toolbar immediately to the right of the Presenter Dock (or falls back inside monitor bounds).
    /// </summary>
    public void AnchorBesideDock(RectInt32 dockBounds, bool force = false)
    {
        if (_isClosed || _appWindow is null)
        {
            return;
        }

        uint dpi = GetDpiForWindow(WindowHandle);
        double scale = dpi > 0 ? dpi / 96.0 : 1.0;
        int width = (int)Math.Round(ToolbarWidthDip * scale);
        int height = (int)Math.Round(ToolbarHeightDip * scale);
        int gap = (int)Math.Round(8.0 * scale);

        var windowId = Win32Interop.GetWindowIdFromWindow(WindowHandle);
        var displayArea = DisplayArea.GetFromRect(dockBounds, DisplayAreaFallback.Primary);
        var workArea = displayArea?.WorkArea ?? new RectInt32(0, 0, 1920, 1080);

        // Prefer right side of Presenter Dock
        int targetX = dockBounds.X + dockBounds.Width + gap;
        if (targetX + width > workArea.X + workArea.Width)
        {
            // Near right edge -> place flush inside right edge below dock
            targetX = workArea.X + workArea.Width - width - gap;
        }

        int targetY = dockBounds.Y;
        if (dockBounds.X + dockBounds.Width + gap + width > workArea.X + workArea.Width)
        {
            targetY = dockBounds.Y + dockBounds.Height + gap;
        }

        targetX = Math.Clamp(targetX, workArea.X, Math.Max(workArea.X, workArea.X + workArea.Width - width));
        targetY = Math.Clamp(targetY, workArea.Y, Math.Max(workArea.Y, workArea.Y + workArea.Height - height));

        _appWindow.MoveAndResize(new RectInt32(targetX, targetY, width, height));
        SetWindowPos(WindowHandle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }

    private void OnCardLoaded(object sender, RoutedEventArgs e) => UpdateNonClientRegions();

    private void OnCardSizeChanged(object sender, SizeChangedEventArgs e) => UpdateNonClientRegions();

    private void UpdateNonClientRegions()
    {
        if (_isClosed || WindowHandle == IntPtr.Zero || !IsWindow(WindowHandle) || _nonClientPointerSource is null || _appWindow is null)
        {
            return;
        }

        try
        {
            uint dpi = GetDpiForWindow(WindowHandle);
            double scale = dpi > 0 ? dpi / 96.0 : 1.0;

            var gripTransform = DragGripHeader.TransformToVisual(ToolbarCardBorder);
            var gripBounds = gripTransform.TransformBounds(new Windows.Foundation.Rect(0, 0, DragGripHeader.ActualWidth, DragGripHeader.ActualHeight));

            _nonClientPointerSource.SetRegionRects(
                NonClientRegionKind.Caption,
                [new RectInt32(
                    (int)Math.Floor(gripBounds.X * scale),
                    (int)Math.Floor(gripBounds.Y * scale),
                    (int)Math.Ceiling(gripBounds.Width * scale),
                    (int)Math.Ceiling(gripBounds.Height * scale))]);

            var passthrough = new List<RectInt32>();
            CollectButtons(ToolbarCardBorder, passthrough, scale);
            if (passthrough.Count > 0)
            {
                _nonClientPointerSource.SetRegionRects(NonClientRegionKind.Passthrough, passthrough.ToArray());
            }
        }
        catch
        {
        }
    }

    private void CollectButtons(DependencyObject parent, List<RectInt32> rects, double scale)
    {
        int count = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is Button btn && btn.Visibility == Visibility.Visible && btn.ActualWidth > 0 && btn.ActualHeight > 0)
            {
                var transform = btn.TransformToVisual(ToolbarCardBorder);
                var bounds = transform.TransformBounds(new Windows.Foundation.Rect(0, 0, btn.ActualWidth, btn.ActualHeight));
                rects.Add(new RectInt32(
                    (int)Math.Floor(bounds.X * scale),
                    (int)Math.Floor(bounds.Y * scale),
                    (int)Math.Ceiling(bounds.Width * scale),
                    (int)Math.Ceiling(bounds.Height * scale)));
            }
            else if (child is DependencyObject dep)
            {
                CollectButtons(dep, rects, scale);
            }
        }
    }

    private void OnWindowClosed(object sender, WindowEventArgs args)
    {
        _isClosed = true;
    }

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
}
