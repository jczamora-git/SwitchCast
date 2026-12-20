using SwitchCast.Models;
using Windows.Graphics.Imaging;

namespace SwitchCast.Services.Capture;

/// <summary>
/// Service providing standalone Win32 GDI window and monitor capture diagnostics and lightweight thumbnails.
/// </summary>
public interface IWin32DiagnosticCaptureService
{
    /// <summary>
    /// Captures a single diagnostic frame from a window handle (HWND) using GDI PrintWindow and BitBlt fallbacks.
    /// </summary>
    /// <param name="hWnd">Target window handle.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>An independently owned SoftwareBitmap, or null if window is invalid, minimized, or blank.</returns>
    Task<SoftwareBitmap?> CaptureWindowDiagnosticAsync(nint hWnd, CancellationToken cancellationToken = default);

    /// <summary>
    /// Captures a lightweight single-frame thumbnail for a queued window source using GDI PrintWindow/BitBlt.
    /// Never creates Windows Graphics Capture sessions or triggers OS capture highlight borders.
    /// </summary>
    Task<SoftwareBitmap?> CaptureWindowThumbnailAsync(WindowSource windowSource, CancellationToken cancellationToken = default);
}
