using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using SwitchCast.Models;
using SwitchCast.Models.Annotations;
using SwitchCast.Services;
using SwitchCast.Services.Annotations;
using SwitchCast.ViewModels;
using Windows.Graphics;
using WinRT.Interop;

namespace SwitchCast.Views;

/// <summary>
/// Dedicated, shareable Presentation Output Window isolated from the Control Dashboard with a custom integrated title bar.
/// </summary>
public sealed partial class PresentationWindow : Window
{
    private readonly IApplicationSettingsService _settingsService;
    private readonly IPresentationCoordinator _presentationCoordinator;
    private readonly IAnnotationService? _annotationService;
    private readonly SubclassProc _subclassProc;
    private AppWindow? _appWindow;
    private PropertyChangedEventHandler? _viewModelPropertyChangedHandler;
    private PropertyChangedEventHandler? _coordinatorPropertyChangedHandler;
    private int _isCleanedUp;
    private double _lastContentWidth = 1920;
    private double _lastContentHeight = 1080;
    private AnnotationStroke? _inProgressStroke;
    private Polyline? _inProgressPolyline;

    public PresentationWindow()
    {
        InitializeComponent();
        _subclassProc = OnSubclassProc;

        ViewModel = App.Current.Services.GetRequiredService<PresentationViewModel>();
        ViewModel.SetDispatcherQueue(DispatcherQueue);
        _settingsService = App.Current.Services.GetRequiredService<IApplicationSettingsService>();
        _presentationCoordinator = App.Current.Services.GetRequiredService<IPresentationCoordinator>();
        _annotationService = App.Current.Services.GetService<IAnnotationService>();

        _settingsService.ThemeChanged += OnThemeChanged;
        Closed += OnWindowClosed;

        _presentationCoordinator.ContentSizeChanged += OnContentSizeChanged;
        _presentationCoordinator.RegisterPresentationPanel(PresentationSwapChainPanel);

        if (_annotationService is not null)
        {
            _annotationService.StrokesChanged += OnAnnotationStrokesChanged;
            _annotationService.StateChanged += OnAnnotationStateChanged;
            UpdateAnnotationCanvasState();
            UpdateSourceAnnotationContext();
        }

        _coordinatorPropertyChangedHandler = (s, e) =>
        {
            if (e.PropertyName == nameof(IPresentationCoordinator.CurrentPresentationSource) ||
                e.PropertyName == nameof(IPresentationCoordinator.PowerPointProgressText))
            {
                DispatcherQueue.TryEnqueue(UpdateSourceAnnotationContext);
            }
        };
        _presentationCoordinator.PropertyChanged += _coordinatorPropertyChangedHandler;

        if (ViewModel.MediaPlayer is not null)
        {
            PresentationVideoPlayer.SetMediaPlayer(ViewModel.MediaPlayer);
        }

        _viewModelPropertyChangedHandler = (s, e) =>
        {
            if (e.PropertyName == nameof(PresentationViewModel.MediaPlayer))
            {
                DispatcherQueue.TryEnqueue(() =>
                {
                    if (Volatile.Read(ref _isCleanedUp) == 0 && ViewModel.MediaPlayer is not null)
                    {
                        PresentationVideoPlayer.SetMediaPlayer(ViewModel.MediaPlayer);
                    }
                });
            }
            else if (e.PropertyName == nameof(PresentationViewModel.ActiveZoomRegion))
            {
                DispatcherQueue.TryEnqueue(() =>
                {
                    if (Volatile.Read(ref _isCleanedUp) == 0)
                    {
                        ApplyRegionZoomTransform();
                    }
                });
            }
        };
        ViewModel.PropertyChanged += _viewModelPropertyChangedHandler;

        InitializeAppWindow();
        ApplyTheme(_settingsService.CurrentSettings.Theme);
    }

    public PresentationDisplayMode DisplayMode { get; private set; } = PresentationDisplayMode.Windowed;

    public event EventHandler<PresentationDisplayMode>? DisplayModeChanged;

    public PresentationViewModel ViewModel { get; }

