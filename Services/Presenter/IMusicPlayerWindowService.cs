namespace SwitchCast.Services.Presenter;

/// <summary>
/// Service managing the single instance, lifecycle, and visibility of the independent floating Music &amp; Playlists window.
/// </summary>
public interface IMusicPlayerWindowService
{
    /// <summary>
    /// Gets whether the music player window is open.
    /// </summary>
    bool IsOpen { get; }

    /// <summary>
    /// Gets whether the music player window is currently minimized.
    /// </summary>
    bool IsMinimized { get; }

    /// <summary>
    /// Gets the native Win32 window handle (HWND) of the music player window, or IntPtr.Zero if closed.
    /// </summary>
    IntPtr WindowHandle { get; }

    /// <summary>
    /// Event raised when the music player window is opened.
    /// </summary>
    event EventHandler? Opened;

    /// <summary>
    /// Event raised when the music player window is closed.
    /// </summary>
    event EventHandler? Closed;

    /// <summary>
    /// Event raised when the music player window is minimized.
    /// </summary>
    event EventHandler? Minimized;

    /// <summary>
    /// Event raised when the music player window is restored from minimized.
    /// </summary>
    event EventHandler? Restored;

    /// <summary>
    /// Opens or brings the music player window to the foreground.
    /// </summary>
    void ShowWindow();

    /// <summary>
    /// Minimizes the music player window without interrupting background music playback.
    /// </summary>
    void MinimizeWindow();

    /// <summary>
    /// Restores the music player window from minimized state.
    /// </summary>
    void RestoreWindow();

    /// <summary>
    /// Closes the music player window without disposing the shared background music service.
    /// </summary>
    void CloseWindow();

    /// <summary>
    /// Toggles the music player window between open and closed, or restores if minimized.
    /// </summary>
    void ToggleWindow();

    /// <summary>
    /// Configures the authoritative UI thread DispatcherQueue for music player window lifecycle.
    /// </summary>
    void SetDispatcherQueue(Microsoft.UI.Dispatching.DispatcherQueue? dispatcherQueue);
}
