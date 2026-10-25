using System.Runtime.InteropServices;
using SwitchCast.Models.Annotations;

namespace SwitchCast.Services.Annotations;

/// <summary>
/// Native Win32 layered transparent window covering the demonstrated source region (Surface A).
/// Excluded from Windows Graphics Capture via WDA_EXCLUDEFROMCAPTURE to eliminate double-rendering.
/// Operates in either Pointer mode (click-through WS_EX_TRANSPARENT) or Draw mode.
/// Never steals focus from the demonstrated application.
/// </summary>
public sealed class DesktopAnnotationOverlayWindow : IDisposable
{
    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_SHOWWINDOW = 0x0040;
    private const int SW_HIDE = 0;
    private const int SW_SHOWNOACTIVATE = 4;

    private const int WS_POPUP = unchecked((int)0x80000000);
    private const int WS_EX_TOPMOST = 0x00000008;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const int WS_EX_LAYERED = 0x00080000;
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int GWL_EXSTYLE = -20;

    private const uint WM_DESTROY = 0x0002;
    private const uint WM_ERASEBKGND = 0x0014;
    private const uint WM_PAINT = 0x000F;
    private const uint WM_SETCURSOR = 0x0020;
    private const uint WM_MOUSEACTIVATE = 0x0021;
    private const uint WM_NCHITTEST = 0x0084;
    private const uint WM_KEYDOWN = 0x0100;
    private const uint WM_MOUSEMOVE = 0x0200;
    private const uint WM_LBUTTONDOWN = 0x0201;
    private const uint WM_LBUTTONUP = 0x0202;
    private const uint WM_RBUTTONUP = 0x0205;
    private const uint WM_CAPTURECHANGED = 0x0215;
    private const uint WM_HOTKEY = 0x0312;

    private const int MA_NOACTIVATE = 3;
    private const int HTTRANSPARENT = -1;
    private const int HTCLIENT = 1;
    private const int ESC_HOTKEY_ID = 0x5343; // 'SC' for SwitchCast

    private const uint WDA_EXCLUDEFROMCAPTURE = 0x00000011;
    private const uint ULW_ALPHA = 0x00000002;
    private const byte AC_SRC_OVER = 0x00;
    private const byte AC_SRC_ALPHA = 0x01;

    private const string WindowClassName = "SwitchCast_DesktopAnnotationOverlay";

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<IntPtr, DesktopAnnotationOverlayWindow> s_instances = new();
    private static readonly WNDPROC s_staticWndProc = StaticWndProc;
    private static IntPtr s_crosshairCursor = IntPtr.Zero;
    private static IntPtr s_arrowCursor = IntPtr.Zero;
    private static nuint s_gdiplusToken;
    private static int s_gdiplusRefCount;
    private static readonly object s_gdiplusLock = new();

    private readonly IAnnotationService _annotationService;
    private readonly Func<int, int, bool> _isPointInPresenterWindow;
    private readonly Action _onRequestExitDrawMode;

    private IntPtr _hwnd = IntPtr.Zero;
    private bool _gdiplusInitialized;
    private bool _disposed;
    private static ushort _atom;

    private int _x;
    private int _y;
    private int _width;
    private int _height;

    private DesktopAnnotationInputMode _inputMode = DesktopAnnotationInputMode.Pointer;
    private bool _escHotkeyRegistered;
    private AnnotationStroke? _inProgressStroke;

    public IntPtr Handle => _hwnd;
    public DesktopAnnotationInputMode InputMode => _inputMode;
    public int X => _x;
    public int Y => _y;
    public int Width => _width;
    public int Height => _height;