    public IntPtr WindowHandle { get; private set; }

    private void InitializeAppWindow()
    {
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        WindowHandle = WindowNative.GetWindowHandle(this);
        var windowId = Win32Interop.GetWindowIdFromWindow(WindowHandle);
        _appWindow = AppWindow.GetFromWindowId(windowId);

        if (_appWindow is not null)
        {
            _appWindow.Title = "SwitchCast Presentation Output";

            ApplyAppIcon();
            CenterPresentationWindow();

            UpdateTitleBarColors(_settingsService.CurrentSettings.Theme);

            SetWindowSubclass(WindowHandle, _subclassProc, new UIntPtr(1003), IntPtr.Zero);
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
            System.Diagnostics.Debug.WriteLine($"[PresentationWindow] ApplyAppIcon failed: {ex.Message}");
        }
    }

    private void CenterPresentationWindow()
    {
        if (_appWindow is null)
        {
            return;
        }

        uint dpi = GetDpiForWindow(WindowHandle);
        if (dpi == 0)
        {
            dpi = 96;
        }
        double scale = dpi / 96.0;

        // Determine target monitor: prefer monitor where MainWindow is currently located
        IntPtr targetHwnd = WindowHandle;
        if (App.Current.MainWindow is MainWindow mw && mw.WindowHandle != IntPtr.Zero)
        {
            targetHwnd = mw.WindowHandle;
        }

        var hMonitor = MonitorFromWindow(targetHwnd, MONITOR_DEFAULTTOPRIMARY);
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };

