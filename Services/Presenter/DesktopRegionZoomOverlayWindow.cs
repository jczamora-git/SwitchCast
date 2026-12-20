using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using SwitchCast.Models;
using SwitchCast.Services.Diagnostics;

namespace SwitchCast.Services.Presenter;

/// <summary>
/// Native Win32 layered transparent desktop selection overlay for Region Zoom.
/// Mirrors DesktopAnnotationOverlayWindow:
/// - Excluded from capture via WDA_EXCLUDEFROMCAPTURE (never visible to audience).
/// - Uses WS_EX_NOACTIVATE so it never steals focus from the presenter's desktop app.
/// - Interactive mode (Select/Edit) intercepts mouse input to draw, move, and resize
///   an orange selection rectangle with 8 handles and a dimmed exterior.
/// - Hidden / WS_EX_TRANSPARENT immediately on Apply, Lock, Cancel, or Esc so the
///   presenter retains full normal mouse/keyboard interaction with the desktop.
/// </summary>
public sealed class DesktopRegionZoomOverlayWindow : IDisposable
{
    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_SHOWWINDOW = 0x0040;
    private const uint SWP_FRAMECHANGED = 0x0020;
    private const int SW_HIDE = 0;

    private const int WS_POPUP = unchecked((int)0x80000000);
    private const int WS_EX_TOPMOST = 0x00000008;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const int WS_EX_LAYERED = 0x00080000;
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int GWL_EXSTYLE = -20;

    private const uint WM_DESTROY = 0x0002;
    private const uint WM_PAINT = 0x000F;
    private const uint WM_ERASEBKGND = 0x0014;
    private const uint WM_SETCURSOR = 0x0020;
    private const uint WM_MOUSEACTIVATE = 0x0021;
    private const uint WM_NCHITTEST = 0x0084;
    private const uint WM_MOUSEMOVE = 0x0200;
    private const uint WM_LBUTTONDOWN = 0x0201;
    private const uint WM_LBUTTONUP = 0x0202;
    private const uint WM_RBUTTONUP = 0x0205;
    private const uint WM_CAPTURECHANGED = 0x0215;
    private const uint WM_HOTKEY = 0x0312;

    private const int MA_NOACTIVATE = 3;
    private const int HTTRANSPARENT = -1;
    private const int HTCLIENT = 1;
    private const int ESC_HOTKEY_ID = 0x5A4D;   // 'ZM' for SwitchCast Zoom Cancel
    private const int ENTER_HOTKEY_ID = 0x5A4E; // 'ZN' for SwitchCast Zoom Apply

    private const uint WDA_EXCLUDEFROMCAPTURE = 0x00000011;
    private const uint ULW_ALPHA = 0x00000002;
    private const byte AC_SRC_OVER = 0x00;
    private const byte AC_SRC_ALPHA = 0x01;

    private const double MinSelectionPixels = 24.0;
    private const double HandleRadius = 9.0;
    private const float HandleSize = 10.0f;

    private const string WindowClassName = "SwitchCast_RegionZoomOverlay";

    private static readonly ConcurrentDictionary<IntPtr, DesktopRegionZoomOverlayWindow> s_instances = new();
    private static readonly WNDPROC s_staticWndProc = StaticWndProc;
    private static ushort _atom;
    private static nuint s_gdiplusToken;
    private static int s_gdiplusRefCount;
    private static readonly object s_gdiplusLock = new();

    private static IntPtr s_arrowCursor;
    private static IntPtr s_crossCursor;
    private static IntPtr s_sizeAllCursor;
    private static IntPtr s_sizeNsCursor;
    private static IntPtr s_sizeWeCursor;
    private static IntPtr s_sizeNwSeCursor;
    private static IntPtr s_sizeNeSwCursor;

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

    private readonly Func<int, int, bool> _isPointInPresenterWindow;
    private readonly Action<ZoomRegion?> _onPendingRegionChanged;
    private readonly Action _onCancelRequested;
    private readonly Action? _onApplyRequested;
    private readonly Action? _onReassertToolbarZOrder;

    private IntPtr _hwnd = IntPtr.Zero;
    private bool _gdiplusInitialized;
    private bool _captureExcluded;
    private bool _isInteractive;
    private bool _isPassiveVisible;
    private bool _escHotkeyRegistered;
    private bool _enterHotkeyRegistered;
    private bool _disposed;

    private int _x;
    private int _y;
    private int _width = 1;
    private int _height = 1;

    private DragMode _dragMode = DragMode.None;
    private DragMode _hoverMode = DragMode.Create;
    private int _dragStartX;
    private int _dragStartY;
    private RECTD _rectAtDragStart;
    private RECTD _selectionRect;
    private bool _hasSelection;

