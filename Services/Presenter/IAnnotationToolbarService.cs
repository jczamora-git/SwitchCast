namespace SwitchCast.Services.Presenter;

/// <summary>
/// Service managing the single instance, lifecycle, and visibility of the independent floating Drawing Tools window.
/// </summary>
public interface IAnnotationToolbarService
{
    /// <summary>
    /// Gets whether the drawing toolbar window is open.
    /// </summary>
    bool IsOpen { get; }

    /// <summary>
    /// Gets whether the drawing toolbar window is currently minimized.
    /// </summary>
    bool IsMinimized { get; }

    /// <summary>
    /// Gets the native Win32 window handle (HWND) of the toolbar window, or IntPtr.Zero if closed.
    /// </summary>
    IntPtr WindowHandle { get; }

    /// <summary>
    /// Event raised when the toolbar window is opened.
    /// </summary>
    event EventHandler? Opened;

    /// <summary>
    /// Event raised when the toolbar window is closed.
    /// </summary>
    event EventHandler? Closed;

    /// <summary>
    /// Event raised when the toolbar window is minimized.
    /// </summary>
    event EventHandler? Minimized;

    /// <summary>
    /// Event raised when the toolbar window is restored from minimized.
    /// </summary>
    event EventHandler? Restored;

    /// <summary>
    /// Opens or brings the drawing toolbar to the foreground.
    /// </summary>
    void ShowToolbar();

    /// <summary>
    /// Minimizes the drawing toolbar.
    /// </summary>
    void MinimizeToolbar();

    /// <summary>
    /// Restores the drawing toolbar from minimized state.
    /// </summary>
    void RestoreToolbar();

    /// <summary>
    /// Closes the drawing toolbar window without stopping the active presentation.
    /// </summary>
    void CloseToolbar();

    /// <summary>
    /// Toggles the drawing toolbar window between open and closed, or restores if minimized.
    /// </summary>
    void ToggleToolbar();

    /// <summary>
    /// Configures the authoritative UI thread DispatcherQueue for toolbar window lifecycle.
    /// </summary>
    void SetDispatcherQueue(Microsoft.UI.Dispatching.DispatcherQueue? dispatcherQueue);
}
