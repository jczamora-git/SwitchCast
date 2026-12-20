using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using SwitchCast.Models;
using SwitchCast.Services;
using SwitchCast.Services.Capture;
using Windows.Foundation;
using Windows.Graphics;
using Windows.System;
using WinRT.Interop;

namespace SwitchCast.Views;

/// <summary>
/// Presenter-only floating window for creating, moving, and resizing a Region Zoom rectangle over the active live source.
/// Excluded from OS screen capture via WDA_EXCLUDEFROMCAPTURE.
/// </summary>
public sealed partial class RegionZoomSelectorWindow : Window
{
    private const uint WDA_EXCLUDEFROMCAPTURE = 0x00000011;
    private const double MinSelectionDip = 24.0;

    private enum DragMode
    {
        None,
        Create,
        Move,
        ResizeTopLeft,
        ResizeTop,
        ResizeTopRight,
        ResizeRight,
        ResizeBottomRight,
        ResizeBottom,
        ResizeBottomLeft,
        ResizeLeft
    }

    private readonly IPresentationCoordinator _presentationCoordinator;
    private readonly ICaptureCoordinator? _captureCoordinator;
    private readonly ZoomRegion? _initialRegion;
    private DragMode _dragMode = DragMode.None;
    private Point _dragOrigin;
    private Rect _rectAtDragStart;
    private Rect _currentRect;
    private bool _hasSelection;
    private bool _initialRegionApplied;
    private bool _closed;

    public RegionZoomSelectorWindow(
        IPresentationCoordinator presentationCoordinator,
        ICaptureCoordinator? captureCoordinator = null,
        ZoomRegion? initialRegion = null)
    {
        _presentationCoordinator = presentationCoordinator ?? throw new ArgumentNullException(nameof(presentationCoordinator));
        _captureCoordinator = captureCoordinator;
        _initialRegion = initialRegion;

        InitializeComponent();

        var hwnd = WindowNative.GetWindowHandle(this);
        bool affinityOk = SetWindowDisplayAffinity(hwnd, WDA_EXCLUDEFROMCAPTURE);
        if (!affinityOk)
        {
            Services.Diagnostics.SwitchCastDiagnostics.LogWarning(
                nameof(RegionZoomSelectorWindow),
                "SetWindowDisplayAffinity(WDA_EXCLUDEFROMCAPTURE) returned false on selection overlay.");
        }

        var windowId = Win32Interop.GetWindowIdFromWindow(hwnd);
        var appWindow = AppWindow.GetFromWindowId(windowId);
        if (appWindow is not null)
        {
            appWindow.Resize(new SizeInt32(960, 620));
            if (appWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.IsAlwaysOnTop = true;
            }

            // Center on primary/current monitor
            var displayArea = DisplayArea.GetFromWindowId(windowId, DisplayAreaFallback.Primary);
            if (displayArea is not null)
            {
                int x = displayArea.WorkArea.X + Math.Max(0, (displayArea.WorkArea.Width - 960) / 2);
                int y = displayArea.WorkArea.Y + Math.Max(0, (displayArea.WorkArea.Height - 620) / 2);
                appWindow.Move(new PointInt32(x, y));
            }
        }

        if (_initialRegion is { IsValid: true })
        {
            ResetButton.Visibility = Visibility.Visible;
        }

        UpdatePreviewImage();

        _presentationCoordinator.PropertyChanged += OnCoordinatorPropertyChanged;
        if (_captureCoordinator is not null)
        {
            _captureCoordinator.PropertyChanged += OnCaptureCoordinatorPropertyChanged;
        }

        Closed += OnWindowClosed;
    }

    public event EventHandler<ZoomRegion>? RegionApplied;
    public event EventHandler? ResetZoomRequested;