    private struct RECTD
    {
        public double Left;
        public double Top;
        public double Right;
        public double Bottom;
        public double Width => Math.Max(0.0, Right - Left);
        public double Height => Math.Max(0.0, Bottom - Top);
    }

    public IntPtr Handle => _hwnd;
    public bool IsCaptureExcluded => _captureExcluded;
    public bool IsInteractive => _isInteractive;
    public bool IsPassiveVisible => _isPassiveVisible;
    public bool HasSelection => _hasSelection;

    public DesktopRegionZoomOverlayWindow(
        Func<int, int, bool> isPointInPresenterWindow,
        Action<ZoomRegion?> onPendingRegionChanged,
        Action onCancelRequested,
        Action? onApplyRequested = null,
        Action? onReassertToolbarZOrder = null)
    {
        _isPointInPresenterWindow = isPointInPresenterWindow ?? throw new ArgumentNullException(nameof(isPointInPresenterWindow));
        _onPendingRegionChanged = onPendingRegionChanged ?? throw new ArgumentNullException(nameof(onPendingRegionChanged));
        _onCancelRequested = onCancelRequested ?? throw new ArgumentNullException(nameof(onCancelRequested));
        _onApplyRequested = onApplyRequested;
        _onReassertToolbarZOrder = onReassertToolbarZOrder;

        InitGdiplus();
        RegisterAndCreateWindow();
    }

    private void InitGdiplus()
    {
        lock (s_gdiplusLock)
        {
            try
            {
                if (s_gdiplusRefCount == 0)
                {
                    var input = GdiplusStartupInput.Default;
                    int status = GdiplusStartup(out s_gdiplusToken, ref input, out _);
                    _gdiplusInitialized = (status == 0);
                }
                else
                {
                    _gdiplusInitialized = true;
                }

                if (_gdiplusInitialized)
                {
                    s_gdiplusRefCount++;
                }
            }
            catch (Exception ex)
            {
                _gdiplusInitialized = false;
                SwitchCastDiagnostics.LogWarning(nameof(DesktopRegionZoomOverlayWindow), $"GDI+ startup failed: {ex.Message}");
            }
        }
    }

    private void EnsureCursors()
    {
        if (s_arrowCursor == IntPtr.Zero) s_arrowCursor = LoadCursor(IntPtr.Zero, 32512);
        if (s_crossCursor == IntPtr.Zero) s_crossCursor = LoadCursor(IntPtr.Zero, 32515);
        if (s_sizeAllCursor == IntPtr.Zero) s_sizeAllCursor = LoadCursor(IntPtr.Zero, 32646);
        if (s_sizeNsCursor == IntPtr.Zero) s_sizeNsCursor = LoadCursor(IntPtr.Zero, 32645);
        if (s_sizeWeCursor == IntPtr.Zero) s_sizeWeCursor = LoadCursor(IntPtr.Zero, 32644);
        if (s_sizeNwSeCursor == IntPtr.Zero) s_sizeNwSeCursor = LoadCursor(IntPtr.Zero, 32642);
        if (s_sizeNeSwCursor == IntPtr.Zero) s_sizeNeSwCursor = LoadCursor(IntPtr.Zero, 32643);
    }

    private void RegisterAndCreateWindow()
    {
        var hInstance = GetModuleHandle(null);
        EnsureCursors();

        if (_atom == 0)
        {
            var wcx = new WNDCLASSEX
            {
                cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
                style = 0x0003,
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(s_staticWndProc),
                hInstance = hInstance,
                hCursor = s_crossCursor,
                lpszClassName = WindowClassName
            };

            _atom = RegisterClassEx(ref wcx);
        }

        // Start click-through and hidden
        int exStyle = WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_LAYERED | WS_EX_TRANSPARENT;

        _hwnd = CreateWindowEx(
            exStyle,
            WindowClassName,
            "SwitchCastRegionZoomOverlay",
            WS_POPUP,
            0, 0, 100, 100,
            IntPtr.Zero,
            IntPtr.Zero,
            hInstance,
            IntPtr.Zero);

        if (_hwnd != IntPtr.Zero)
        {
            s_instances[_hwnd] = this;
            _captureExcluded = SetWindowDisplayAffinity(_hwnd, WDA_EXCLUDEFROMCAPTURE);
            if (!_captureExcluded)
            {
                SwitchCastDiagnostics.LogWarning(
                    nameof(DesktopRegionZoomOverlayWindow),
                    "SetWindowDisplayAffinity(WDA_EXCLUDEFROMCAPTURE) returned false. Refusing to display unsafe overlay over captured content.");
            }
        }
    }