    public DesktopAnnotationOverlayWindow(
        IAnnotationService annotationService,
        Func<int, int, bool> isPointInPresenterWindow,
        Action onRequestExitDrawMode)
    {
        _annotationService = annotationService ?? throw new ArgumentNullException(nameof(annotationService));
        _isPointInPresenterWindow = isPointInPresenterWindow ?? throw new ArgumentNullException(nameof(isPointInPresenterWindow));
        _onRequestExitDrawMode = onRequestExitDrawMode ?? throw new ArgumentNullException(nameof(onRequestExitDrawMode));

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
            catch
            {
                _gdiplusInitialized = false;
            }
        }
    }

    private void RegisterAndCreateWindow()
    {
        var hInstance = GetModuleHandle(null);

        if (s_arrowCursor == IntPtr.Zero)
        {
            s_arrowCursor = LoadCursor(IntPtr.Zero, 32512); // IDC_ARROW
        }
        if (s_crosshairCursor == IntPtr.Zero)
        {
            s_crosshairCursor = LoadCursor(IntPtr.Zero, 32515); // IDC_CROSS
        }

        if (_atom == 0)
        {
            var wcx = new WNDCLASSEX
            {
                cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
                style = 0x0003, // CS_HREDRAW | CS_VREDRAW
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(s_staticWndProc),
                hInstance = hInstance,
                hCursor = s_arrowCursor,
                lpszClassName = WindowClassName
            };

            _atom = RegisterClassEx(ref wcx);
        }

        // Start with WS_EX_TRANSPARENT (Pointer mode) by default
        int exStyle = WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_LAYERED | WS_EX_TRANSPARENT;

        _hwnd = CreateWindowEx(
            exStyle,
            WindowClassName,
            "SwitchCastDesktopOverlay",
            WS_POPUP,
            0, 0, 100, 100,
            IntPtr.Zero,
            IntPtr.Zero,
            hInstance,
            IntPtr.Zero);

        if (_hwnd != IntPtr.Zero)
        {
            s_instances[_hwnd] = this;
            // Exclude from Windows Graphics Capture so source window capture doesn't capture overlay
            ApplyCaptureExclusion();
        }
    }

    private void ApplyCaptureExclusion()
    {
        if (_hwnd == IntPtr.Zero) return;
        try
        {
            SetWindowDisplayAffinity(_hwnd, WDA_EXCLUDEFROMCAPTURE);
        }
        catch
        {
            // Fallback for earlier Windows versions or virtual environments
        }
    }

    public void SetInputMode(DesktopAnnotationInputMode mode)
    {
        if (_disposed || _hwnd == IntPtr.Zero || _inputMode == mode) return;

        _inputMode = mode;
        int currentExStyle = GetWindowLong(_hwnd, GWL_EXSTYLE);

        if (mode == DesktopAnnotationInputMode.Pointer)
        {
            // Add click-through
            SetWindowLong(_hwnd, GWL_EXSTYLE, currentExStyle | WS_EX_TRANSPARENT);

            if (_escHotkeyRegistered)
            {
                UnregisterHotKey(_hwnd, ESC_HOTKEY_ID);
                _escHotkeyRegistered = false;
            }

            if (_inProgressStroke != null)
            {
                _inProgressStroke = null;
            }

            Redraw();
        }
        else
        {
            // Draw mode: remove click-through so overlay intercepts clicks
            SetWindowLong(_hwnd, GWL_EXSTYLE, currentExStyle & ~WS_EX_TRANSPARENT);

            // Register Esc key to leave Draw mode
            if (!_escHotkeyRegistered)
            {
                _escHotkeyRegistered = RegisterHotKey(_hwnd, ESC_HOTKEY_ID, 0, 0x1B /* VK_ESCAPE */);
            }

            Redraw();
        }

        SetWindowPos(_hwnd, IntPtr.Zero, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | 0x0020 /* SWP_FRAMECHANGED */);
    }

    public void UpdateBounds(int x, int y, int width, int height)
    {
        if (_disposed || _hwnd == IntPtr.Zero) return;

        bool boundsChanged = (_x != x || _y != y || _width != width || _height != height);
        _x = x;
        _y = y;
        _width = Math.Max(1, width);
        _height = Math.Max(1, height);

        SetWindowPos(_hwnd, HWND_TOPMOST, _x, _y, _width, _height, SWP_NOACTIVATE | SWP_SHOWWINDOW);

        if (boundsChanged)
        {
            Redraw();
        }
    }

    public void Hide()
    {
        if (_disposed || _hwnd == IntPtr.Zero) return;
        ShowWindow(_hwnd, SW_HIDE);
    }

    public void Redraw()
    {
        if (_disposed || _hwnd == IntPtr.Zero || !_gdiplusInitialized || _width <= 0 || _height <= 0) return;

        var hdcMem = CreateCompatibleDC(IntPtr.Zero);
        if (hdcMem == IntPtr.Zero) return;

        var bmi = new BITMAPINFO();
        bmi.bmiHeader.biSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>();
        bmi.bmiHeader.biWidth = _width;
        bmi.bmiHeader.biHeight = -_height; // Top-down DIB
        bmi.bmiHeader.biPlanes = 1;
        bmi.bmiHeader.biBitCount = 32;
        bmi.bmiHeader.biCompression = 0; // BI_RGB

        var hBmp = CreateDIBSection(hdcMem, ref bmi, 0, out IntPtr pBits, IntPtr.Zero, 0);
        if (hBmp != IntPtr.Zero && pBits != IntPtr.Zero)
        {
            var hOldBmp = SelectObject(hdcMem, hBmp);

            // In Draw mode, ensure all background pixels have non-zero alpha (alpha = 1)
            // so Windows DWM hit-testing intercepts clicks everywhere on the overlay surface
            // instead of dropping through transparent areas to the application beneath.
            if (_inputMode == DesktopAnnotationInputMode.Draw)
            {
                unsafe
                {
                    uint* ptr = (uint*)pBits;
                    int totalPixels = _width * _height;
                    for (int i = 0; i < totalPixels; i++)
                    {
                        ptr[i] = 0x01000000u; // Alpha = 1, R = 0, G = 0, B = 0 (imperceptible visual transparency, solid hit test)
                    }
                }
            }

            int status = GdipCreateBitmapFromScan0(_width, _height, _width * 4, 0x000E200B /* PixelFormat32bppPARGB */, pBits, out IntPtr pGdiBitmap);
            if (status == 0)
            {
                GdipGetImageGraphicsContext(pGdiBitmap, out IntPtr pGraphics);
                GdipSetSmoothingMode(pGraphics, 2 /* SmoothingModeAntiAlias */);
                
                uint clearColor = _inputMode == DesktopAnnotationInputMode.Draw ? 0x01000000u : 0u;
                GdipGraphicsClear(pGraphics, clearColor);

                // Draw completed strokes
                var strokes = _annotationService.CurrentStrokes;
                foreach (var stroke in strokes)
                {
                    DrawStroke(pGraphics, stroke);
                }

                // Draw in-progress stroke if present
                if (_inProgressStroke != null)
                {
                    DrawStroke(pGraphics, _inProgressStroke);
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

    private void DrawStroke(IntPtr pGraphics, AnnotationStroke stroke)
    {
        if (stroke.Points.Count == 0) return;

        uint argb = ParseColorArgb(stroke.ColorHex, stroke.Opacity);
        float thickness = (float)Math.Max(1.0, stroke.Thickness);

        int status = GdipCreatePen1(argb, thickness, 2 /* UnitPixel */, out IntPtr pPen);
        if (status != 0) return;

        int cap = stroke.Tool == AnnotationTool.Highlighter ? 0 /* Flat */ : 2 /* Round */;
        GdipSetPenStartCap(pPen, cap);
        GdipSetPenEndCap(pPen, cap);
        GdipSetPenLineJoin(pPen, 2 /* LineJoinRound */);

        if (stroke.Points.Count == 1)
        {
            float px = (float)(stroke.Points[0].X * _width);
            float py = (float)(stroke.Points[0].Y * _height);
            float r = thickness / 2.0f;
            GdipDrawEllipse(pGraphics, pPen, px - r, py - r, thickness, thickness);
        }
        else
        {
            var pts = new PointF[stroke.Points.Count];
            for (int i = 0; i < stroke.Points.Count; i++)
            {
                pts[i] = new PointF
                {
                    X = (float)(stroke.Points[i].X * _width),
                    Y = (float)(stroke.Points[i].Y * _height)
                };
            }
            GdipDrawLines(pGraphics, pPen, pts, pts.Length);
        }

        GdipDeletePen(pPen);
    }

    private static uint ParseColorArgb(string hex, double opacity)
    {
        byte a = (byte)Math.Clamp((int)(opacity * 255.0), 0, 255);
        byte r = 255, g = 42, b = 42;
        if (!string.IsNullOrEmpty(hex) && hex.StartsWith('#') && hex.Length >= 7)
        {
            try
            {
                r = Convert.ToByte(hex.Substring(1, 2), 16);
                g = Convert.ToByte(hex.Substring(3, 2), 16);
                b = Convert.ToByte(hex.Substring(5, 2), 16);
            }
            catch
            {
            }
        }
        return (uint)((a << 24) | (r << 16) | (g << 8) | b);
    }

    private IntPtr WndProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam)
    {
        switch (uMsg)
        {
            case WM_MOUSEACTIVATE:
                // Never steal focus from demonstrated application
                return (IntPtr)MA_NOACTIVATE;

            case WM_NCHITTEST:
                if (_inputMode == DesktopAnnotationInputMode.Draw)
                {
                    // If cursor is over any presenter window (SwitchDeck, Drawing Toolbar, Music),
                    // return HTTRANSPARENT so toolbars remain fully interactive without interruption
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
                if (_inputMode == DesktopAnnotationInputMode.Draw)
                {
                    SetCursor(s_crosshairCursor != IntPtr.Zero ? s_crosshairCursor : s_arrowCursor);
                    return (IntPtr)1;
                }
                break;

            case WM_HOTKEY:
                if (wParam == (IntPtr)ESC_HOTKEY_ID)
                {
                    _onRequestExitDrawMode?.Invoke();
                    return IntPtr.Zero;
                }
                break;

            case WM_RBUTTONUP:
                if (_inputMode == DesktopAnnotationInputMode.Draw)
                {
                    _onRequestExitDrawMode?.Invoke();
                    return IntPtr.Zero;
                }
                break;

            case WM_LBUTTONDOWN:
                if (_inputMode == DesktopAnnotationInputMode.Draw)
                {
                    int localX = (short)(lParam.ToInt32() & 0xFFFF);
                    int localY = (short)((lParam.ToInt32() >> 16) & 0xFFFF);
                    double normX = _width > 0 ? Math.Clamp(localX / (double)_width, 0.0, 1.0) : 0.0;
                    double normY = _height > 0 ? Math.Clamp(localY / (double)_height, 0.0, 1.0) : 0.0;
                    var normPt = new AnnotationPoint(normX, normY);

                    if (_annotationService.ActiveTool == AnnotationTool.Eraser)
                    {
                        double radius = 24.0 / Math.Max(Math.Max(_width, _height), 1);
                        _annotationService.EraseStrokesAt(normPt, radius);
                    }
                    else
                    {
                        SetCapture(hWnd);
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
                        Redraw();
                    }
                    return IntPtr.Zero;
                }
                break;

            case WM_MOUSEMOVE:
                if (_inputMode == DesktopAnnotationInputMode.Draw)
                {
                    int localX = (short)(lParam.ToInt32() & 0xFFFF);
                    int localY = (short)((lParam.ToInt32() >> 16) & 0xFFFF);
                    double normX = _width > 0 ? Math.Clamp(localX / (double)_width, 0.0, 1.0) : 0.0;
                    double normY = _height > 0 ? Math.Clamp(localY / (double)_height, 0.0, 1.0) : 0.0;
                    var normPt = new AnnotationPoint(normX, normY);

                    bool isLeftDown = (wParam.ToInt32() & 0x0001) != 0;
                    if (isLeftDown)
                    {
                        if (_annotationService.ActiveTool == AnnotationTool.Eraser)
                        {
                            double radius = 24.0 / Math.Max(Math.Max(_width, _height), 1);
                            _annotationService.EraseStrokesAt(normPt, radius);
                        }
                        else if (_inProgressStroke != null)
                        {
                            _inProgressStroke.AddPoint(normPt);
                            Redraw();
                        }
                    }
                    return IntPtr.Zero;
                }
                break;

            case WM_LBUTTONUP:
                if (_inputMode == DesktopAnnotationInputMode.Draw)
                {
                    ReleaseCapture();

                    if (_inProgressStroke != null)
                    {
                        var stroke = _inProgressStroke;
                        _inProgressStroke = null;

                        if (stroke.Points.Count > 0)
                        {
                            if (stroke.Points.Count == 1)
                            {
                                stroke.AddPoint(new AnnotationPoint(stroke.Points[0].X + 0.0001, stroke.Points[0].Y + 0.0001));
                            }
                            stroke.RecomputeBounds();
                            _annotationService.AddStroke(stroke);
                        }
                        Redraw();
                    }
                    return IntPtr.Zero;
                }
                break;

            case WM_CAPTURECHANGED:
                if (_inputMode == DesktopAnnotationInputMode.Draw && _inProgressStroke != null)
                {
                    var stroke = _inProgressStroke;
                    _inProgressStroke = null;

                    if (stroke.Points.Count > 0)
                    {
                        if (stroke.Points.Count == 1)
                        {
                            stroke.AddPoint(new AnnotationPoint(stroke.Points[0].X + 0.0001, stroke.Points[0].Y + 0.0001));
                        }
                        stroke.RecomputeBounds();
                        _annotationService.AddStroke(stroke);
                    }
                    Redraw();
                }
                return IntPtr.Zero;

            case WM_ERASEBKGND:
                return (IntPtr)1;

            case WM_PAINT:
                PAINTSTRUCT ps;
                BeginPaint(hWnd, out ps);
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
        if (!_disposed)
        {
            _disposed = true;

            if (_escHotkeyRegistered && _hwnd != IntPtr.Zero)
            {
                UnregisterHotKey(_hwnd, ESC_HOTKEY_ID);
                _escHotkeyRegistered = false;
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
                        try
                        {
                            GdiplusShutdown(s_gdiplusToken);
                        }
                        catch
                        {
                        }
                    }
                }
                _gdiplusInitialized = false;
            }
        }
    }

    #region Win32 P/Invoke

    private delegate IntPtr WNDPROC(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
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
        [MarshalAs(UnmanagedType.LPStr)]
        public string lpszMenuName;
        [MarshalAs(UnmanagedType.LPStr)]
        public string lpszClassName;
        public IntPtr hIconSm;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PAINTSTRUCT
    {
        public IntPtr hdc;
        public bool fErase;
        public RECT rcPaint;
        public bool fRestore;
        public bool fIncUpdate;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
        public byte[] rgbReserved;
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
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SIZE
    {
        public int cx;
        public int cy;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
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
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PointF
    {
        public float X;
        public float Y;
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

    [DllImport("user32.dll", SetLastError = true)]
    private static extern ushort RegisterClassEx([In] ref WNDCLASSEX lpwcx);

    [DllImport("user32.dll", SetLastError = true, EntryPoint = "CreateWindowExA")]
    private static extern IntPtr CreateWindowEx(
        int dwExStyle,
        string lpClassName,
        string lpWindowName,
        int dwStyle,
        int x, int y, int nWidth, int nHeight,
        IntPtr hWndParent,
        IntPtr hMenu,
        IntPtr hInstance,
        IntPtr lpParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll")]
    private static extern IntPtr SetCapture(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SetCursor(IntPtr hCursor);

    [DllImport("user32.dll")]
    private static extern IntPtr LoadCursor(IntPtr hInstance, int lpCursorName);

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);

    [DllImport("user32.dll")]
    private static extern IntPtr DefWindowProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern IntPtr BeginPaint(IntPtr hWnd, out PAINTSTRUCT lpPaint);

    [DllImport("user32.dll")]
    private static extern bool EndPaint(IntPtr hWnd, [In] ref PAINTSTRUCT lpPaint);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UpdateLayeredWindow(
        IntPtr hwnd,
        IntPtr hdcDst,
        ref POINT pptDst,
        ref SIZE psize,
        IntPtr hdcSrc,
        ref POINT pptSrc,
        uint crKey,
        [In] ref BLENDFUNCTION pblend,
        uint dwFlags);

    [DllImport("kernel32.dll", EntryPoint = "GetModuleHandleW")]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(IntPtr hdc);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern IntPtr CreateDIBSection(
        IntPtr hdc,
        [In] ref BITMAPINFO pbmi,
        uint iUsage,
        out IntPtr ppvBits,
        IntPtr hSection,
        uint dwOffset);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr hObject);

    [DllImport("gdiplus.dll", ExactSpelling = true)]
    private static extern int GdiplusStartup(out nuint token, ref GdiplusStartupInput input, out IntPtr output);

    [DllImport("gdiplus.dll", ExactSpelling = true)]
    private static extern int GdiplusShutdown(nuint token);

    [DllImport("gdiplus.dll", ExactSpelling = true)]
    private static extern int GdipCreateBitmapFromScan0(int width, int height, int stride, int format, IntPtr scan0, out IntPtr bitmap);

    [DllImport("gdiplus.dll", ExactSpelling = true)]
    private static extern int GdipDisposeImage(IntPtr image);

    [DllImport("gdiplus.dll", ExactSpelling = true)]
    private static extern int GdipGetImageGraphicsContext(IntPtr image, out IntPtr graphics);

    [DllImport("gdiplus.dll", ExactSpelling = true)]
    private static extern int GdipDeleteGraphics(IntPtr graphics);

    [DllImport("gdiplus.dll", ExactSpelling = true)]
    private static extern int GdipSetSmoothingMode(IntPtr graphics, int smoothingMode);

    [DllImport("gdiplus.dll", ExactSpelling = true)]
    private static extern int GdipGraphicsClear(IntPtr graphics, uint color);

    [DllImport("gdiplus.dll", ExactSpelling = true)]
    private static extern int GdipCreatePen1(uint argb, float width, int unit, out IntPtr pen);

    [DllImport("gdiplus.dll", ExactSpelling = true)]
    private static extern int GdipDeletePen(IntPtr pen);

    [DllImport("gdiplus.dll", ExactSpelling = true)]
    private static extern int GdipSetPenStartCap(IntPtr pen, int startCap);

    [DllImport("gdiplus.dll", ExactSpelling = true)]
    private static extern int GdipSetPenEndCap(IntPtr pen, int endCap);

    [DllImport("gdiplus.dll", ExactSpelling = true)]
    private static extern int GdipSetPenLineJoin(IntPtr pen, int lineJoin);

    [DllImport("gdiplus.dll", ExactSpelling = true)]
    private static extern int GdipDrawLines(IntPtr graphics, IntPtr pen, [In] PointF[] points, int count);

    [DllImport("gdiplus.dll", ExactSpelling = true)]
    private static extern int GdipDrawEllipse(IntPtr graphics, IntPtr pen, float x, float y, float width, float height);

    #endregion
}