        if (GetMonitorInfo(hMonitor, ref info))
        {
            int workAreaWidth = info.rcWork.Right - info.rcWork.Left;
            int workAreaHeight = info.rcWork.Bottom - info.rcWork.Top;

            var (x, y, width, height) = WindowPositioningHelper.CalculateDpiScaledCenteredPosition(
                info.rcWork.Left,
                info.rcWork.Top,
                workAreaWidth,
                workAreaHeight,
                1280.0,
                720.0,
                scale);

            _appWindow.MoveAndResize(new RectInt32(x, y, width, height));
        }
        else
        {
            int pixelWidth = (int)Math.Round(1280.0 * scale);
            int pixelHeight = (int)Math.Round(720.0 * scale);
            _appWindow.Resize(new SizeInt32(pixelWidth, pixelHeight));
        }
    }

    private void OnThemeChanged(object? sender, ApplicationThemeOption newTheme)
    {
        DispatcherQueue.TryEnqueue(() => ApplyTheme(newTheme));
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

    /// <summary>
    /// Switches the Presentation Output window between Windowed and Fullscreen display mode.
    /// Preserves the same HWND, session state, and underlying capture/media stream.
    /// </summary>
    public void SetDisplayMode(PresentationDisplayMode mode)
    {
        if (DisplayMode == mode || _appWindow is null)
        {
            return;
        }

        DisplayMode = mode;

        if (mode == PresentationDisplayMode.Fullscreen)
        {
            // 1. Hide the custom XAML title bar completely
            AppTitleBar.Visibility = Visibility.Collapsed;
            TitleBarRow.Height = new GridLength(0);

            // 2. Clear title bar interop and switch to FullScreen presenter
            SetTitleBar(null);
            _appWindow.SetPresenter(AppWindowPresenterKind.FullScreen);
        }
        else
        {
            // 1. Restore Default Overlapped presenter
            _appWindow.SetPresenter(AppWindowPresenterKind.Default);

            // 2. Restore custom integrated title bar
            TitleBarRow.Height = new GridLength(38);
            AppTitleBar.Visibility = Visibility.Visible;
            SetTitleBar(AppTitleBar);
            UpdateTitleBarColors(_settingsService.CurrentSettings.Theme);
        }

        DisplayModeChanged?.Invoke(this, mode);
    }

    /// <summary>
    /// Toggles the current display mode of the presentation output window.
    /// </summary>
    public void ToggleDisplayMode()
    {
        SetDisplayMode(DisplayMode == PresentationDisplayMode.Fullscreen
            ? PresentationDisplayMode.Windowed
            : PresentationDisplayMode.Fullscreen);
    }

    /// <summary>
    /// Relocates the Presentation Output Window to the specified monitor, and optionally applies fullscreen mode.
    /// Preserves existing HWND, content layers, and capture/media states.
    /// </summary>
    public void MoveToMonitor(MonitorSource monitor, bool andFullscreen = false)
    {
        if (_appWindow is null)
        {
            return;
        }

        if (andFullscreen)
        {
            // Position on target monitor bounds first
            _appWindow.MoveAndResize(new RectInt32(monitor.Left, monitor.Top, monitor.Width, monitor.Height));
            SetDisplayMode(PresentationDisplayMode.Fullscreen);
        }
        else
        {
            SetDisplayMode(PresentationDisplayMode.Windowed);
            var (x, y, width, height) = WindowPositioningHelper.CalculateCenteredPosition(
                monitor.WorkAreaLeft,
                monitor.WorkAreaTop,
                monitor.WorkAreaWidth,
                monitor.WorkAreaHeight,
                Math.Min(1280, monitor.WorkAreaWidth),
                Math.Min(720, monitor.WorkAreaHeight));

            _appWindow.MoveAndResize(new RectInt32(x, y, width, height));
        }
    }

    /// <summary>
    /// Restores the presentation output window to the primary monitor work area in windowed mode.
    /// </summary>
    public void RestoreToPrimaryMonitor(bool windowed = true)
    {
        if (_appWindow is null)
        {
            return;
        }

        if (windowed)
        {
            SetDisplayMode(PresentationDisplayMode.Windowed);
        }

        CenterPresentationWindow();
    }

    private void OnRootGridKeyDown(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Escape && DisplayMode == PresentationDisplayMode.Fullscreen)
        {
            SetDisplayMode(PresentationDisplayMode.Windowed);
            e.Handled = true;
        }
    }


    private void OnContentSizeChanged(object? sender, (int Width, int Height) e)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (Volatile.Read(ref _isCleanedUp) == 0 && e.Width > 0 && e.Height > 0)
            {
                _lastContentWidth = e.Width;
                _lastContentHeight = e.Height;
                UpdateSwapChainPanelAspectSize();
                RedrawAnnotations();
            }
        });
    }

    private void OnScreenCaptureContainerSizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateSwapChainPanelAspectSize();
        RedrawAnnotations();
        ApplyRegionZoomTransform();
    }

    private void OnZoomViewportSizeChanged(object sender, SizeChangedEventArgs e)
    {
        ApplyRegionZoomTransform();
    }

    private void ApplyRegionZoomTransform()
    {
        var zoom = ViewModel.ActiveZoomRegion;
        double containerW = ZoomViewportGrid.ActualWidth;
        double containerH = ZoomViewportGrid.ActualHeight;

        if (zoom is null || !zoom.IsValid || containerW <= 0 || containerH <= 0)
        {
            OutputContentContainer.RenderTransform = null;
            ZoomViewportGrid.Clip = null;
            return;
        }

        // Resolve unzoomed source bounds within ZoomViewportGrid
        var contentBounds = GetVisibleContentBounds();
        if (contentBounds.Width <= 0 || contentBounds.Height <= 0)
        {
            contentBounds = new Windows.Foundation.Rect(0, 0, containerW, containerH);
        }

        double rx = contentBounds.X + zoom.X * contentBounds.Width;
        double ry = contentBounds.Y + zoom.Y * contentBounds.Height;
        double rw = Math.Max(1.0, zoom.Width * contentBounds.Width);
        double rh = Math.Max(1.0, zoom.Height * contentBounds.Height);

        double scale = Math.Min(containerW / rw, containerH / rh);
        scale = Math.Clamp(scale, 1.0, 20.0);

        double targetW = Math.Min(containerW, rw * scale);
        double targetH = Math.Min(containerH, rh * scale);
        double clipX = Math.Max(0.0, (containerW - targetW) / 2.0);
        double clipY = Math.Max(0.0, (containerH - targetH) / 2.0);

        double regionCenterX = rx + rw / 2.0;
        double regionCenterY = ry + rh / 2.0;
        double translateX = (containerW / 2.0) - (regionCenterX * scale);
        double translateY = (containerH / 2.0) - (regionCenterY * scale);

        OutputContentContainer.RenderTransform = new Microsoft.UI.Xaml.Media.CompositeTransform
        {
            ScaleX = scale,
            ScaleY = scale,
            CenterX = 0,
            CenterY = 0,
            TranslateX = translateX,
            TranslateY = translateY
        };

        ZoomViewportGrid.Clip = new Microsoft.UI.Xaml.Media.RectangleGeometry
        {
            Rect = new Windows.Foundation.Rect(clipX, clipY, targetW, targetH)
        };

        Services.Diagnostics.SwitchCastDiagnostics.LogInfo(
            nameof(PresentationWindow),
            $"Output zoom transform applied | Scale={scale:F2} | Clip=({clipX:F0},{clipY:F0},{targetW:F0}x{targetH:F0})");
    }

    private void UpdateSwapChainPanelAspectSize()
    {
        if (_lastContentWidth <= 0 || _lastContentHeight <= 0)
        {
            return;
        }

        double containerWidth = ScreenCaptureContainer.ActualWidth;
        double containerHeight = ScreenCaptureContainer.ActualHeight;
        if (containerWidth <= 0 || containerHeight <= 0)
        {
            return;
        }

        double scale = Math.Min(containerWidth / _lastContentWidth, containerHeight / _lastContentHeight);
        double targetWidth = Math.Max(1, Math.Round(_lastContentWidth * scale));
        double targetHeight = Math.Max(1, Math.Round(_lastContentHeight * scale));

        PresentationSwapChainPanel.Width = targetWidth;
        PresentationSwapChainPanel.Height = targetHeight;
    }

    #region Live Annotation Layer Logic

    private Windows.Foundation.Rect GetVisibleContentBounds()
    {
        double canvasWidth = ZoomViewportGrid.ActualWidth > 0 ? ZoomViewportGrid.ActualWidth : AnnotationCanvas.ActualWidth;
        double canvasHeight = ZoomViewportGrid.ActualHeight > 0 ? ZoomViewportGrid.ActualHeight : AnnotationCanvas.ActualHeight;
        if (canvasWidth <= 0 || canvasHeight <= 0)
        {
            return new Windows.Foundation.Rect(0, 0, 1, 1);
        }

        if (_lastContentWidth > 0 && _lastContentHeight > 0)
        {
            double scale = Math.Min(canvasWidth / _lastContentWidth, canvasHeight / _lastContentHeight);
            double contentW = Math.Round(_lastContentWidth * scale);
            double contentH = Math.Round(_lastContentHeight * scale);
            double contentX = Math.Round((canvasWidth - contentW) / 2.0);
            double contentY = Math.Round((canvasHeight - contentH) / 2.0);
            return new Windows.Foundation.Rect(contentX, contentY, contentW, contentH);
        }

        return new Windows.Foundation.Rect(0, 0, canvasWidth, canvasHeight);
    }

    private void UpdateAnnotationCanvasState()
    {
        if (_annotationService is null) return;
        bool isDrawingArmed = _annotationService.ActiveTool != AnnotationTool.Pointer;
        AnnotationCanvas.IsHitTestVisible = isDrawingArmed;
    }

    private void UpdateSourceAnnotationContext()
    {
        if (_annotationService is null) return;
        var source = _presentationCoordinator.CurrentPresentationSource;
        int slideIndex = -1;
        if (source is PowerPointSource)
        {
            slideIndex = _presentationCoordinator.PowerPointCurrentSlideIndex;
        }
        _annotationService.SetSourceContext(source, slideIndex);
    }

    private void OnAnnotationStrokesChanged(object? sender, EventArgs e)
    {
        DispatcherQueue.TryEnqueue(RedrawAnnotations);
    }

    private void OnAnnotationStateChanged(object? sender, EventArgs e)
    {
        DispatcherQueue.TryEnqueue(UpdateAnnotationCanvasState);
    }

    private void RedrawAnnotations()
    {
        if (AnnotationCanvas is null) return;

        AnnotationCanvas.Children.Clear();
        if (_annotationService is null) return;

        var bounds = GetVisibleContentBounds();
        if (bounds.Width <= 0 || bounds.Height <= 0) return;

        foreach (var stroke in _annotationService.CurrentStrokes)
        {
            var polyline = CreatePolylineElement(stroke, bounds);
            AnnotationCanvas.Children.Add(polyline);
        }

        if (_inProgressPolyline is not null)
        {
            AnnotationCanvas.Children.Add(_inProgressPolyline);
        }
    }

    private Polyline CreatePolylineElement(AnnotationStroke stroke, Windows.Foundation.Rect bounds)
    {
        var color = ParseColorHex(stroke.ColorHex);
        // Scale stroke thickness proportionally to the rendered content bounds relative to source pixel width
        // (matching DesktopAnnotationOverlayWindow's GDI+ pixel stroke width), without mutating stroke.Thickness.
        double scaledThickness = CalculateProportionalStrokeThickness(
            stroke.Thickness,
            bounds.Width,
            bounds.Height,
            _lastContentWidth,
            _lastContentHeight);

        var polyline = new Polyline
        {
            Stroke = new SolidColorBrush(color),
            StrokeThickness = scaledThickness,
            Opacity = stroke.Opacity,
            StrokeStartLineCap = stroke.Tool == AnnotationTool.Highlighter ? PenLineCap.Flat : PenLineCap.Round,
            StrokeEndLineCap = stroke.Tool == AnnotationTool.Highlighter ? PenLineCap.Flat : PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round
        };

        foreach (var pt in stroke.Points)
        {
            polyline.Points.Add(new Windows.Foundation.Point(
                bounds.X + (pt.X * bounds.Width),
                bounds.Y + (pt.Y * bounds.Height)));
        }

        return polyline;
    }

    public static double CalculateProportionalStrokeThickness(
        double baseThickness,
        double renderedWidth,
        double renderedHeight,
        double sourcePixelWidth,
        double sourcePixelHeight)
    {
        if (baseThickness <= 0)
        {
            return 1.0;
        }

        if (sourcePixelWidth > 0 && sourcePixelHeight > 0 && renderedWidth > 0 && renderedHeight > 0)
        {
            double scale = Math.Min(renderedWidth / sourcePixelWidth, renderedHeight / sourcePixelHeight);
            return Math.Max(1.0, baseThickness * scale);
        }

        return baseThickness;
    }

    private static Windows.UI.Color ParseColorHex(string hex)
    {
        try
        {
            if (!string.IsNullOrEmpty(hex) && hex.StartsWith("#") && hex.Length >= 7)
            {
                byte r = Convert.ToByte(hex.Substring(1, 2), 16);
                byte g = Convert.ToByte(hex.Substring(3, 2), 16);
                byte b = Convert.ToByte(hex.Substring(5, 2), 16);
                return Windows.UI.Color.FromArgb(255, r, g, b);
            }
        }
        catch
        {
        }
        return Windows.UI.Color.FromArgb(255, 255, 42, 42);
    }

    private void OnAnnotationPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (_annotationService is null || _annotationService.ActiveTool == AnnotationTool.Pointer) return;

        var pt = e.GetCurrentPoint(AnnotationCanvas).Position;
        var bounds = GetVisibleContentBounds();
        if (bounds.Width <= 0 || bounds.Height <= 0) return;

        AnnotationCanvas.CapturePointer(e.Pointer);

        double normX = Math.Clamp((pt.X - bounds.X) / bounds.Width, 0.0, 1.0);
        double normY = Math.Clamp((pt.Y - bounds.Y) / bounds.Height, 0.0, 1.0);
        var normPt = new AnnotationPoint(normX, normY);

        if (_annotationService.ActiveTool == AnnotationTool.Eraser)
        {
            double normRadius = 24.0 / Math.Max(bounds.Width, bounds.Height);
            _annotationService.EraseStrokesAt(normPt, normRadius);
        }
        else
        {
            var tool = _annotationService.ActiveTool;
            double opacity = tool == AnnotationTool.Highlighter ? 0.45 : 1.0;
            double thickness = _annotationService.ActiveThickness;
            if (tool == AnnotationTool.Pencil) thickness = Math.Min(thickness, 2.5);
            else if (tool == AnnotationTool.Highlighter) thickness = Math.Max(thickness, 16.0);

            _inProgressStroke = new AnnotationStroke
            {
                Tool = tool,
                ColorHex = _annotationService.ActiveColorHex,
                Thickness = thickness,
                Opacity = opacity
            };
            _inProgressStroke.AddPoint(normPt);

            _inProgressPolyline = CreatePolylineElement(_inProgressStroke, bounds);
            AnnotationCanvas.Children.Add(_inProgressPolyline);
        }
    }

    private void OnAnnotationPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (_annotationService is null || _annotationService.ActiveTool == AnnotationTool.Pointer) return;

        var pt = e.GetCurrentPoint(AnnotationCanvas).Position;
        var bounds = GetVisibleContentBounds();
        if (bounds.Width <= 0 || bounds.Height <= 0) return;

        double normX = Math.Clamp((pt.X - bounds.X) / bounds.Width, 0.0, 1.0);
        double normY = Math.Clamp((pt.Y - bounds.Y) / bounds.Height, 0.0, 1.0);
        var normPt = new AnnotationPoint(normX, normY);

        if (_annotationService.ActiveTool == AnnotationTool.Eraser)
        {
            var ptrPt = e.GetCurrentPoint(AnnotationCanvas);
            if (ptrPt.Properties.IsLeftButtonPressed)
            {
                double normRadius = 24.0 / Math.Max(bounds.Width, bounds.Height);
                _annotationService.EraseStrokesAt(normPt, normRadius);
            }
        }
        else if (_inProgressStroke is not null && _inProgressPolyline is not null)
        {
            _inProgressStroke.AddPoint(normPt);
            _inProgressPolyline.Points.Add(new Windows.Foundation.Point(
                bounds.X + (normPt.X * bounds.Width),
                bounds.Y + (normPt.Y * bounds.Height)));
        }
    }

    private void CommitInProgressStroke()
    {
        if (_inProgressStroke is not null)
        {
            var stroke = _inProgressStroke;
            _inProgressStroke = null;
            _inProgressPolyline = null;

            if (stroke.Points.Count > 0)
            {
                // Single-click / dot support: add microscopic offset so round line caps render cleanly as a dot
                if (stroke.Points.Count == 1)
                {
                    stroke.AddPoint(new AnnotationPoint(stroke.Points[0].X + 0.0001, stroke.Points[0].Y + 0.0001));
                }
                stroke.RecomputeBounds();
                _annotationService?.AddStroke(stroke);
            }
        }
    }

    private void OnAnnotationPointerReleased(object sender, PointerRoutedEventArgs e)
    {
        CommitInProgressStroke();

        try
        {
            AnnotationCanvas.ReleasePointerCapture(e.Pointer);
        }
        catch
        {
        }
    }

    private void OnAnnotationPointerCanceled(object sender, PointerRoutedEventArgs e)
    {
        if (_inProgressPolyline is not null)
        {
            AnnotationCanvas.Children.Remove(_inProgressPolyline);
        }
        _inProgressStroke = null;
        _inProgressPolyline = null;

        try
        {
            AnnotationCanvas.ReleasePointerCapture(e.Pointer);
        }
        catch
        {
        }
    }

    private void OnAnnotationPointerCaptureLost(object sender, PointerRoutedEventArgs e)
    {
        // When pointer capture is lost (e.g. released outside window or window lost focus),
        // safely finalize and commit the drawn stroke if it has valid points
        CommitInProgressStroke();
    }

    private void OnAnnotationCanvasSizeChanged(object sender, SizeChangedEventArgs e)
    {
        RedrawAnnotations();
    }

    #endregion

    /// <summary>
    /// Idempotently tears down XAML bindings, detaches native MediaPlayer and Image sources,
    /// closes all presenter auxiliary windows, and unhooks event subscriptions.
    /// </summary>
    public void Cleanup()
    {
        if (Interlocked.Exchange(ref _isCleanedUp, 1) != 0)
        {
            return;
        }

        try
        {
            Bindings.StopTracking();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[PresentationWindow] Error stopping bindings: {ex.Message}");
        }

        if (_viewModelPropertyChangedHandler is not null)
        {
            ViewModel.PropertyChanged -= _viewModelPropertyChangedHandler;
            _viewModelPropertyChangedHandler = null;
        }

        if (_coordinatorPropertyChangedHandler is not null)
        {
            _presentationCoordinator.PropertyChanged -= _coordinatorPropertyChangedHandler;
            _coordinatorPropertyChangedHandler = null;
        }

        if (_annotationService is not null)
        {
            _annotationService.StrokesChanged -= OnAnnotationStrokesChanged;
            _annotationService.StateChanged -= OnAnnotationStateChanged;
        }

        try
        {
            PresentationVideoPlayer.SetMediaPlayer(null);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[PresentationWindow] Error detaching MediaPlayer: {ex.Message}");
        }

        try
        {
            PresentationOutputImage.Source = null;
            PresentationDirectImage.Source = null;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[PresentationWindow] Error detaching image sources: {ex.Message}");
        }

        _presentationCoordinator.ContentSizeChanged -= OnContentSizeChanged;
        _presentationCoordinator.RegisterPresentationPanel(null);

        _settingsService.ThemeChanged -= OnThemeChanged;
        ViewModel.SetDispatcherQueue(null);
        ViewModel.Dispose();

        if (WindowHandle != IntPtr.Zero)
        {
            if (IsWindow(WindowHandle))
            {
                RemoveWindowSubclass(WindowHandle, _subclassProc, new UIntPtr(1003));
            }
            WindowHandle = IntPtr.Zero;
        }
        _appWindow = null;
    }

    private void OnWindowClosed(object sender, WindowEventArgs args)
    {
        Services.Diagnostics.SwitchCastDiagnostics.LogInfo(
            nameof(PresentationWindow),
            $"Closed | HWND=0x{WindowHandle:X} | PID={Environment.ProcessId}");

        Cleanup();

        if (_presentationCoordinator.IsLive)
        {
            _ = _presentationCoordinator.StopPresentationAsync();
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

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public int dwFlags;
    }

    private const uint MONITOR_DEFAULTTOPRIMARY = 1;

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    private const uint WM_SETCURSOR = 0x0020;
    private const int HTCLIENT = 1;

    [DllImport("user32.dll")]
    private static extern IntPtr SetCursor(IntPtr hCursor);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(IntPtr hWnd);

    [DllImport("comctl32.dll", SetLastError = true)]
    private static extern bool SetWindowSubclass(IntPtr hWnd, SubclassProc pfnSubclass, UIntPtr uIdSubclass, IntPtr dwRefData);

    [DllImport("comctl32.dll", SetLastError = true)]
    private static extern bool RemoveWindowSubclass(IntPtr hWnd, SubclassProc pfnSubclass, UIntPtr uIdSubclass);

    [DllImport("comctl32.dll", SetLastError = true)]
    private static extern IntPtr DefSubclassProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);

    private delegate IntPtr SubclassProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam, UIntPtr uIdSubclass, IntPtr dwRefData);

    private IntPtr OnSubclassProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam, UIntPtr uIdSubclass, IntPtr dwRefData)
    {
        if (uMsg == WM_SETCURSOR)
        {
            short hitTest = (short)(lParam.ToInt64() & 0xFFFF);
            if (hitTest == HTCLIENT && !_settingsService.CurrentSettings.ShowPresentationCursor)
            {
                SetCursor(IntPtr.Zero);
                return (IntPtr)1;
            }
        }
        return DefSubclassProc(hWnd, uMsg, wParam, lParam);
    }

    #endregion
}