    private void UpdatePreviewImage()
    {
        ImageSource? preview = null;
        if (_presentationCoordinator.IsActiveSourcePowerPoint)
        {
            var ppt = _presentationCoordinator.CurrentPresentationSource as PowerPointSource;
            preview = ppt?.IsLiveSlideshow == true
                ? _captureCoordinator?.PreviewImageSource
                : _presentationCoordinator.PowerPointSlideImageSource;
        }
        else if (_presentationCoordinator.IsActiveSourceImage)
        {
            preview = _presentationCoordinator.DirectImageSource;
        }
        else
        {
            preview = _captureCoordinator?.PreviewImageSource;
        }

        SourcePreviewImage.Source = preview;
        if (preview is null)
        {
            FallbackSourceTitle.Text = _presentationCoordinator.CurrentPresentationSource?.Title ?? "Active Source";
            FallbackCanvasPrompt.Visibility = Visibility.Visible;
        }
        else
        {
            FallbackCanvasPrompt.Visibility = Visibility.Collapsed;
        }
    }

    private void OnPreviewStageSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!_initialRegionApplied && _initialRegion is { IsValid: true } && e.NewSize.Width > 0 && e.NewSize.Height > 0)
        {
            var bounds = GetPreviewContentBounds();
            if (bounds.Width > 10 && bounds.Height > 10)
            {
                _currentRect = new Rect(
                    bounds.X + _initialRegion.X * bounds.Width,
                    bounds.Y + _initialRegion.Y * bounds.Height,
                    Math.Max(MinSelectionDip, _initialRegion.Width * bounds.Width),
                    Math.Max(MinSelectionDip, _initialRegion.Height * bounds.Height));
                _hasSelection = true;
                _initialRegionApplied = true;
                UpdateSelectionVisuals();
            }
        }
    }

    private void OnCoordinatorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_closed) return;

        if (e.PropertyName == nameof(IPresentationCoordinator.Status) &&
            _presentationCoordinator.Status == PresentationStatus.Idle)
        {
            DispatcherQueue.TryEnqueue(Close);
            return;
        }

        if (e.PropertyName is nameof(IPresentationCoordinator.PowerPointSlideImageSource)
            or nameof(IPresentationCoordinator.DirectImageSource)
            or nameof(IPresentationCoordinator.CurrentPresentationSource))
        {
            DispatcherQueue.TryEnqueue(UpdatePreviewImage);
        }
    }

    private void OnCaptureCoordinatorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_closed) return;

        if (e.PropertyName == nameof(ICaptureCoordinator.PreviewImageSource))
        {
            DispatcherQueue.TryEnqueue(UpdatePreviewImage);
        }
    }

    private void OnRootGridKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape)
        {
            e.Handled = true;
            Close();
        }
        else if (e.Key == VirtualKey.Enter && ApplyButton.IsEnabled)
        {
            e.Handled = true;
            ApplyCurrentSelection();
        }
    }

    private void OnCancelClicked(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void OnResetClicked(object sender, RoutedEventArgs e)
    {
        ResetZoomRequested?.Invoke(this, EventArgs.Empty);
        Close();
    }

    private void OnApplyClicked(object sender, RoutedEventArgs e)
    {
        ApplyCurrentSelection();
    }

    private void ApplyCurrentSelection()
    {
        if (!_hasSelection)
        {
            return;
        }

        var bounds = GetPreviewContentBounds();
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        double nx = (_currentRect.X - bounds.X) / bounds.Width;
        double ny = (_currentRect.Y - bounds.Y) / bounds.Height;
        double nw = _currentRect.Width / bounds.Width;
        double nh = _currentRect.Height / bounds.Height;

        if (ZoomRegion.TryCreate(nx, ny, nw, nh, out var region) && region is not null)
        {
            RegionApplied?.Invoke(this, region);
            Close();
        }
    }

    private void OnCanvasPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (!e.GetCurrentPoint(SelectionCanvas).Properties.IsLeftButtonPressed)
        {
            return;
        }

        var pt = ClampToBounds(e.GetCurrentPoint(SelectionCanvas).Position, GetPreviewContentBounds());
        _dragOrigin = pt;
        _rectAtDragStart = _currentRect;
        _dragMode = HitTestDragMode(pt);

        if (_dragMode == DragMode.Create)
        {
            _currentRect = new Rect(pt.X, pt.Y, 0, 0);
            _hasSelection = false;
        }

        SelectionCanvas.CapturePointer(e.Pointer);
        UpdateSelectionVisuals();
    }

    private void OnCanvasPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        var bounds = GetPreviewContentBounds();
        var pt = ClampToBounds(e.GetCurrentPoint(SelectionCanvas).Position, bounds);

        if (_dragMode == DragMode.None)
        {
            var hoverMode = HitTestDragMode(pt);
            SelectionCanvas.SetCursorShape(GetCursorForDragMode(hoverMode));
            return;
        }

        double dx = pt.X - _dragOrigin.X;
        double dy = pt.Y - _dragOrigin.Y;

        switch (_dragMode)
        {
            case DragMode.Create:
                double cx = Math.Min(_dragOrigin.X, pt.X);
                double cy = Math.Min(_dragOrigin.Y, pt.Y);
                double cw = Math.Abs(pt.X - _dragOrigin.X);
                double ch = Math.Abs(pt.Y - _dragOrigin.Y);
                _currentRect = new Rect(cx, cy, cw, ch);
                _hasSelection = cw >= MinSelectionDip && ch >= MinSelectionDip;
                break;

            case DragMode.Move:
                double newX = Math.Clamp(_rectAtDragStart.X + dx, bounds.X, bounds.Right - _rectAtDragStart.Width);
                double newY = Math.Clamp(_rectAtDragStart.Y + dy, bounds.Y, bounds.Bottom - _rectAtDragStart.Height);
                _currentRect = new Rect(newX, newY, _rectAtDragStart.Width, _rectAtDragStart.Height);
                break;

            default:
                _currentRect = ResizeRect(_rectAtDragStart, _dragMode, dx, dy, bounds);
                break;
        }

        UpdateSelectionVisuals();
    }

    private void OnCanvasPointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (_dragMode == DragMode.None)
        {
            return;
        }

        SelectionCanvas.ReleasePointerCapture(e.Pointer);

        if (_dragMode == DragMode.Create && (_currentRect.Width < MinSelectionDip || _currentRect.Height < MinSelectionDip))
        {
            _hasSelection = false;
        }

        _dragMode = DragMode.None;
        UpdateSelectionVisuals();
    }

    private void OnCanvasPointerCanceled(object sender, PointerRoutedEventArgs e)
    {
        _dragMode = DragMode.None;
        UpdateSelectionVisuals();
    }

    private DragMode HitTestDragMode(Point p)
    {
        if (!_hasSelection)
        {
            return DragMode.Create;
        }

        const double handleRadius = 9.0;
        double left = _currentRect.X;
        double right = _currentRect.Right;
        double top = _currentRect.Y;
        double bottom = _currentRect.Bottom;
        double midX = (left + right) / 2.0;
        double midY = (top + bottom) / 2.0;

        bool Near(double a, double b) => Math.Abs(a - b) <= handleRadius;

        if (Near(p.X, left) && Near(p.Y, top)) return DragMode.ResizeTopLeft;
        if (Near(p.X, right) && Near(p.Y, top)) return DragMode.ResizeTopRight;
        if (Near(p.X, right) && Near(p.Y, bottom)) return DragMode.ResizeBottomRight;
        if (Near(p.X, left) && Near(p.Y, bottom)) return DragMode.ResizeBottomLeft;
        if (Near(p.X, midX) && Near(p.Y, top)) return DragMode.ResizeTop;
        if (Near(p.X, right) && Near(p.Y, midY)) return DragMode.ResizeRight;
        if (Near(p.X, midX) && Near(p.Y, bottom)) return DragMode.ResizeBottom;
        if (Near(p.X, left) && Near(p.Y, midY)) return DragMode.ResizeLeft;

        if (p.X >= left && p.X <= right && p.Y >= top && p.Y <= bottom)
        {
            return DragMode.Move;
        }

        return DragMode.Create;
    }

    private static InputSystemCursorShape GetCursorForDragMode(DragMode mode) => mode switch
    {
        DragMode.Move => InputSystemCursorShape.SizeAll,
        DragMode.ResizeTopLeft or DragMode.ResizeBottomRight => InputSystemCursorShape.SizeNorthwestSoutheast,
        DragMode.ResizeTopRight or DragMode.ResizeBottomLeft => InputSystemCursorShape.SizeNortheastSouthwest,
        DragMode.ResizeTop or DragMode.ResizeBottom => InputSystemCursorShape.SizeNorthSouth,
        DragMode.ResizeLeft or DragMode.ResizeRight => InputSystemCursorShape.SizeWestEast,
        _ => InputSystemCursorShape.Cross
    };

    private static Rect ResizeRect(Rect start, DragMode mode, double dx, double dy, Rect bounds)
    {
        double left = start.X;
        double top = start.Y;
        double right = start.Right;
        double bottom = start.Bottom;

        if (mode is DragMode.ResizeLeft or DragMode.ResizeTopLeft or DragMode.ResizeBottomLeft)
        {
            left = Math.Clamp(start.X + dx, bounds.X, right - MinSelectionDip);
        }
        if (mode is DragMode.ResizeRight or DragMode.ResizeTopRight or DragMode.ResizeBottomRight)
        {
            right = Math.Clamp(start.Right + dx, left + MinSelectionDip, bounds.Right);
        }
        if (mode is DragMode.ResizeTop or DragMode.ResizeTopLeft or DragMode.ResizeTopRight)
        {
            top = Math.Clamp(start.Y + dy, bounds.Y, bottom - MinSelectionDip);
        }
        if (mode is DragMode.ResizeBottom or DragMode.ResizeBottomLeft or DragMode.ResizeBottomRight)
        {
            bottom = Math.Clamp(start.Bottom + dy, top + MinSelectionDip, bounds.Bottom);
        }

        return new Rect(left, top, Math.Max(MinSelectionDip, right - left), Math.Max(MinSelectionDip, bottom - top));
    }

    private void UpdateSelectionVisuals()
    {
        bool showRect = _dragMode == DragMode.Create || _hasSelection;
        if (!showRect || _currentRect.Width <= 0 || _currentRect.Height <= 0)
        {
            SelectionRect.Visibility = Visibility.Collapsed;
            SetDimVisibility(Visibility.Collapsed);
            SetHandlesVisibility(Visibility.Collapsed);
            ApplyButton.IsEnabled = false;
            ZoomFactorPreviewText.Text = string.Empty;
            return;
        }

        Canvas.SetLeft(SelectionRect, _currentRect.X);
        Canvas.SetTop(SelectionRect, _currentRect.Y);
        SelectionRect.Width = _currentRect.Width;
        SelectionRect.Height = _currentRect.Height;
        SelectionRect.Visibility = Visibility.Visible;

        // Update dimmed exterior around selection within preview bounds
        var stageBounds = GetPreviewContentBounds();
        UpdateDimRectangles(stageBounds, _currentRect);

        if (_hasSelection)
        {
            PositionHandle(HandleTopLeft, _currentRect.X, _currentRect.Y);
            PositionHandle(HandleTop, _currentRect.X + _currentRect.Width / 2.0, _currentRect.Y);
            PositionHandle(HandleTopRight, _currentRect.Right, _currentRect.Y);
            PositionHandle(HandleRight, _currentRect.Right, _currentRect.Y + _currentRect.Height / 2.0);
            PositionHandle(HandleBottomRight, _currentRect.Right, _currentRect.Bottom);
            PositionHandle(HandleBottom, _currentRect.X + _currentRect.Width / 2.0, _currentRect.Bottom);
            PositionHandle(HandleBottomLeft, _currentRect.X, _currentRect.Bottom);
            PositionHandle(HandleLeft, _currentRect.X, _currentRect.Y + _currentRect.Height / 2.0);
            SetHandlesVisibility(Visibility.Visible);
        }
        else
        {
            SetHandlesVisibility(Visibility.Collapsed);
        }

        var bounds = GetPreviewContentBounds();
        if (_hasSelection && bounds.Width > 0 && bounds.Height > 0)
        {
            double nx = (_currentRect.X - bounds.X) / bounds.Width;
            double ny = (_currentRect.Y - bounds.Y) / bounds.Height;
            double nw = _currentRect.Width / bounds.Width;
            double nh = _currentRect.Height / bounds.Height;
            if (ZoomRegion.TryCreate(nx, ny, nw, nh, out var preview) && preview is not null)
            {
                ZoomFactorPreviewText.Text = $"~{preview.ApproximateMagnification:F1}x";
                ApplyButton.IsEnabled = true;
                return;
            }
        }

        ZoomFactorPreviewText.Text = string.Empty;
        ApplyButton.IsEnabled = false;
    }

    private static void PositionHandle(FrameworkElement handle, double centerX, double centerY)
    {
        Canvas.SetLeft(handle, centerX - handle.Width / 2.0);
        Canvas.SetTop(handle, centerY - handle.Height / 2.0);
    }

    private void UpdateDimRectangles(Rect stage, Rect sel)
    {
        double left = Math.Max(stage.X, sel.X);
        double top = Math.Max(stage.Y, sel.Y);
        double right = Math.Min(stage.Right, sel.Right);
        double bottom = Math.Min(stage.Bottom, sel.Bottom);

        // Top
        Canvas.SetLeft(DimTop, stage.X);
        Canvas.SetTop(DimTop, stage.Y);
        DimTop.Width = Math.Max(0, stage.Width);
        DimTop.Height = Math.Max(0, top - stage.Y);

        // Bottom
        Canvas.SetLeft(DimBottom, stage.X);
        Canvas.SetTop(DimBottom, bottom);
        DimBottom.Width = Math.Max(0, stage.Width);
        DimBottom.Height = Math.Max(0, stage.Bottom - bottom);

        // Left
        Canvas.SetLeft(DimLeft, stage.X);
        Canvas.SetTop(DimLeft, top);
        DimLeft.Width = Math.Max(0, left - stage.X);
        DimLeft.Height = Math.Max(0, bottom - top);

        // Right
        Canvas.SetLeft(DimRight, right);
        Canvas.SetTop(DimRight, top);
        DimRight.Width = Math.Max(0, stage.Right - right);
        DimRight.Height = Math.Max(0, bottom - top);

        SetDimVisibility(Visibility.Visible);
    }

    private void SetDimVisibility(Visibility visibility)
    {
        DimTop.Visibility = visibility;
        DimBottom.Visibility = visibility;
        DimLeft.Visibility = visibility;
        DimRight.Visibility = visibility;
    }

    private void SetHandlesVisibility(Visibility visibility)
    {
        HandleTopLeft.Visibility = visibility;
        HandleTop.Visibility = visibility;
        HandleTopRight.Visibility = visibility;
        HandleRight.Visibility = visibility;
        HandleBottomRight.Visibility = visibility;
        HandleBottom.Visibility = visibility;
        HandleBottomLeft.Visibility = visibility;
        HandleLeft.Visibility = visibility;
    }

    private static Point ClampToBounds(Point p, Rect bounds)
    {
        return new Point(
            Math.Clamp(p.X, bounds.X, bounds.Right),
            Math.Clamp(p.Y, bounds.Y, bounds.Bottom));
    }

    private Rect GetPreviewContentBounds()
    {
        double canvasW = SelectionCanvas.ActualWidth;
        double canvasH = SelectionCanvas.ActualHeight;
        if (canvasW <= 0 || canvasH <= 0)
        {
            return new Rect(0, 0, 1, 1);
        }

        if (SourcePreviewImage.Source is not null &&
            SourcePreviewImage.ActualWidth > 0 &&
            SourcePreviewImage.ActualHeight > 0)
        {
            double x = Math.Max(0, (canvasW - SourcePreviewImage.ActualWidth) / 2.0);
            double y = Math.Max(0, (canvasH - SourcePreviewImage.ActualHeight) / 2.0);
            return new Rect(x, y, SourcePreviewImage.ActualWidth, SourcePreviewImage.ActualHeight);
        }

        // Default 16:9 stage bounds when no static/preview bitmap is available
        double scale = Math.Min(canvasW / 16.0, canvasH / 9.0);
        double w = 16.0 * scale;
        double h = 9.0 * scale;
        return new Rect((canvasW - w) / 2.0, (canvasH - h) / 2.0, w, h);
    }

    private void OnWindowClosed(object sender, WindowEventArgs args)
    {
        _closed = true;
        _presentationCoordinator.PropertyChanged -= OnCoordinatorPropertyChanged;
        if (_captureCoordinator is not null)
        {
            _captureCoordinator.PropertyChanged -= OnCaptureCoordinatorPropertyChanged;
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);
}

public sealed class CrosshairCanvas : Canvas
{
    public CrosshairCanvas()
    {
        ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.Cross);
    }

    public void SetCursorShape(InputSystemCursorShape shape)
    {
        ProtectedCursor = InputSystemCursor.Create(shape);
    }
}