    /// <summary>
    /// Opens the interactive selection overlay over the given physical screen rectangle.
    /// Returns false if capture exclusion is unavailable so caller can fall back to RegionZoomSelectorWindow.
    /// </summary>
    public bool BeginSelection(int x, int y, int width, int height, ZoomRegion? initialRegion)
    {
        if (_disposed || _hwnd == IntPtr.Zero || !_captureExcluded || width <= 0 || height <= 0)
        {
            return false;
        }

        _x = x;
        _y = y;
        _width = Math.Max(1, width);
        _height = Math.Max(1, height);

        if (initialRegion is { IsValid: true })
        {
            _selectionRect = new RECTD
            {
                Left = initialRegion.X * _width,
                Top = initialRegion.Y * _height,
                Right = (initialRegion.X + initialRegion.Width) * _width,
                Bottom = (initialRegion.Y + initialRegion.Height) * _height
            };
            _hasSelection = true;
        }
        else
        {
            _hasSelection = false;
            _selectionRect = default;
        }

        _dragMode = DragMode.None;
        _isInteractive = true;
        _isPassiveVisible = false;

        int exStyle = GetWindowLong(_hwnd, GWL_EXSTYLE);
        SetWindowLong(_hwnd, GWL_EXSTYLE, exStyle & ~WS_EX_TRANSPARENT);

        if (!_escHotkeyRegistered)
        {
            _escHotkeyRegistered = RegisterHotKey(_hwnd, ESC_HOTKEY_ID, 0, 0x1B /* VK_ESCAPE */);
        }
        if (!_enterHotkeyRegistered && _onApplyRequested is not null)
        {
            _enterHotkeyRegistered = RegisterHotKey(_hwnd, ENTER_HOTKEY_ID, 0, 0x0D /* VK_RETURN */);
        }

        SetWindowPos(_hwnd, HWND_TOPMOST, _x, _y, _width, _height, SWP_NOACTIVATE | SWP_SHOWWINDOW | SWP_FRAMECHANGED);
        _onReassertToolbarZOrder?.Invoke();
        Redraw();
        SwitchCastDiagnostics.LogInfo(
            nameof(DesktopRegionZoomOverlayWindow),
            $"BeginSelection shown | HWND=0x{_hwnd:X} | Bounds=({_x},{_y},{_width}x{_height}) | HasInitial={_hasSelection} | EscHotkey={_escHotkeyRegistered} | EnterHotkey={_enterHotkeyRegistered}");
        return true;
    }

    /// <summary>
    /// Updates the overlay bounds while tracking a moving/resizing live window or display.
    /// Preserves the normalized selection rectangle proportionally.
    /// Works in both interactive selection mode and passive applied mode.
    /// </summary>
    public void UpdateBounds(int x, int y, int width, int height)
    {
        if (_disposed || _hwnd == IntPtr.Zero || (!_isInteractive && !_isPassiveVisible) || width <= 0 || height <= 0)
        {
            return;
        }

        if (_x == x && _y == y && _width == width && _height == height)
        {
            return;
        }

        double normL = _width > 0 ? _selectionRect.Left / _width : 0;
        double normT = _height > 0 ? _selectionRect.Top / _height : 0;
        double normR = _width > 0 ? _selectionRect.Right / _width : 0;
        double normB = _height > 0 ? _selectionRect.Bottom / _height : 0;

        _x = x;
        _y = y;
        _width = Math.Max(1, width);
        _height = Math.Max(1, height);

        if (_hasSelection)
        {
            _selectionRect = new RECTD
            {
                Left = normL * _width,
                Top = normT * _height,
                Right = normR * _width,
                Bottom = normB * _height
            };
        }

        SetWindowPos(_hwnd, HWND_TOPMOST, _x, _y, _width, _height, SWP_NOACTIVATE | SWP_SHOWWINDOW);
        _onReassertToolbarZOrder?.Invoke();
        Redraw();
    }

    /// <summary>
    /// Ends interactive editing/selection and transitions the overlay into passive click-through mode
    /// displaying the applied region outline and dimmed exterior without resize handles.
    /// </summary>
    public bool ShowAppliedRegion(int x, int y, int width, int height, ZoomRegion appliedRegion)
    {
        if (_disposed || _hwnd == IntPtr.Zero || !_captureExcluded || appliedRegion is not { IsValid: true } || width <= 0 || height <= 0)
        {
            return false;
        }

        EndInteractiveSelection();

        _x = x;
        _y = y;
        _width = Math.Max(1, width);
        _height = Math.Max(1, height);
        _selectionRect = new RECTD
        {
            Left = appliedRegion.X * _width,
            Top = appliedRegion.Y * _height,
            Right = (appliedRegion.X + appliedRegion.Width) * _width,
            Bottom = (appliedRegion.Y + appliedRegion.Height) * _height
        };
        _hasSelection = true;
        _isInteractive = false;
        _isPassiveVisible = true;

        int exStyle = GetWindowLong(_hwnd, GWL_EXSTYLE);
        SetWindowLong(_hwnd, GWL_EXSTYLE, exStyle | WS_EX_TRANSPARENT);
        SetWindowPos(_hwnd, HWND_TOPMOST, _x, _y, _width, _height, SWP_NOACTIVATE | SWP_SHOWWINDOW | SWP_FRAMECHANGED);
        _onReassertToolbarZOrder?.Invoke();
        Redraw();
        return true;
    }

