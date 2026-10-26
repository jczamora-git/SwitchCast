using SwitchCast.Models;

namespace SwitchCast.Services;

/// <summary>
/// Service managing the lifecycle, activation, and state of the dedicated Presentation Output Window.
/// </summary>
public interface IPresentationWindowService
{
    /// <summary>
    /// Gets whether the presentation output window is currently open.
    /// </summary>
    bool IsWindowOpen { get; }

    /// <summary>
    /// Gets the native Win32 window handle (HWND) of the presentation window, or IntPtr.Zero if closed.
    /// </summary>
    IntPtr WindowHandle { get; }

    /// <summary>
    /// Gets the current display mode of the presentation output window (Windowed or Fullscreen).
    /// </summary>
    PresentationDisplayMode DisplayMode { get; }

    /// <summary>
    /// Event raised when the presentation output window is opened or activated.
    /// </summary>
    event EventHandler? WindowOpened;

    /// <summary>
    /// Event raised when the presentation output window is closed.
    /// </summary>
    event EventHandler? WindowClosed;

    /// <summary>
    /// Event raised when the presentation output window display mode changes (Windowed or Fullscreen).
    /// </summary>
    event EventHandler<PresentationDisplayMode>? DisplayModeChanged;

    /// <summary>
    /// Shows or activates the single presentation output window.
    /// </summary>
    void ShowPresentationWindow();

    /// <summary>
    /// Asynchronously shows or activates the single presentation output window on the UI thread without blocking calling threads.
    /// </summary>
    Task ShowPresentationWindowAsync();

    /// <summary>
    /// Closes the presentation output window if open.
    /// </summary>
    void ClosePresentationWindow();

    /// <summary>
    /// Asynchronously closes the presentation output window on the UI thread without blocking calling threads.
    /// </summary>
    Task ClosePresentationWindowAsync();

    /// <summary>
    /// Sets the presentation output window display mode (Windowed or Fullscreen).
    /// </summary>
    void SetDisplayMode(PresentationDisplayMode mode);

    /// <summary>
    /// Toggles the presentation output window between Windowed and Fullscreen mode.
    /// </summary>
    void ToggleDisplayMode();

    /// <summary>
    /// Positions the presentation output window on the specified monitor and optionally enters fullscreen mode.
    /// Preserves the existing HWND without recreation.
    /// </summary>
    void MoveToMonitor(MonitorSource monitor, bool andFullscreen = false);

    /// <summary>
    /// Safely restores the presentation output window to the primary monitor, defaulting to windowed mode.
    /// </summary>
    void RestoreToPrimaryMonitor(bool windowed = true);
}
