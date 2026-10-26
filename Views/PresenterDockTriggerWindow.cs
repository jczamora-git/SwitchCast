using System.Runtime.InteropServices;
using Windows.Graphics;

namespace SwitchCast.Views;

/// <summary>
/// Lightweight native Win32 layered top-edge trigger window (~50x5 DIPs)
/// displayed only while SwitchDeck is Hidden. Hovering over it reveals the dock.
/// Does not steal focus (WS_EX_NOACTIVATE) and does not intercept clicks from other applications.
/// </summary>
public sealed class PresenterDockTriggerWindow : IDisposable
{
    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_SHOWWINDOW = 0x0040;
    private const int SW_HIDE = 0;
    private const int SW_SHOWNOACTIVATE = 4;

    private const int WS_POPUP = unchecked((int)0x80000000);
    private const int WS_EX_TOPMOST = 0x00000008;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const int WS_EX_LAYERED = 0x00080000;

    private const uint WM_PAINT = 0x000F;
    private const uint WM_MOUSEMOVE = 0x0200;
    private const uint WM_ERASEBKGND = 0x0014;
    private const uint WM_DESTROY = 0x0002;

    private const uint LWA_ALPHA = 0x00000002;

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<IntPtr, PresenterDockTriggerWindow> s_instances = new();
    private static readonly WNDPROC s_staticWndProc = StaticWndProc;
    private static ushort _atom;
    private const string WindowClassName = "SwitchCast_DockTriggerWindow";

    private readonly Action _onHover;
    private IntPtr _hwnd = IntPtr.Zero;
    private bool _disposed;

    public IntPtr Handle => _hwnd;

    public PresenterDockTriggerWindow(Action onHover)
    {
        _onHover = onHover ?? throw new ArgumentNullException(nameof(onHover));
        RegisterAndCreateWindow();
    }

    private void RegisterAndCreateWindow()
    {
        var hInstance = GetModuleHandle(null);

        if (_atom == 0)
        {
            var wcx = new WNDCLASSEX
            {
                cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
                style = 0x0003, // CS_HREDRAW | CS_VREDRAW
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(s_staticWndProc),
                hInstance = hInstance,
                hCursor = LoadCursor(IntPtr.Zero, 32512), // IDC_ARROW
                lpszClassName = WindowClassName
            };

            _atom = RegisterClassEx(ref wcx);
        }

        _hwnd = CreateWindowEx(
            WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_LAYERED,
            WindowClassName,
            "SwitchCastDockTrigger",
            WS_POPUP,
            0, 0, 120, 20,
            IntPtr.Zero,
            IntPtr.Zero,
            hInstance,
            IntPtr.Zero);

        if (_hwnd != IntPtr.Zero)
        {
            s_instances[_hwnd] = this;
            // Set 85% opacity (220 / 255) for crisp semi-translucent appearance
            SetLayeredWindowAttributes(_hwnd, 0, 220, LWA_ALPHA);
        }
    }

    public void Show(int screenX, int screenY, int widthPx, int heightPx)
    {
        if (_disposed || _hwnd == IntPtr.Zero) return;

        SetWindowPos(_hwnd, HWND_TOPMOST, screenX, screenY, widthPx, heightPx, SWP_NOACTIVATE | SWP_SHOWWINDOW);
    }

    public void Hide()
    {
        if (_disposed || _hwnd == IntPtr.Zero) return;

        ShowWindow(_hwnd, SW_HIDE);
    }

    private IntPtr WndProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam)
    {
        switch (uMsg)
        {
            case WM_MOUSEMOVE:
                _onHover?.Invoke();
                return IntPtr.Zero;

            case WM_ERASEBKGND:
                return (IntPtr)1;

            case WM_PAINT:
                PAINTSTRUCT ps;
                var hdc = BeginPaint(hWnd, out ps);
                if (hdc != IntPtr.Zero)
                {
                    RECT rect;
                    GetClientRect(hWnd, out rect);

                    // Create dark rounded pill brush and subtle border pen
                    var hBrush = CreateSolidBrush(0x002B2B2B); // Dark slate background
                    var hPen = CreatePen(0, 1, 0x004A4A4A);    // Subtle gray stroke
                    var hOldBrush = SelectObject(hdc, hBrush);
                    var hOldPen = SelectObject(hdc, hPen);

                    int w = rect.Right - rect.Left;
                    int h = rect.Bottom - rect.Top;
                    int pillWidth = Math.Max(40, w - 4);
                    int pillHeight = Math.Max(12, h - 2);
                    int pillLeft = (w - pillWidth) / 2;
                    int pillTop = 0;

                    // Draw tab with rounded bottom corners
                    RoundRect(hdc, pillLeft, pillTop, pillLeft + pillWidth, pillTop + pillHeight, 8, 8);

                    // Draw centered downward chevron
                    var hChevronPen = CreatePen(0, 2, 0x00D0D0D0);
                    SelectObject(hdc, hChevronPen);

                    int centerX = pillLeft + pillWidth / 2;
                    int centerY = pillTop + pillHeight / 2;

                    MoveToEx(hdc, centerX - 6, centerY - 2, IntPtr.Zero);
                    LineTo(hdc, centerX, centerY + 3);
                    LineTo(hdc, centerX + 6, centerY - 2);

                    SelectObject(hdc, hOldPen);
                    SelectObject(hdc, hOldBrush);
                    DeleteObject(hChevronPen);
                    DeleteObject(hPen);
                    DeleteObject(hBrush);

                    EndPaint(hWnd, ref ps);
                }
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
            if (_hwnd != IntPtr.Zero)
            {
                s_instances.TryRemove(_hwnd, out _);
                DestroyWindow(_hwnd);
                _hwnd = IntPtr.Zero;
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
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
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
    private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);

    [DllImport("user32.dll")]
    private static extern IntPtr DefWindowProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern IntPtr BeginPaint(IntPtr hWnd, out PAINTSTRUCT lpPaint);

    [DllImport("user32.dll")]
    private static extern bool EndPaint(IntPtr hWnd, [In] ref PAINTSTRUCT lpPaint);

    [DllImport("user32.dll")]
    private static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    private static extern IntPtr LoadCursor(IntPtr hInstance, int lpCursorName);

    [DllImport("kernel32.dll", EntryPoint = "GetModuleHandleW")]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateSolidBrush(uint crColor);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreatePen(int fnPenStyle, int nWidth, uint crColor);

    [DllImport("gdi32.dll")]
    private static extern bool MoveToEx(IntPtr hdc, int X, int Y, IntPtr lpPoint);

    [DllImport("gdi32.dll")]
    private static extern bool LineTo(IntPtr hdc, int nXEnd, int nYEnd);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr hObject);

    [DllImport("gdi32.dll")]
    private static extern IntPtr GetStockObject(int fnObject);

    [DllImport("gdi32.dll")]
    private static extern bool RoundRect(IntPtr hdc, int left, int top, int right, int bottom, int width, int height);

    #endregion
}