    /// <summary>
    /// Temporarily hides the passive applied overlay (e.g., when another app is focused or source is minimized)
    /// without clearing the applied zoom state.
    /// </summary>
    public void HideAppliedRegion()
    {
        if (_disposed || _hwnd == IntPtr.Zero || _isInteractive)
        {
            return;
        }

        if (_isPassiveVisible)
        {
            _isPassiveVisible = false;
            ShowWindow(_hwnd, SW_HIDE);
        }
    }

    /// <summary>
    /// Releases mouse capture and hotkeys, restores WS_EX_TRANSPARENT click-through, without hiding passive visual.
    /// </summary>
    public void EndInteractiveSelection()
    {
        if (_disposed || _hwnd == IntPtr.Zero)
        {
            return;
        }

        if (_dragMode != DragMode.None)
        {
            try { ReleaseCapture(); } catch { }
            _dragMode = DragMode.None;
        }

        _isInteractive = false;

        int exStyle = GetWindowLong(_hwnd, GWL_EXSTYLE);
        SetWindowLong(_hwnd, GWL_EXSTYLE, exStyle | WS_EX_TRANSPARENT);

        if (_escHotkeyRegistered)
        {
            UnregisterHotKey(_hwnd, ESC_HOTKEY_ID);
            _escHotkeyRegistered = false;
        }
        if (_enterHotkeyRegistered)
        {
            UnregisterHotKey(_hwnd, ENTER_HOTKEY_ID);
            _enterHotkeyRegistered = false;
        }

        SetWindowPos(_hwnd, IntPtr.Zero, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_FRAMECHANGED);
    }

    /// <summary>
    /// Deactivates and hides the overlay completely so normal desktop mouse and keyboard input passes through.
    /// </summary>
    public void EndSelectionAndHide()
    {
        if (_disposed || _hwnd == IntPtr.Zero)
        {
            return;
        }

        EndInteractiveSelection();
        _isPassiveVisible = false;
        ShowWindow(_hwnd, SW_HIDE);
    }

    private void Redraw()
    {
        if (_disposed || _hwnd == IntPtr.Zero || !_gdiplusInitialized || _width <= 0 || _height <= 0 || (!_isInteractive && !_isPassiveVisible))
        {
            return;
        }

        var hdcMem = CreateCompatibleDC(IntPtr.Zero);
        if (hdcMem == IntPtr.Zero) return;

        var bmi = new BITMAPINFO();
        bmi.bmiHeader.biSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>();
        bmi.bmiHeader.biWidth = _width;
        bmi.bmiHeader.biHeight = -_height; // Top-down DIB
        bmi.bmiHeader.biPlanes = 1;
        bmi.bmiHeader.biBitCount = 32;
        bmi.bmiHeader.biCompression = 0;

        var hBmp = CreateDIBSection(hdcMem, ref bmi, 0, out IntPtr pBits, IntPtr.Zero, 0);
        if (hBmp != IntPtr.Zero && pBits != IntPtr.Zero)
        {
            var hOldBmp = SelectObject(hdcMem, hBmp);

            int status = GdipCreateBitmapFromScan0(_width, _height, _width * 4, 0x000E200B /* PixelFormat32bppPARGB */, pBits, out IntPtr pGdiBitmap);
            if (status == 0)
            {
                GdipGetImageGraphicsContext(pGdiBitmap, out IntPtr pGraphics);
                GdipSetSmoothingMode(pGraphics, 2);

                // Subtle dimmed scrim with alpha > 0 so DWM hit-testing intercepts all drags across the source
                if (_hasSelection || _dragMode == DragMode.Create)
                {
                    GdipGraphicsClear(pGraphics, 0x01000000u);

                    float sl = (float)Math.Clamp(_selectionRect.Left, 0, _width);
                    float st = (float)Math.Clamp(_selectionRect.Top, 0, _height);
                    float sr = (float)Math.Clamp(_selectionRect.Right, sl, _width);
                    float sb = (float)Math.Clamp(_selectionRect.Bottom, st, _height);
                    float sw = sr - sl;
                    float sh = sb - st;

                    // Draw 4-quadrant dimmed exterior around selection
                    if (GdipCreateSolidFill(_isInteractive ? 0x77000000u : 0x5A000000u, out IntPtr dimBrush) == 0)
                    {
                        if (st > 0) GdipFillRectangle(pGraphics, dimBrush, 0, 0, _width, st);
                        if (sb < _height) GdipFillRectangle(pGraphics, dimBrush, 0, sb, _width, _height - sb);
                        if (sl > 0 && sh > 0) GdipFillRectangle(pGraphics, dimBrush, 0, st, sl, sh);
                        if (sr < _width && sh > 0) GdipFillRectangle(pGraphics, dimBrush, sr, st, _width - sr, sh);
                        GdipDeleteBrush(dimBrush);
                    }

                    // Subtle orange interior tint (interactive mode only)
                    if (_isInteractive && sw > 0 && sh > 0 && GdipCreateSolidFill(0x18FF7A59u, out IntPtr tintBrush) == 0)
                    {
                        GdipFillRectangle(pGraphics, tintBrush, sl, st, sw, sh);
                        GdipDeleteBrush(tintBrush);
                    }

                    // Orange selection border
                    if (sw > 0 && sh > 0 && GdipCreatePen1(0xFFFF7A59u, _isInteractive ? 2.5f : 2.0f, 2, out IntPtr borderPen) == 0)
                    {
                        GdipDrawRectangle(pGraphics, borderPen, sl, st, sw, sh);
                        GdipDeletePen(borderPen);
                    }

                    // 8 white/orange resize handles (interactive mode only)
                    if (_isInteractive && _hasSelection && sw >= MinSelectionPixels && sh >= MinSelectionPixels)
                    {
                        float midX = sl + sw / 2f;
                        float midY = st + sh / 2f;
                        DrawHandle(pGraphics, sl, st);
                        DrawHandle(pGraphics, midX, st);
                        DrawHandle(pGraphics, sr, st);
                        DrawHandle(pGraphics, sr, midY);
                        DrawHandle(pGraphics, sr, sb);
                        DrawHandle(pGraphics, midX, sb);
                        DrawHandle(pGraphics, sl, sb);
                        DrawHandle(pGraphics, sl, midY);
                    }
                }
                else
                {
                    // Light translucent veil showing interactive crosshair selection is armed
                    GdipGraphicsClear(pGraphics, 0x33000000u);
                }

                GdipDeleteGraphics(pGraphics);
                GdipDisposeImage(pGdiBitmap);
            }

            var ptDst = new POINT { X = _x, Y = _y };
            var sizeDst = new SIZE { cx = _width, cy = _height };
            var ptSrc = new POINT { X = 0, Y = 0 };
            var blend = new BLENDFUNCTION
            {
                BlendOp = AC_SRC_OVER,
                BlendFlags = 0,
                SourceConstantAlpha = 255,
                AlphaFormat = AC_SRC_ALPHA
            };

            UpdateLayeredWindow(_hwnd, IntPtr.Zero, ref ptDst, ref sizeDst, hdcMem, ref ptSrc, 0, ref blend, ULW_ALPHA);

            SelectObject(hdcMem, hOldBmp);
            DeleteObject(hBmp);
        }

        DeleteDC(hdcMem);
    }

    private static void DrawHandle(IntPtr pGraphics, float cx, float cy)
    {
        float half = HandleSize / 2f;
        if (GdipCreateSolidFill(0xFFFFFFFFu, out IntPtr fill) == 0)
        {
            GdipFillRectangle(pGraphics, fill, cx - half, cy - half, HandleSize, HandleSize);
            GdipDeleteBrush(fill);
        }
        if (GdipCreatePen1(0xFFFF7A59u, 1.5f, 2, out IntPtr pen) == 0)
        {
            GdipDrawRectangle(pGraphics, pen, cx - half, cy - half, HandleSize, HandleSize);
            GdipDeletePen(pen);
        }
    }

    private DragMode HitTestDragMode(int localX, int localY)
    {
        if (!_hasSelection)
        {
            return DragMode.Create;
        }

        double l = _selectionRect.Left;
        double r = _selectionRect.Right;
        double t = _selectionRect.Top;
        double b = _selectionRect.Bottom;
        double mx = (l + r) / 2.0;
        double my = (t + b) / 2.0;

        bool Near(double a, double c) => Math.Abs(a - c) <= HandleRadius;

        if (Near(localX, l) && Near(localY, t)) return DragMode.ResizeTopLeft;
        if (Near(localX, r) && Near(localY, t)) return DragMode.ResizeTopRight;
        if (Near(localX, r) && Near(localY, b)) return DragMode.ResizeBottomRight;
        if (Near(localX, l) && Near(localY, b)) return DragMode.ResizeBottomLeft;
        if (Near(localX, mx) && Near(localY, t)) return DragMode.ResizeTop;
        if (Near(localX, r) && Near(localY, my)) return DragMode.ResizeRight;
        if (Near(localX, mx) && Near(localY, b)) return DragMode.ResizeBottom;
        if (Near(localX, l) && Near(localY, my)) return DragMode.ResizeLeft;

        if (localX >= l && localX <= r && localY >= t && localY <= b)
        {
            return DragMode.Move;
        }

        return DragMode.Create;
    }

    private IntPtr GetCursorHandle(DragMode mode) => mode switch
    {
        DragMode.Move => s_sizeAllCursor,
        DragMode.ResizeTopLeft or DragMode.ResizeBottomRight => s_sizeNwSeCursor,
        DragMode.ResizeTopRight or DragMode.ResizeBottomLeft => s_sizeNeSwCursor,
        DragMode.ResizeTop or DragMode.ResizeBottom => s_sizeNsCursor,
        DragMode.ResizeLeft or DragMode.ResizeRight => s_sizeWeCursor,
        _ => s_crossCursor
    };

    private ZoomRegion? BuildNormalizedRegion()
    {
        if (!_hasSelection || _width <= 0 || _height <= 0)
        {
            return null;
        }

        double nx = _selectionRect.Left / _width;
        double ny = _selectionRect.Top / _height;
        double nw = _selectionRect.Width / _width;
        double nh = _selectionRect.Height / _height;

        return ZoomRegion.TryCreate(nx, ny, nw, nh, out var region) ? region : null;
    }

    private IntPtr WndProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam)
    {
        switch (uMsg)
        {
            case WM_MOUSEACTIVATE:
                return (IntPtr)MA_NOACTIVATE;

            case WM_NCHITTEST:
                if (_isInteractive)
                {
                    int screenX = (short)(lParam.ToInt32() & 0xFFFF);
                    int screenY = (short)((lParam.ToInt32() >> 16) & 0xFFFF);
                    if (_isPointInPresenterWindow(screenX, screenY))
                    {
                        return (IntPtr)HTTRANSPARENT;
                    }
                    return (IntPtr)HTCLIENT;
                }
                return (IntPtr)HTTRANSPARENT;

            case WM_SETCURSOR:
                if (_isInteractive)
                {
                    var cursor = GetCursorHandle(_dragMode != DragMode.None ? _dragMode : _hoverMode);
                    SetCursor(cursor != IntPtr.Zero ? cursor : s_arrowCursor);
                    return (IntPtr)1;
                }
                break;

            case WM_HOTKEY:
                if (wParam == (IntPtr)ESC_HOTKEY_ID)
                {
                    _onCancelRequested?.Invoke();
                    return IntPtr.Zero;
                }
                if (wParam == (IntPtr)ENTER_HOTKEY_ID && _hasSelection)
                {
                    var pending = BuildNormalizedRegion();
                    if (pending is not null)
                    {
                        _onPendingRegionChanged?.Invoke(pending);
                        _onApplyRequested?.Invoke();
                    }
                    return IntPtr.Zero;
                }
                break;

            case WM_RBUTTONUP:
                if (_isInteractive)
                {
                    _onCancelRequested?.Invoke();
                    return IntPtr.Zero;
                }
                break;

            case WM_LBUTTONDOWN:
                if (_isInteractive)
                {
                    int lx = Math.Clamp((short)(lParam.ToInt32() & 0xFFFF), 0, _width);
                    int ly = Math.Clamp((short)((lParam.ToInt32() >> 16) & 0xFFFF), 0, _height);

                    _dragStartX = lx;
                    _dragStartY = ly;
                    _rectAtDragStart = _selectionRect;
                    _dragMode = HitTestDragMode(lx, ly);

                    if (_dragMode == DragMode.Create)
                    {
                        _selectionRect = new RECTD { Left = lx, Top = ly, Right = lx, Bottom = ly };
                        _hasSelection = false;
                    }

                    SetCapture(hWnd);
                    Redraw();
                    SwitchCastDiagnostics.LogInfo(
                        nameof(DesktopRegionZoomOverlayWindow),
                        $"Selection started | Mode={_dragMode} | Pt=({lx},{ly})");
                    return IntPtr.Zero;
                }
                break;

            case WM_MOUSEMOVE:
                if (_isInteractive)
                {
                    int lx = Math.Clamp((short)(lParam.ToInt32() & 0xFFFF), 0, _width);
                    int ly = Math.Clamp((short)((lParam.ToInt32() >> 16) & 0xFFFF), 0, _height);

                    if (_dragMode == DragMode.None)
                    {
                        _hoverMode = HitTestDragMode(lx, ly);
                        var cursor = GetCursorHandle(_hoverMode);
                        SetCursor(cursor != IntPtr.Zero ? cursor : s_arrowCursor);
                        return IntPtr.Zero;
                    }

                    double dx = lx - _dragStartX;
                    double dy = ly - _dragStartY;

                    switch (_dragMode)
                    {
                        case DragMode.Create:
                            _selectionRect = new RECTD
                            {
                                Left = Math.Min(_dragStartX, lx),
                                Top = Math.Min(_dragStartY, ly),
                                Right = Math.Max(_dragStartX, lx),
                                Bottom = Math.Max(_dragStartY, ly)
                            };
                            _hasSelection = _selectionRect.Width >= MinSelectionPixels && _selectionRect.Height >= MinSelectionPixels;
                            break;

                        case DragMode.Move:
                            double w = _rectAtDragStart.Width;
                            double h = _rectAtDragStart.Height;
                            double nl = Math.Clamp(_rectAtDragStart.Left + dx, 0, Math.Max(0, _width - w));
                            double nt = Math.Clamp(_rectAtDragStart.Top + dy, 0, Math.Max(0, _height - h));
                            _selectionRect = new RECTD { Left = nl, Top = nt, Right = nl + w, Bottom = nt + h };
                            break;

                        default:
                            double l = _rectAtDragStart.Left;
                            double t = _rectAtDragStart.Top;
                            double r = _rectAtDragStart.Right;
                            double b = _rectAtDragStart.Bottom;

                            if (_dragMode is DragMode.ResizeLeft or DragMode.ResizeTopLeft or DragMode.ResizeBottomLeft)
                                l = Math.Clamp(_rectAtDragStart.Left + dx, 0, r - MinSelectionPixels);
                            if (_dragMode is DragMode.ResizeRight or DragMode.ResizeTopRight or DragMode.ResizeBottomRight)
                                r = Math.Clamp(_rectAtDragStart.Right + dx, l + MinSelectionPixels, _width);
                            if (_dragMode is DragMode.ResizeTop or DragMode.ResizeTopLeft or DragMode.ResizeTopRight)
                                t = Math.Clamp(_rectAtDragStart.Top + dy, 0, b - MinSelectionPixels);
                            if (_dragMode is DragMode.ResizeBottom or DragMode.ResizeBottomLeft or DragMode.ResizeBottomRight)
                                b = Math.Clamp(_rectAtDragStart.Bottom + dy, t + MinSelectionPixels, _height);

                            _selectionRect = new RECTD { Left = l, Top = t, Right = r, Bottom = b };
                            break;
                    }

                    Redraw();
                    return IntPtr.Zero;
                }
                break;

            case WM_LBUTTONUP:
                if (_isInteractive && _dragMode != DragMode.None)
                {
                    ReleaseCapture();

                    if (_dragMode == DragMode.Create &&
                        (_selectionRect.Width < MinSelectionPixels || _selectionRect.Height < MinSelectionPixels))
                    {
                        _hasSelection = false;
                    }

                    _dragMode = DragMode.None;
                    Redraw();
                    var region = BuildNormalizedRegion();
                    SwitchCastDiagnostics.LogInfo(
                        nameof(DesktopRegionZoomOverlayWindow),
                        region is not null
                            ? $"Selection completed (valid) | X={region.X:F3} Y={region.Y:F3} W={region.Width:F3} H={region.Height:F3}"
                            : "Selection completed (invalid/too small)");
                    _onPendingRegionChanged?.Invoke(region);
                    return IntPtr.Zero;
                }
                break;

            case WM_CAPTURECHANGED:
                if (_isInteractive && _dragMode != DragMode.None)
                {
                    _dragMode = DragMode.None;
                    Redraw();
                    _onPendingRegionChanged?.Invoke(BuildNormalizedRegion());
                }
                return IntPtr.Zero;

            case WM_ERASEBKGND:
                return (IntPtr)1;

            case WM_PAINT:
                BeginPaint(hWnd, out PAINTSTRUCT ps);
                EndPaint(hWnd, ref ps);
                return IntPtr.Zero;

            case WM_DESTROY:
                s_instances.TryRemove(hWnd, out _);
                _hwnd = IntPtr.Zero;
                return IntPtr.Zero;
        }

        return DefWindowProc(hWnd, uMsg, wParam, lParam);
    }

    private static IntPtr StaticWndProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam)
    {
        if (s_instances.TryGetValue(hWnd, out var instance))
        {
            return instance.WndProc(hWnd, uMsg, wParam, lParam);
        }
        return DefWindowProc(hWnd, uMsg, wParam, lParam);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (_escHotkeyRegistered && _hwnd != IntPtr.Zero)
        {
            UnregisterHotKey(_hwnd, ESC_HOTKEY_ID);
            _escHotkeyRegistered = false;
        }
        if (_enterHotkeyRegistered && _hwnd != IntPtr.Zero)
        {
            UnregisterHotKey(_hwnd, ENTER_HOTKEY_ID);
            _enterHotkeyRegistered = false;
        }

        if (_hwnd != IntPtr.Zero)
        {
            s_instances.TryRemove(_hwnd, out _);
            DestroyWindow(_hwnd);
            _hwnd = IntPtr.Zero;
        }

        if (_gdiplusInitialized)
        {
            lock (s_gdiplusLock)
            {
                s_gdiplusRefCount--;
                if (s_gdiplusRefCount <= 0)
                {
                    s_gdiplusRefCount = 0;
                    try { GdiplusShutdown(s_gdiplusToken); } catch { }
                }
            }
            _gdiplusInitialized = false;
        }
    }

    #region Native Interop

    private delegate IntPtr WNDPROC(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WNDCLASSEX
    {
        public uint cbSize;
        public uint style;
        public IntPtr lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        public string? lpszMenuName;
        public string lpszClassName;
        public IntPtr hIconSm;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X; public int Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct SIZE { public int cx; public int cy; }

    [StructLayout(LayoutKind.Sequential)]
    private struct BLENDFUNCTION
    {
        public byte BlendOp;
        public byte BlendFlags;
        public byte SourceConstantAlpha;
        public byte AlphaFormat;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public uint biSize;
        public int biWidth;
        public int biHeight;
        public ushort biPlanes;
        public ushort biBitCount;
        public uint biCompression;
        public uint biSizeImage;
        public int biXPelsPerMeter;
        public int biYPelsPerMeter;
        public uint biClrUsed;
        public uint biClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFO
    {
        public BITMAPINFOHEADER bmiHeader;
        public uint bmiColors;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PAINTSTRUCT
    {
        public IntPtr hdc;
        public bool fErase;
        public int rcLeft, rcTop, rcRight, rcBottom;
        public bool fRestore;
        public bool fIncUpdate;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
        public byte[] rgbReserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct GdiplusStartupInput
    {
        public uint GdiplusVersion;
        public IntPtr DebugEventCallback;
        public bool SuppressBackgroundThread;
        public bool SuppressExternalCodecs;

        public static GdiplusStartupInput Default => new() { GdiplusVersion = 1 };
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ushort RegisterClassEx(ref WNDCLASSEX lpwcx);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowEx(
        int dwExStyle, string lpClassName, string lpWindowName, int dwStyle,
        int x, int y, int nWidth, int nHeight,
        IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr DefWindowProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll")]
    private static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);

    [DllImport("user32.dll")]
    private static extern IntPtr LoadCursor(IntPtr hInstance, int lpCursorName);

    [DllImport("user32.dll")]
    private static extern IntPtr SetCursor(IntPtr hCursor);

    [DllImport("user32.dll")]
    private static extern IntPtr SetCapture(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("user32.dll")]
    private static extern IntPtr BeginPaint(IntPtr hWnd, out PAINTSTRUCT lpPaint);

    [DllImport("user32.dll")]
    private static extern bool EndPaint(IntPtr hWnd, ref PAINTSTRUCT lpPaint);

    [DllImport("user32.dll")]
    private static extern bool UpdateLayeredWindow(
        IntPtr hWnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize,
        IntPtr hdcSrc, ref POINT pptSrc, uint crKey, ref BLENDFUNCTION pblend, uint dwFlags);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO pbmi, uint iUsage, out IntPtr ppvBits, IntPtr hSection, uint dwOffset);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr hdc, IntPtr h);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr ho);

    [DllImport("gdiplus.dll")]
    private static extern int GdiplusStartup(out nuint token, ref GdiplusStartupInput input, out IntPtr output);

    [DllImport("gdiplus.dll")]
    private static extern void GdiplusShutdown(nuint token);

    [DllImport("gdiplus.dll")]
    private static extern int GdipCreateBitmapFromScan0(int width, int height, int stride, int format, IntPtr scan0, out IntPtr bitmap);

    [DllImport("gdiplus.dll")]
    private static extern int GdipDisposeImage(IntPtr image);

    [DllImport("gdiplus.dll")]
    private static extern int GdipGetImageGraphicsContext(IntPtr image, out IntPtr graphics);

    [DllImport("gdiplus.dll")]
    private static extern int GdipDeleteGraphics(IntPtr graphics);

    [DllImport("gdiplus.dll")]
    private static extern int GdipSetSmoothingMode(IntPtr graphics, int smoothingMode);

    [DllImport("gdiplus.dll")]
    private static extern int GdipGraphicsClear(IntPtr graphics, uint color);

    [DllImport("gdiplus.dll")]
    private static extern int GdipCreateSolidFill(uint color, out IntPtr brush);

    [DllImport("gdiplus.dll")]
    private static extern int GdipDeleteBrush(IntPtr brush);

    [DllImport("gdiplus.dll")]
    private static extern int GdipFillRectangle(IntPtr graphics, IntPtr brush, float x, float y, float width, float height);

    [DllImport("gdiplus.dll")]
    private static extern int GdipCreatePen1(uint color, float width, int unit, out IntPtr pen);

    [DllImport("gdiplus.dll")]
    private static extern int GdipDeletePen(IntPtr pen);

    [DllImport("gdiplus.dll")]
    private static extern int GdipDrawRectangle(IntPtr graphics, IntPtr pen, float x, float y, float width, float height);

    #endregion
}
